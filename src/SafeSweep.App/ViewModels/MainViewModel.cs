using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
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
    private static readonly string ScanCachePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SafeSweep", "last-scan.json");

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
        LoadLastScan();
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
            StatusText = $"Scan complete ({DateTime.Now:t})";
            ProgressValue = 0;
            SaveLastScan();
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

    private sealed class ScanCacheEntry
    {
        public string RuleId { get; set; } = string.Empty;
        public long Bytes { get; set; }
        public bool Exists { get; set; }
        public List<string> Paths { get; set; } = new();
    }

    private sealed class ScanCacheFile
    {
        public DateTime SavedUtc { get; set; }
        public List<ScanCacheEntry> Items { get; set; } = new();
    }

    private void SaveLastScan()
    {
        try
        {
            var data = new ScanCacheFile
            {
                SavedUtc = DateTime.UtcNow,
                Items = Items.Select(i => new ScanCacheEntry
                {
                    RuleId = i.Rule.Id,
                    Bytes = i.Scan.Bytes,
                    Exists = i.Scan.Exists,
                    Paths = i.Scan.ResolvedPaths.ToList()
                }).ToList()
            };

            Directory.CreateDirectory(Path.GetDirectoryName(ScanCachePath)!);
            var json = JsonSerializer.Serialize(data);
            File.WriteAllText(ScanCachePath, json);
        }
        catch
        {
            // cache is best-effort
        }
    }

    private void LoadLastScan()
    {
        try
        {
            if (!File.Exists(ScanCachePath))
            {
                StatusText = "Ready - press Scan to analyze";
                return;
            }

            var json = File.ReadAllText(ScanCachePath);
            var data = JsonSerializer.Deserialize<ScanCacheFile>(json);
            if (data == null || data.Items.Count == 0)
            {
                StatusText = "Ready - press Scan to analyze";
                return;
            }

            var map = data.Items
                .Where(i => !string.IsNullOrWhiteSpace(i.RuleId))
                .GroupBy(i => i.RuleId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            foreach (var item in Items)
                item.SelectionChanged -= OnItemSelectionChanged;
            Items.Clear();

            foreach (var rule in Rules)
            {
                if (!map.TryGetValue(rule.Id, out var cached))
                    continue;

                var scan = new ScanResult
                {
                    RuleId = rule.Id,
                    Bytes = cached.Bytes,
                    Exists = cached.Exists,
                    ResolvedPaths = cached.Paths ?? new List<string>()
                };
                var vm = new ItemViewModel(rule, scan);
                vm.SelectionChanged += OnItemSelectionChanged;
                vm.Evaluate(IsAdmin, Array.Empty<string>());
                Items.Add(vm);
            }

            RebuildTierCollections();
            RecomputeTotals();
            var when = data.SavedUtc.ToLocalTime();
            StatusText = Items.Count > 0
                ? $"Showing last scan ({when:g}). Press Scan/Refresh to rescan."
                : "Ready - press Scan to analyze";
        }
        catch
        {
            StatusText = "Ready - press Scan to analyze";
        }
    }
}
