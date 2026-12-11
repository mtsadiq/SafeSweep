namespace SafeSweep.Core.Services;

public sealed class GuardResult
{
    public bool Allowed { get; }
    public string Reason { get; }

    private GuardResult(bool allowed, string reason)
    {
        Allowed = allowed;
        Reason = reason;
    }

    public static GuardResult Allow() => new(true, string.Empty);
    public static GuardResult Deny(string reason) => new(false, reason);
}

/// <summary>
/// Central safety gate. Nothing should ever be deleted unless <see cref="Validate"/>
/// returns Allowed for the target path against the catalog-derived allowed roots.
/// </summary>
public static class PathGuard
{
    public static string Normalize(string path)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full);
        if (root != null && string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
            return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    /// <summary>True when <paramref name="target"/> equals, or lives beneath, <paramref name="root"/>.</summary>
    public static bool IsWithin(string root, string target)
    {
        var r = Normalize(root);
        var t = Normalize(target);
        if (string.Equals(r, t, StringComparison.OrdinalIgnoreCase))
            return true;
        return t.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Roots that must never be deleted even if a catalog rule points at them.</summary>
    public static bool IsProtected(string path)
    {
        string target;
        try
        {
            target = Normalize(path);
        }
        catch
        {
            return true;
        }

        var root = Path.GetPathRoot(target)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (root != null && string.Equals(target, root, StringComparison.OrdinalIgnoreCase))
            return true;

        var protectedDirs = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments),
        };

        foreach (var dir in protectedDirs)
        {
            if (string.IsNullOrEmpty(dir))
                continue;
            if (string.Equals(target, Normalize(dir), StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// A delete is allowed only if the target is not protected AND lives within one of
    /// the allowed roots (which come from expanding the catalog rule's paths).
    /// </summary>
    public static GuardResult Validate(string target, IEnumerable<string> allowedRoots)
    {
        string normalized;
        try
        {
            normalized = Normalize(target);
        }
        catch (Exception ex)
        {
            return GuardResult.Deny($"Invalid path: {ex.Message}");
        }

        if (IsProtected(normalized))
            return GuardResult.Deny($"Refusing protected path: {normalized}");

        foreach (var root in allowedRoots)
        {
            try
            {
                if (IsWithin(root, normalized))
                    return GuardResult.Allow();
            }
            catch
            {
                // ignore malformed roots
            }
        }

        return GuardResult.Deny($"Path is outside every allowed catalog root: {normalized}");
    }
}
