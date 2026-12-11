using SafeSweep.Core.Models;

namespace SafeSweep.Core.Services;

/// <summary>Appends a human-readable activity log to %LOCALAPPDATA%\SafeSweep\logs\activity.log.</summary>
public sealed class ActivityLogger
{
    private readonly object _gate = new();
    private readonly string _logPath;

    public ActivityLogger(string? logDirectory = null)
    {
        var dir = logDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SafeSweep", "logs");
        Directory.CreateDirectory(dir);
        _logPath = Path.Combine(dir, "activity.log");
    }

    public string LogPath => _logPath;

    public void Write(string message)
    {
        lock (_gate)
        {
            try
            {
                File.AppendAllText(_logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
            }
            catch
            {
                // logging must never crash the app
            }
        }
    }

    public void WriteSummary(CatalogRule rule, CleanResult result)
    {
        var status = result.Errors.Count == 0 ? "OK" : $"{result.Errors.Count} error(s)";
        Write($"{rule.Id} ({rule.Name}) freed {result.FreedGigabytes:0.00} GB; " +
              $"deleted {result.DeletedCount}, skipped {result.SkippedCount}; {status}");
        foreach (var error in result.Errors)
            Write($"  ! {error}");
    }
}
