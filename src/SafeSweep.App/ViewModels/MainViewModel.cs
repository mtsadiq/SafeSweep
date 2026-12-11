using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using SafeSweep.App.Services;
using SafeSweep.Core.Models;
using SafeSweep.Core.Services;

namespace SafeSweep.App.ViewModels;

public sealed class CleanSummary
{
    public long FreedBytes { get; set; }
    public int Cleaned { get; set; }
    public int Skipped { get; set; }
    public List<string> Errors { get; } = new();
    public double FreedGb => FreedBytes / 1024d / 1024d / 1024d;
}

public sealed class MainViewModel : ObservableObject
{
    private static readonly string[] PreferredCategoryOrder =
    {
        "AI / ML", "Dev Tools", "Browsers", "Windows System", "Communication", "Media", "Other"
    };

    private readonly Scanner _scanner = new();
    private readonly ActivityLogger _logger = new();
    private readonly Cleaner _cleaner;
    private IReadOnlyList<CatalogRule>? _rules;

    private DriveItem? _selectedDrive;
    private string _selectedCategory = "All categories";
    private string _statusText = "Ready";
    private double _progressValue;
    private bool _isScanning;

    public MainViewModel()
    {
        _cleaner = new Cleaner(_scanner, _logger);
        IsAdmin = ElevationHelper.IsAdministrator();

        foreach (var drive in DriveItem.Load())
            Drives.Add(drive);
        SelectedDrive = Drives.FirstOrDefault();

        SafeItems = new ObservableCollection<ItemViewModel>();
        ModerateItems = new ObservableCollection<ItemViewModel>();
        RiskItems = new ObservableCollection<ItemViewModel>();

        BuildCategories();

        _rules = TryLoadRules();
    }

    public ObservableCollection<DriveItem> Drives { get; } = new();
    public ObservableCollection<ItemViewModel> Items { get; } = new();
    public ObservableCollection<ItemViewModel> SafeItems { get; }
    public ObservableCollection<ItemViewModel> ModerateItems { get; }
    public ObservableCollection<ItemViewModel> RiskItems { get; }
    public ObservableCollection<string> Categories { get; } = new();

