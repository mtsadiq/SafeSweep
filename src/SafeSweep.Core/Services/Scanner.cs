using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using SafeSweep.Core.Models;

namespace SafeSweep.Core.Services;

public sealed class Scanner
{
    private static readonly Regex ShadowUsedRegex = new(
        @"Used Shadow Copy Storage space:\s*([\d.,]+)\s*(bytes|TB|GB|MB|KB|B)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public ScanResult Scan(CatalogRule rule, CancellationToken cancellationToken = default)
    {
        if (rule.Action == CleanupAction.RecycleBin)
            return ScanRecycleBin(rule.Id);

        if (rule.Action == CleanupAction.Command
            && rule.Paths.Count == 0
            && rule.Id.Equals("risk.restorepoints", StringComparison.OrdinalIgnoreCase))
        {
            return ScanRestorePoints(rule.Id);
        }

        var resolved = new List<string>();
        foreach (var raw in rule.Paths)
            resolved.AddRange(PathExpander.Expand(raw));

        long bytes = 0;
        var exists = false;

        foreach (var path in resolved)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (Directory.Exists(path))
                {
                    exists = true;
                    bytes += DirectorySize(path, cancellationToken);
                }
                else if (File.Exists(path))
                {
                    exists = true;
                    bytes += new FileInfo(path).Length;
                }
            }
            catch
            {
                // skip inaccessible paths
            }
        }

        return new ScanResult
        {
            RuleId = rule.Id,
            ResolvedPaths = resolved,
            Bytes = bytes,
            Exists = exists
        };
    }

    private static ScanResult ScanRecycleBin(string ruleId)
    {
        var (bytes, count) = QueryRecycleBin();
        var exists = bytes > 0 || count > 0;
        return new ScanResult
        {
            RuleId = ruleId,
            Bytes = bytes,
            Exists = exists,
            ResolvedPaths = exists ? new[] { "Recycle Bin (all local drives)" } : Array.Empty<string>()
        };
    }

    private static ScanResult ScanRestorePoints(string ruleId)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "vssadmin.exe",
                Arguments = "list shadowstorage",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var process = Process.Start(psi);
            if (process == null)
                return new ScanResult { RuleId = ruleId, Exists = false };

            var output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(5000))
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                return new ScanResult { RuleId = ruleId, Exists = false };
            }

            if (process.ExitCode != 0)
            {
                // Typically requires elevation; keep Exists=true so standard users see NeedsAdmin instead of NotFound.
                return new ScanResult
                {
                    RuleId = ruleId,
                    Bytes = 0,
                    Exists = true,
                    ResolvedPaths = new[] { "System Volume Information (Shadow Copies)" }
                };
            }

            long totalBytes = 0;
            foreach (Match match in ShadowUsedRegex.Matches(output))
            {
                if (double.TryParse(match.Groups[1].Value.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var num))
                {
                    var unit = match.Groups[2].Value.ToUpperInvariant();
                    double mult = unit switch
                    {
                        "TB" => 1024d * 1024d * 1024d * 1024d,
                        "GB" => 1024d * 1024d * 1024d,
                        "MB" => 1024d * 1024d,
                        "KB" => 1024d,
                        _ => 1d
                    };
                    totalBytes += (long)(num * mult);
                }
            }

            var exists = totalBytes > 0;
            return new ScanResult
            {
                RuleId = ruleId,
                Bytes = totalBytes,
                Exists = exists,
                ResolvedPaths = exists ? new[] { "System Volume Information (Shadow Copies)" } : Array.Empty<string>()
            };
        }
        catch
        {
            return new ScanResult { RuleId = ruleId, Exists = false };
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SHQUERYRBINFO64
    {
        public int cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct SHQUERYRBINFO32
    {
        public int cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    [DllImport("Shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHQueryRecycleBinW")]
    private static extern int SHQueryRecycleBin64(string? pszRootPath, ref SHQUERYRBINFO64 pSHQueryRBInfo);

    [DllImport("Shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHQueryRecycleBinW")]
    private static extern int SHQueryRecycleBin32(string? pszRootPath, ref SHQUERYRBINFO32 pSHQueryRBInfo);

    public static (long Bytes, long ItemCount) QueryRecycleBin(string? rootPath = null)
    {
        try
        {
            if (Environment.Is64BitProcess)
            {
                var info = new SHQUERYRBINFO64 { cbSize = Marshal.SizeOf<SHQUERYRBINFO64>() };
                var hr = SHQueryRecycleBin64(rootPath, ref info);
                return hr == 0 ? (Math.Max(0, info.i64Size), Math.Max(0, info.i64NumItems)) : (0, 0);
            }
            else
            {
                var info = new SHQUERYRBINFO32 { cbSize = Marshal.SizeOf<SHQUERYRBINFO32>() };
                var hr = SHQueryRecycleBin32(rootPath, ref info);
                return hr == 0 ? (Math.Max(0, info.i64Size), Math.Max(0, info.i64NumItems)) : (0, 0);
            }
        }
        catch
        {
            return (0, 0);
        }
    }

    public long DirectorySize(string directory, CancellationToken cancellationToken = default)
    {
        long total = 0;
        var stack = new Stack<string>();
        stack.Push(directory);

        while (stack.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = stack.Pop();

            try
            {
                foreach (var file in Directory.EnumerateFiles(current))
                {
                    try
                    {
                        var info = new FileInfo(file);
                        if ((info.Attributes & FileAttributes.ReparsePoint) == 0)
                            total += info.Length;
                    }
                    catch { }
                }
            }
            catch { }

            try
            {
                foreach (var sub in Directory.EnumerateDirectories(current))
                {
                    try
                    {
                        if ((new DirectoryInfo(sub).Attributes & FileAttributes.ReparsePoint) == 0)
                            stack.Push(sub);
                    }
                    catch { }
                }
            }
            catch { }
        }

        return total;
    }
}
