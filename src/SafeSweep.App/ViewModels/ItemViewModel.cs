using System.IO;
using SafeSweep.Core.Models;
using SafeSweep.Core.Services;

namespace SafeSweep.App.ViewModels;

public enum ItemStatus
{
    Ready,
    Running,
    NeedsAdmin,
    Empty,
    NotFound,
    Cleaned,
    Skipped
}

public sealed class ItemViewModel : ObservableObject
{
    private bool _isChecked;
    private ItemStatus _status = ItemStatus.Ready;

    public ItemViewModel(CatalogRule rule, ScanResult scan)
    {
        Rule = rule;
        Scan = scan;
    }

    public CatalogRule Rule { get; }
    public ScanResult Scan { get; private set; }
    public IReadOnlyList<string> RunningProcesses { get; private set; } = Array.Empty<string>();

    public event EventHandler? SelectionChanged;

    public string Name => Rule.Name;
    public string Category => Rule.Category;
    public CleanupTier Tier => Rule.Tier;
    public string TierKey => Rule.Tier.ToKey();
    public string TierDisplay => Rule.Tier.ToDisplay();

    public string PathText => Scan.ResolvedPaths.Count > 0
        ? string.Join("; ", Scan.ResolvedPaths)
        : (Rule.Paths.Count > 0 ? string.Join("; ", Rule.Paths) : Rule.Name);

    public string ShortPathText
    {
        get
        {
            var raw = Scan.ResolvedPaths.Count > 0
                ? Scan.ResolvedPaths[0]
                : (Rule.Paths.Count > 0 ? PathExpander.ExpandVariables(Rule.Paths[0]) : Rule.Name);

            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(profile)
                && raw.StartsWith(profile, StringComparison.OrdinalIgnoreCase))
            {
                var rest = raw.Substring(profile.Length).TrimStart('\\', '/');
                raw = string.IsNullOrEmpty(rest) ? "~" : @"…\" + rest;
            }

            if (Scan.ResolvedPaths.Count > 1)
                raw += $" (+{Scan.ResolvedPaths.Count - 1})";

            return raw;
        }
    }

    public long SizeBytes => Scan.Bytes;
    public string SizeText => FormatSize(Scan.Bytes);
    public string RegeneratesText => Rule.Regenerates ? "Yes" : "No";
    public bool IsIrreversible => Tier == CleanupTier.Risk && !Rule.Regenerates;
    public string TagText => IsIrreversible ? "Irreversible" : (Rule.Regenerates ? "Regenerates" : "One-time");
    public string Why => Rule.Why;
    public string Impact => Rule.Impact;
    public string Tooltip => string.IsNullOrEmpty(Rule.Impact) ? Rule.Why : $"{Rule.Why}\n\nImpact: {Rule.Impact}";
    public bool NeedsAdmin => Rule.NeedsAdmin;
    public string RunningActionText => RunningProcesses.Count > 0 ? $"Close {RunningProcesses[0]}…" : "App running";

    public bool IsEmptyOrMissing => Status == ItemStatus.Empty || Status == ItemStatus.NotFound || SizeBytes <= 0;

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (SetProperty(ref _isChecked, value))
                SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public ItemStatus Status
    {
        get => _status;
        private set
        {
            if (SetProperty(ref _status, value))
            {
                OnPropertyChanged(nameof(StatusKey));
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(IsSelectable));
                OnPropertyChanged(nameof(IsEmptyOrMissing));
                OnPropertyChanged(nameof(RunningActionText));
            }
        }
    }

    public string StatusKey => Status switch
    {
        ItemStatus.Ready => "ready",
        ItemStatus.Running => "running",
        ItemStatus.NeedsAdmin => "admin",
        ItemStatus.Empty => "empty",
        ItemStatus.NotFound => "notfound",
        ItemStatus.Cleaned => "cleaned",
        _ => "skipped"
    };

    public string StatusText => Status switch
    {
        ItemStatus.Ready => "Ready",
        ItemStatus.Running => "App running",
        ItemStatus.NeedsAdmin => "Needs admin",
        ItemStatus.Empty => "Empty (0 B)",
        ItemStatus.NotFound => "Not found",
        ItemStatus.Cleaned => "Cleaned",
        _ => "Skipped"
    };

    public bool IsSelectable => Status == ItemStatus.Ready;

    public void UpdateScan(ScanResult scan)
    {
        Scan = scan;
        OnPropertyChanged(nameof(SizeBytes));
        OnPropertyChanged(nameof(SizeText));
        OnPropertyChanged(nameof(PathText));
        OnPropertyChanged(nameof(ShortPathText));
        OnPropertyChanged(nameof(IsEmptyOrMissing));
    }

    /// <summary>Recomputes the status after a scan/elevation check.</summary>
    public void Evaluate(bool isAdmin, IReadOnlyList<string> runningProcesses)
    {
        RunningProcesses = runningProcesses;

        if (!Scan.Exists)
            Status = ItemStatus.NotFound;
        else if (Rule.NeedsAdmin && !isAdmin)
            Status = ItemStatus.NeedsAdmin;
        else if (Scan.Bytes <= 0)
            Status = ItemStatus.Empty;
        else if (runningProcesses.Count > 0)
            Status = ItemStatus.Running;
        else
            Status = ItemStatus.Ready;

        if (Status == ItemStatus.Ready && Tier == CleanupTier.Safe)
            IsChecked = true;
        else if (Status != ItemStatus.Ready)
            IsChecked = false;
    }

    public void MarkClosed()
    {
        RunningProcesses = Array.Empty<string>();
        Status = Scan.Bytes <= 0 ? ItemStatus.Empty : ItemStatus.Ready;
        IsChecked = Status == ItemStatus.Ready && Tier == CleanupTier.Safe;
    }

    public void MarkCleaned()
    {
        Status = ItemStatus.Cleaned;
        IsChecked = false;
    }

    public void MarkSkipped()
    {
        Status = ItemStatus.Skipped;
        IsChecked = false;
    }

    public static string FormatSize(long bytes)
    {
        const double kb = 1024d, mb = kb * 1024d, gb = mb * 1024d;
        if (bytes >= gb)
            return (bytes / gb).ToString("0.00") + " GB";
        if (bytes >= mb)
            return (bytes / mb).ToString("0.0") + " MB";
        if (bytes >= kb)
            return (bytes / kb).ToString("0") + " KB";
        return bytes + " B";
    }
}