    public bool IsAdmin { get; }
    public string ElevationText => IsAdmin ? "Administrator" : "Standard user";
    public string VersionText { get; } = "v" + (Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3)
        ?? "0.1.0");

    public DriveItem? SelectedDrive
    {
        get => _selectedDrive;
        set => SetProperty(ref _selectedDrive, value);
    }

    public string SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value))
                RebuildTierCollections();
        }
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public double ProgressValue
    {
        get => _progressValue;
        set => SetProperty(ref _progressValue, value);
    }

    public bool IsScanning
    {
        get => _isScanning;
        private set => SetProperty(ref _isScanning, value);
    }

    public string SafeTotalText => FormatTotal(CleanupTier.Safe);
    public string ModerateTotalText => FormatTotal(CleanupTier.Moderate);
    public string RiskTotalText => FormatTotal(CleanupTier.Risk);
    public string SelectedTotalText => ItemViewModel.FormatSize(
        Items.Where(i => i.IsChecked && i.IsSelectable).Sum(i => i.SizeBytes));

    public IReadOnlyList<CatalogRule> Rules => _rules ??= TryLoadRules();
    public string LogPath => _logger.LogPath;

    private static IReadOnlyList<CatalogRule> TryLoadRules()
    {
        try
        {
            return CatalogLoader.LoadDefault();
        }
        catch
        {
            return Array.Empty<CatalogRule>();
        }
    }

    private void BuildCategories()
    {
        Categories.Clear();
        Categories.Add("All categories");

        var present = Rules.Select(r => r.Category).Distinct().ToList();
        foreach (var category in PreferredCategoryOrder)
        {
            if (present.Contains(category))
                Categories.Add(category);
        }
        foreach (var extra in present.Where(c => !PreferredCategoryOrder.Contains(c)))
            Categories.Add(extra);
    }

    public async Task ScanAsync(CancellationToken cancellationToken = default)
    {
        if (IsScanning)
            return;

        IsScanning = true;
        StatusText = "Scanning catalog…";
        ProgressValue = 0;

        try
        {
            foreach (var item in Items)
                item.SelectionChanged -= OnItemSelectionChanged;
            Items.Clear();
            RebuildTierCollections();
            RecomputeTotals();

            var rules = Rules;
            var done = 0;

            foreach (var rule in rules)
            {
                cancellationToken.ThrowIfCancellationRequested();

                ScanResult scan;
                IReadOnlyList<string> running = Array.Empty<string>();
                try
                {
                    scan = await Task.Run(() => _scanner.Scan(rule, cancellationToken), cancellationToken);
                    if (rule.ProcessesToClose.Count > 0)
                        running = await Task.Run(() => ProcessChecker.Running(rule.ProcessesToClose), cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    scan = new ScanResult { RuleId = rule.Id, Exists = false };
                    StatusText = $"Skipped {rule.Name}: {ex.Message}";
                }

                var item = new ItemViewModel(rule, scan);
                item.SelectionChanged += OnItemSelectionChanged;
                item.Evaluate(IsAdmin, running);
                Items.Add(item);

                done++;
                ProgressValue = rules.Count == 0 ? 0 : done * 100.0 / rules.Count;
                StatusText = $"Scanning… {done}/{rules.Count}";
            }

            RebuildTierCollections();
            RecomputeTotals();
            StatusText = "Scan complete";
            ProgressValue = 0;
        }
        finally
        {
            IsScanning = false;
        }
    }

    public async Task RefreshItemAsync(ItemViewModel item, CancellationToken cancellationToken = default)
    {
        try
        {
            var scan = await Task.Run(() => _scanner.Scan(item.Rule, cancellationToken), cancellationToken);
            var running = item.Rule.ProcessesToClose.Count > 0
                ? await Task.Run(() => ProcessChecker.Running(item.Rule.ProcessesToClose), cancellationToken)
                : Array.Empty<string>();
            item.UpdateScan(scan);
            item.Evaluate(IsAdmin, running);
            RecomputeTotals();
        }
        catch
        {
            // ignore refresh failures
        }
    }

    public IReadOnlyList<ItemViewModel> GetSelected()
        => Items.Where(i => i.IsChecked && i.IsSelectable).ToList();

    public async Task<CleanSummary> CleanAsync(IReadOnlyList<ItemViewModel> items, CancellationToken cancellationToken = default)
    {
        var summary = new CleanSummary();
        if (items.Count == 0)
            return summary;

        StatusText = "Cleaning…";
        ProgressValue = 0;
        var index = 0;

        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (item.Rule.NeedsAdmin && !IsAdmin)
            {
                item.MarkSkipped();
                summary.Skipped++;
                continue;
            }

            if (item.RunningProcesses.Count > 0)
            {
                item.MarkSkipped();
                summary.Skipped++;
                continue;
            }

            try
            {
                var result = await Task.Run(
                    () => _cleaner.Clean(item.Rule, item.Scan.ResolvedPaths, cancellationToken),
                    cancellationToken);

                summary.FreedBytes += result.FreedBytes;
                summary.Errors.AddRange(result.Errors);

                if (result.DeletedCount > 0 || result.FreedBytes > 0)
                {
                    item.MarkCleaned();
                    summary.Cleaned++;
                }
                else
                {
                    item.MarkSkipped();
                    summary.Skipped++;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                item.MarkSkipped();
                summary.Skipped++;
                summary.Errors.Add($"{item.Name}: {ex.Message}");
            }

            index++;
            ProgressValue = index * 100.0 / items.Count;
            StatusText = $"Cleaning… {index}/{items.Count}";
        }

        RecomputeTotals();
        StatusText = summary.FreedBytes > 0
            ? $"Reclaimed {ItemViewModel.FormatSize(summary.FreedBytes)}"
            : "Cleaning complete";
        ProgressValue = 0;
        return summary;
    }

    private void OnItemSelectionChanged(object? sender, EventArgs e) => RecomputeTotals();

    private void RebuildTierCollections()
    {
        SafeItems.Clear();
        ModerateItems.Clear();
        RiskItems.Clear();

        var filter = SelectedCategory;
        foreach (var item in Items)
        {
            if (filter != "All categories" && item.Category != filter)
                continue;

            switch (item.Tier)
            {
                case CleanupTier.Safe:
                    SafeItems.Add(item);
                    break;
                case CleanupTier.Moderate:
                    ModerateItems.Add(item);
                    break;
                default:
                    RiskItems.Add(item);
                    break;
            }
        }
    }

    private void RecomputeTotals()
    {
        OnPropertyChanged(nameof(SafeTotalText));
        OnPropertyChanged(nameof(ModerateTotalText));
        OnPropertyChanged(nameof(RiskTotalText));
        OnPropertyChanged(nameof(SelectedTotalText));
    }

    private string FormatTotal(CleanupTier tier)
        => ItemViewModel.FormatSize(Items.Where(i => i.Tier == tier).Sum(i => i.SizeBytes));
}
