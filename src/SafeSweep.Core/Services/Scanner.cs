using SafeSweep.Core.Models;

namespace SafeSweep.Core.Services;

public sealed class Scanner
{
    public ScanResult Scan(CatalogRule rule, CancellationToken cancellationToken = default)
    {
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
