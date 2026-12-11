namespace SafeSweep.Core.Services;

/// <summary>Expands environment variables, leading ~ and simple wildcards in catalog paths.</summary>
public static class PathExpander
{
    public static string ExpandVariables(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return path;

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (path == "~")
            path = home;
        else if (path.StartsWith("~/", StringComparison.Ordinal) || path.StartsWith("~\\", StringComparison.Ordinal))
            path = Path.Combine(home, path.Substring(2));

        return Environment.ExpandEnvironmentVariables(path);
    }

    public static IReadOnlyList<string> Expand(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return Array.Empty<string>();

        string full;
        try
        {
            full = Path.GetFullPath(ExpandVariables(raw).Trim());
        }
        catch
        {
            return Array.Empty<string>();
        }

        if (!ContainsWildcard(full))
        {
            return File.Exists(full) || Directory.Exists(full)
                ? new[] { full }
                : Array.Empty<string>();
        }

        var root = Path.GetPathRoot(full) ?? string.Empty;
        var remainder = full.Substring(root.Length);
        var segments = remainder.Split(
            new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
            StringSplitOptions.RemoveEmptyEntries);

        var current = new List<string> { root };
        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            var isLast = i == segments.Length - 1;
            var next = new List<string>();

            foreach (var baseDir in current)
            {
                if (!Directory.Exists(baseDir))
                    continue;

                try
                {
                    if (ContainsWildcard(segment))
                    {
                        next.AddRange(Directory.EnumerateDirectories(baseDir, segment));
                        if (isLast)
                            next.AddRange(Directory.EnumerateFiles(baseDir, segment));
                    }
                    else
                    {
                        var combined = Path.Combine(baseDir, segment);
                        if (isLast)
                        {
                            if (File.Exists(combined) || Directory.Exists(combined))
                                next.Add(combined);
                        }
                        else if (Directory.Exists(combined))
                        {
                            next.Add(combined);
                        }
                    }
                }
                catch
                {
                    // access denied / invalid pattern — skip this branch
                }
            }

            current = next;
            if (current.Count == 0)
                break;
        }

        return current;
    }

    private static bool ContainsWildcard(string value)
        => value.IndexOf('*') >= 0 || value.IndexOf('?') >= 0;
}
