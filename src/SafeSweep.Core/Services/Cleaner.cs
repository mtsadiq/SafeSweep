using System.Diagnostics;
using System.Runtime.InteropServices;
using SafeSweep.Core.Models;

namespace SafeSweep.Core.Services;

public sealed class Cleaner
{
    private readonly Scanner _scanner;
    private readonly ActivityLogger? _logger;

    public Cleaner(Scanner? scanner = null, ActivityLogger? logger = null)
    {
        _scanner = scanner ?? new Scanner();
        _logger = logger;
    }

    public CleanResult Clean(CatalogRule rule, IReadOnlyList<string> resolvedPaths, CancellationToken cancellationToken = default)
    {
        var result = new CleanResult();

        if (!string.IsNullOrWhiteSpace(rule.PreCommand))
            RunShell(rule.PreCommand!);

        try
        {
            switch (rule.Action)
            {
                case CleanupAction.DeleteContents:
                    DeleteContents(rule, resolvedPaths, result, cancellationToken);
                    break;
                case CleanupAction.DeleteFiles:
                    DeleteFiles(rule, resolvedPaths, result, cancellationToken);
                    break;
                case CleanupAction.DeleteDir:
                    DeleteDirectories(rule, resolvedPaths, result);
                    break;
                case CleanupAction.RecycleBin:
                    EmptyRecycleBin(result);
                    break;
                case CleanupAction.Command:
                    if (!string.IsNullOrWhiteSpace(rule.Command))
                        RunShell(rule.Command!);
                    result.FreedBytes = EstimateBytes(resolvedPaths, cancellationToken);
                    break;
                case CleanupAction.DismCleanup:
                    RunProcess("dism.exe", "/Online /Cleanup-Image /StartComponentCleanup /ResetBase", result);
                    break;
                case CleanupAction.Powercfg:
                    result.FreedBytes = EstimateBytes(resolvedPaths, cancellationToken);
                    RunProcess("powercfg.exe", "/h off", result);
                    break;
            }
        }
        finally
        {
            if (!string.IsNullOrWhiteSpace(rule.PostCommand))
                RunShell(rule.PostCommand!);
        }

        _logger?.WriteSummary(rule, result);
        return result;
    }

    private void DeleteContents(CatalogRule rule, IReadOnlyList<string> resolvedPaths, CleanResult result, CancellationToken cancellationToken)
    {
        foreach (var dir in resolvedPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Directory.Exists(dir))
                continue;

            var allowedRoots = new[] { dir };

            string[] entries;
            try
            {
                entries = Directory.GetFileSystemEntries(dir);
            }
            catch (Exception ex)
            {
                result.Errors.Add($"{dir}: {ex.Message}");
                continue;
            }

            foreach (var entry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                DeleteEntry(entry, allowedRoots, result);
            }
        }
    }

    private void DeleteFiles(CatalogRule rule, IReadOnlyList<string> resolvedPaths, CleanResult result, CancellationToken cancellationToken)
    {
        // Allowed roots for file-glob rules are the directories the files live in.
        var allowedRoots = resolvedPaths
            .Select(p => Path.GetDirectoryName(p))
            .Where(d => !string.IsNullOrEmpty(d))
            .Select(d => d!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (var file in resolvedPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!File.Exists(file))
                continue;
            DeleteEntry(file, allowedRoots, result);
        }
    }

    private void DeleteDirectories(CatalogRule rule, IReadOnlyList<string> resolvedPaths, CleanResult result)
    {
        foreach (var dir in resolvedPaths)
        {
            if (!Directory.Exists(dir))
                continue;

            var guard = PathGuard.Validate(dir, new[] { dir });
            if (!guard.Allowed)
            {
                result.Errors.Add(guard.Reason);
                result.SkippedCount++;
                continue;
            }

            try
            {
                var size = _scanner.DirectorySize(dir);
                Directory.Delete(dir, recursive: true);
                Directory.CreateDirectory(dir);
                result.FreedBytes += size;
                result.DeletedCount++;
            }
            catch (Exception ex)
            {
                result.Errors.Add($"{dir}: {ex.Message}");
                result.SkippedCount++;
            }
        }
    }

    private void DeleteEntry(string path, string[] allowedRoots, CleanResult result)
    {
        var guard = PathGuard.Validate(path, allowedRoots);
        if (!guard.Allowed)
        {
            result.Errors.Add(guard.Reason);
            result.SkippedCount++;
            return;
        }

        try
        {
            if (Directory.Exists(path))
            {
                if (IsReparse(path))
                {
                    result.SkippedCount++;
                    return;
                }
                var size = _scanner.DirectorySize(path);
                Directory.Delete(path, recursive: true);
                result.FreedBytes += size;
                result.DeletedCount++;
            }
            else if (File.Exists(path))
            {
                var info = new FileInfo(path);
                var size = info.Length;
                info.Attributes = FileAttributes.Normal;
                info.Delete();
                result.FreedBytes += size;
                result.DeletedCount++;
            }
        }
        catch (Exception ex)
        {
            result.Errors.Add($"{path}: {ex.Message}");
            result.SkippedCount++;
        }
    }

    private long EstimateBytes(IReadOnlyList<string> paths, CancellationToken cancellationToken)
    {
        long total = 0;
        foreach (var path in paths)
        {
            try
            {
                if (Directory.Exists(path))
                    total += _scanner.DirectorySize(path, cancellationToken);
                else if (File.Exists(path))
                    total += new FileInfo(path).Length;
            }
            catch { }
        }
        return total;
    }

    private static bool IsReparse(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
        catch { return true; }
    }

    private void RunShell(string command)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c " + command,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var process = Process.Start(psi);
            process?.WaitForExit(120000);
        }
        catch
        {
            // ignore command failures
        }
    }

    private void RunProcess(string fileName, string arguments, CleanResult result)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var process = Process.Start(psi);
            process?.WaitForExit(600000);
        }
        catch (Exception ex)
        {
            result.Errors.Add($"{fileName} {arguments}: {ex.Message}");
        }
    }

    // ---- Recycle Bin ----
    private const uint SHERB_NOCONFIRMATION = 0x00000001;
    private const uint SHERB_NOPROGRESSUI = 0x00000002;
    private const uint SHERB_NOSOUND = 0x00000004;

    [DllImport("Shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr hWnd, string? pszRootPath, uint dwFlags);

    private void EmptyRecycleBin(CleanResult result)
    {
        try
        {
            var before = MeasureRecycleBin();
            var rc = SHEmptyRecycleBin(IntPtr.Zero, null, SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);
            if (rc == 0)
            {
                result.FreedBytes += before;
                result.DeletedCount++;
            }
            else
            {
                result.Errors.Add($"SHEmptyRecycleBin returned 0x{rc:X}");
            }
        }
        catch (Exception ex)
        {
            result.Errors.Add($"Recycle Bin: {ex.Message}");
        }
    }

    private long MeasureRecycleBin()
    {
        var total = 0L;
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                var bin = Path.Combine(drive.RootDirectory.FullName, "$Recycle.Bin");
                if (Directory.Exists(bin))
                    total += _scanner.DirectorySize(bin);
            }
            catch { }
        }
        return total;
    }
}
