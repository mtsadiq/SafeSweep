namespace SafeSweep.Core.Models;

public enum CleanupAction
{
    DeleteContents,
    DeleteFiles,
    DeleteDir,
    Command,
    RecycleBin,
    DismCleanup,
    Powercfg
}

public static class CleanupActionParser
{
    public static CleanupAction Parse(string? value)
    {
        if (TryParse(value, out var action))
            return action;
        throw new ArgumentException($"Unknown cleanup action '{value}'.", nameof(value));
    }

    public static bool TryParse(string? value, out CleanupAction action)
    {
        switch ((value ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "deletecontents":
                action = CleanupAction.DeleteContents;
                return true;
            case "deletefiles":
                action = CleanupAction.DeleteFiles;
                return true;
            case "deletedir":
                action = CleanupAction.DeleteDir;
                return true;
            case "command":
                action = CleanupAction.Command;
                return true;
            case "recyclebin":
                action = CleanupAction.RecycleBin;
                return true;
            case "dismcleanup":
                action = CleanupAction.DismCleanup;
                return true;
            case "powercfg":
                action = CleanupAction.Powercfg;
                return true;
            default:
                action = CleanupAction.DeleteContents;
                return false;
        }
    }
}
