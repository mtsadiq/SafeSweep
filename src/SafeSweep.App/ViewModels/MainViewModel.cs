using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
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

public sealed class CategoryItem
{
    public CategoryItem(string name, long sizeBytes)
    {
        Name = name;
        SizeBytes = sizeBytes;
    }

    public string Name { get; }
    public long SizeBytes { get; }
    public string SizeText => ItemViewModel.FormatSize(SizeBytes);
}

public sealed class MainViewModel : ObservableObject
{
    private static readonly string[] PreferredCategoryOrder =
    {
        "Windows System", "Dev Tools", "Browsers", "AI / ML", "Communication", "Media", "Other"
    };

    private readonly Scanner _scanner = new();
    private readonly ActivityLogger _logger = new();
    private readonly Cleaner _cleaner;
    private IReadOnlyList<CatalogRule>? _rules;
    private static readonly string ScanCachePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SafeSweep", "last-scan.json");

    private DriveItem? _selectedDrive;
    private CategoryItem? _selectedCategoryItem;
    private string _selectedCategory = "All categories";
    private string _searchText = string.Empty;
    private bool _showEmptyItems;
    private CleanupTier _activeTier = CleanupTier.Safe;
    private bool _sortSizeDescending = true;
    private string _statusText = "Ready";
    private double _progressValue;
    private bool _isScanning;
    private bool _isCleaning;

    public MainViewModel()
    {
        _cleaner = new Cleaner(_scanner, _logger);
        IsAdmin = ElevationHelper.IsAdministrator();

        RefreshDrives();

        ActiveItems = new ObservableCollection<ItemViewModel>();
        CategoryItems = new ObservableCollection<CategoryItem>();

        _rules = TryLoadRules();
        LoadLastScan();
        RebuildCategories();
        RebuildActiveCollection();
        RecomputeTotals();
    }

    public ObservableCollection<DriveItem> Drives { get; } = new();
    public ObservableCollection<ItemViewModel> Items { get; } = new();
    public ObservableCollection<ItemViewModel> ActiveItems { get; }
    public ObservableCollection<CategoryItem> CategoryItems { get; }

    public bool IsAdmin { get; }
    public string ElevationText => IsAdmin ? "Administrator" : "Standard user";
    public string VersionText { get; } = "v" + UpdateService.GetCurrentVersion();

    public DriveItem? SelectedDrive
    {
        get => _selectedDrive;
        set => SetProperty(ref _selectedDrive, value);
    }

    public CategoryItem? SelectedCategoryItem
    {
        get => _selectedCategoryItem;
        set
        {
            if (SetProperty(ref _selectedCategoryItem, value) && value != null)
            {
                if (!string.Equals(_selectedCategory, value.Name, StringComparison.Ordinal))
                {
                    _selectedCategory = value.Name;
                    OnPropertyChanged(nameof(SelectedCategory));
                    RebuildActiveCollection();
                    RecomputeTotals();
                }
            }
        }
    }

    public string SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value))
            {
                var match = CategoryItems.FirstOrDefault(c => c.Name == value) ?? CategoryItems.FirstOrDefault();
                if (_selectedCategoryItem != match)
                {
                    _selectedCategoryItem = match;
                    OnPropertyChanged(nameof(SelectedCategoryItem));
                }
                RebuildActiveCollection();
                RecomputeTotals();
            }
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                RebuildActiveCollection();
                RecomputeTotals();
                OnPropertyChanged(nameof(HasSearchText));
            }
        }
    }

    public bool HasSearchText => !string.IsNullOrWhiteSpace(SearchText);

    public bool ShowEmptyItems
    {
        get => _showEmptyItems;
        set
        {
            if (SetProperty(ref _showEmptyItems, value))
            {
                RebuildCategories();
                RebuildActiveCollection();
                RecomputeTotals();
                OnPropertyChanged(nameof(CanShowEmptyQuick));
                OnPropertyChanged(nameof(EmptyStateSubtitle));
            }
        }
    }

    public CleanupTier ActiveTier
    {
        get => _activeTier;
        private set
        {
            if (SetProperty(ref _activeTier, value))
            {
                OnPropertyChanged(nameof(ActiveTierKey));
                OnPropertyChanged(nameof(ShowTierGuidance));
                OnPropertyChanged(nameof(TierGuidanceText));
                RebuildActiveCollection();
                RecomputeTotals();
            }
        }
    }

    public string ActiveTierKey => ActiveTier.ToKey();

    public bool SortSizeDescending
    {
        get => _sortSizeDescending;
        private set
        {
            if (SetProperty(ref _sortSizeDescending, value))
            {
                OnPropertyChanged(nameof(SizeSortHeaderText));
                RebuildActiveCollection();
            }
        }
    }

    public string SizeSortHeaderText => SortSizeDescending ? "SIZE ↓" : "SIZE ↑";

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
        private set
        {
            if (SetProperty(ref _isScanning, value))
            {
                OnPropertyChanged(nameof(IsBusy));
                OnPropertyChanged(nameof(CanClean));
            }
        }
    }

    public bool IsCleaning
    {
        get => _isCleaning;
        private set
        {
            if (SetProperty(ref _isCleaning, value))
            {
                OnPropertyChanged(nameof(IsBusy));
                OnPropertyChanged(nameof(CanClean));
            }
        }
    }

    public bool IsBusy => IsScanning || IsCleaning;

    public string SafeTotalText => FormatTierTotal(CleanupTier.Safe);
    public string ModerateTotalText => FormatTierTotal(CleanupTier.Moderate);
    public string RiskTotalText => FormatTierTotal(CleanupTier.Risk);
    public string SafeCountText => FormatTierCount(CleanupTier.Safe);
    public string ModerateCountText => FormatTierCount(CleanupTier.Moderate);
    public string RiskCountText => FormatTierCount(CleanupTier.Risk);

    public int EmptyItemsCount => Items.Count(i => i.Status != ItemStatus.Cleaned && i.SizeBytes <= 0);
    public string EmptyItemsCountText => $"Show empty / not found ({EmptyItemsCount})";
    public bool HasEmptyItems => EmptyItemsCount > 0;
    public bool CanShowEmptyQuick => !ShowEmptyItems && HasEmptyItems;

    public long SelectedBytes => Items.Where(i => i.Status != ItemStatus.Cleaned && i.IsChecked && i.IsSelectable).Sum(i => i.SizeBytes);
    public string SelectedTotalText => ItemViewModel.FormatSize(SelectedBytes);
    public bool HasSelectedItems => Items.Any(i => i.Status != ItemStatus.Cleaned && i.IsChecked && i.IsSelectable);
    public bool CanClean => !IsBusy && HasSelectedItems;
    public string CleanButtonText => HasSelectedItems ? $"Clean Selected ({SelectedTotalText})" : "Clean Selected";

    public bool IsActiveListEmpty => ActiveItems.Count == 0;
    public string EmptyStateTitle => Items.Count == 0
        ? "Ready to scan your PC"
        : $"You're all clear — nothing to clean in {ActiveTier.ToDisplay()}";

    public string EmptyStateSubtitle => Items.Count == 0
        ? "Click Scan to check your system for temporary files and safe-to-remove caches."
        : (HasSearchText
            ? "No items match your current filter. Try clearing the search box."
            : (CanShowEmptyQuick
                ? "Empty (0 B) and missing locations are hidden automatically to keep things tidy."
                : "No items in this view."));

    public bool ShowTierGuidance => ActiveTier == CleanupTier.Moderate || ActiveTier == CleanupTier.Risk;
    public string TierGuidanceText => ActiveTier switch
    {
        CleanupTier.Moderate => "Moderate tier: Safe to delete, though these caches may take time or bandwidth to rebuild or re-download.",
        CleanupTier.Risk => "Risk tier: High-impact or irreversible actions (such as Windows.old or System Restore Points). Requires typing CLEAN to confirm.",
        _ => string.Empty
    };

    public bool? AllVisibleReadySelected
    {
        get
        {
            var ready = ActiveItems.Where(i => i.IsSelectable).ToList();
            if (ready.Count == 0)
                return false;
            var checkedCount = ready.Count(i => i.IsChecked);
            if (checkedCount == 0)
                return false;
            if (checkedCount == ready.Count)
                return true;
            return null;
        }
        set
        {
            ToggleSelectAllVisible(value == true);
        }
    }

    public IReadOnlyList<CatalogRule> Rules => _rules ??= TryLoadRules();
    public string LogPath => _logger.LogPath;

    public void SetActiveTier(CleanupTier tier) => ActiveTier = tier;

    public void ToggleSizeSort() => SortSizeDescending = !SortSizeDescending;

    public void ClearSearch() => SearchText = string.Empty;

    public void ToggleSelectAllVisible(bool selectAll)
    {
        foreach (var item in ActiveItems.Where(i => i.IsSelectable))
            item.IsChecked = selectAll;
        RecomputeTotals();
    }

    public void RefreshDrives()
    {
        var previousRoot = SelectedDrive?.Root;
        Drives.Clear();
        foreach (var drive in DriveItem.Load())
            Drives.Add(drive);
        SelectedDrive = Drives.FirstOrDefault(d => string.Equals(d.Root, previousRoot, StringComparison.OrdinalIgnoreCase))
            ?? Drives.FirstOrDefault();
    }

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

    private void RebuildCategories()
    {
        var catTotals = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Items)
        {
            if (item.Status == ItemStatus.Cleaned)
                continue;
            if (!ShowEmptyItems && item.SizeBytes <= 0)
                continue;

            catTotals[item.Category] = catTotals.TryGetValue(item.Category, out var sum)
                ? sum + item.SizeBytes
                : item.SizeBytes;
        }

        // Before first scan (Items empty), show preferred categories from catalog rules with 0 B
        if (Items.Count == 0)
        {
            foreach (var cat in Rules.Select(r => r.Category).Distinct())
                catTotals.TryAdd(cat, 0);
        }

        var totalAll = catTotals.Values.Sum();
        var next = new List<CategoryItem> { new("All categories", totalAll) };

        foreach (var cat in PreferredCategoryOrder)
        {
            if (catTotals.TryGetValue(cat, out var bytes))
                next.Add(new CategoryItem(cat, bytes));
        }
        foreach (var kv in catTotals.Where(k => !PreferredCategoryOrder.Contains(k.Key)).OrderBy(k => k.Key))
            next.Add(new CategoryItem(kv.Key, kv.Value));

        CategoryItems.Clear();
        foreach (var c in next)
            CategoryItems.Add(c);

        if (!CategoryItems.Any(c => string.Equals(c.Name, _selectedCategory, StringComparison.OrdinalIgnoreCase)))
        {
            _selectedCategory = "All categories";
            OnPropertyChanged(nameof(SelectedCategory));
        }

        _selectedCategoryItem = CategoryItems.FirstOrDefault(c =>
            string.Equals(c.Name, _selectedCategory, StringComparison.OrdinalIgnoreCase)) ?? CategoryItems.FirstOrDefault();
        OnPropertyChanged(nameof(SelectedCategoryItem));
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
            RebuildCategories();
            RebuildActiveCollection();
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

            RefreshDrives();
            RebuildCategories();
            RebuildActiveCollection();
            RecomputeTotals();
            var cleanableCount = Items.Count(i => i.SizeBytes > 0);
            StatusText = $"Scan complete ({DateTime.Now:t}) · {cleanableCount} cleanable items found";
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
            RebuildCategories();
            RebuildActiveCollection();
            RecomputeTotals();
        }
        catch
        {
            // ignore refresh failures
        }
    }

    public IReadOnlyList<ItemViewModel> GetSelected()
        => Items.Where(i => i.Status != ItemStatus.Cleaned && i.IsChecked && i.IsSelectable).ToList();

    public async Task<CleanSummary> CleanAsync(IReadOnlyList<ItemViewModel> items, CancellationToken cancellationToken = default)
    {
        var summary = new CleanSummary();
        if (items.Count == 0)
            return summary;

        IsCleaning = true;
        StatusText = "Cleaning…";
        ProgressValue = 0;
        var index = 0;

        try
        {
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

            RefreshDrives();
            RebuildCategories();
            RebuildActiveCollection();
            RecomputeTotals();
            SaveLastScan();
            StatusText = summary.FreedBytes > 0
                ? $"Reclaimed {ItemViewModel.FormatSize(summary.FreedBytes)}"
                : "Cleaning complete";
            ProgressValue = 0;
            return summary;
        }
        finally
        {
            IsCleaning = false;
        }
    }

    private void OnItemSelectionChanged(object? sender, EventArgs e) => RecomputeTotals();

    private IEnumerable<ItemViewModel> QueryTierItems(CleanupTier tier)
    {
        var q = SearchText.Trim();
        var filterCat = SelectedCategory;

        var filtered = Items.Where(item =>
        {
            if (item.Status == ItemStatus.Cleaned)
                return false;
            if (item.Tier != tier)
                return false;
            if (filterCat != "All categories" && item.Category != filterCat)
                return false;
            if (!ShowEmptyItems && item.SizeBytes <= 0)
                return false;

            if (!string.IsNullOrEmpty(q))
            {
                var matches = item.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.Category.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.Why.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.PathText.Contains(q, StringComparison.OrdinalIgnoreCase);
                if (!matches)
                    return false;
            }
            return true;
        });

        return SortSizeDescending
            ? filtered.OrderByDescending(i => i.SizeBytes).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            : filtered.OrderBy(i => i.SizeBytes).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase);
    }

    private void RebuildActiveCollection()
    {
        ActiveItems.Clear();
        foreach (var item in QueryTierItems(ActiveTier))
            ActiveItems.Add(item);

        OnPropertyChanged(nameof(IsActiveListEmpty));
        OnPropertyChanged(nameof(EmptyStateTitle));
        OnPropertyChanged(nameof(EmptyStateSubtitle));
        OnPropertyChanged(nameof(AllVisibleReadySelected));
    }

    private void RecomputeTotals()
    {
        OnPropertyChanged(nameof(SafeTotalText));
        OnPropertyChanged(nameof(ModerateTotalText));
        OnPropertyChanged(nameof(RiskTotalText));
        OnPropertyChanged(nameof(SafeCountText));
        OnPropertyChanged(nameof(ModerateCountText));
        OnPropertyChanged(nameof(RiskCountText));
        OnPropertyChanged(nameof(EmptyItemsCount));
        OnPropertyChanged(nameof(EmptyItemsCountText));
        OnPropertyChanged(nameof(HasEmptyItems));
        OnPropertyChanged(nameof(CanShowEmptyQuick));
        OnPropertyChanged(nameof(EmptyStateSubtitle));
        OnPropertyChanged(nameof(SelectedTotalText));
        OnPropertyChanged(nameof(HasSelectedItems));
        OnPropertyChanged(nameof(CanClean));
        OnPropertyChanged(nameof(CleanButtonText));
        OnPropertyChanged(nameof(AllVisibleReadySelected));
    }

    private string FormatTierTotal(CleanupTier tier)
        => ItemViewModel.FormatSize(QueryTierItems(tier).Sum(i => i.SizeBytes));

    private string FormatTierCount(CleanupTier tier)
    {
        var count = QueryTierItems(tier).Count();
        return count == 1 ? "1 item" : $"{count} items";
    }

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
                Items = Items
                    .Where(i => i.Status != ItemStatus.Cleaned)
                    .Select(i => new ScanCacheEntry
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
                var running = rule.ProcessesToClose.Count > 0
                    ? ProcessChecker.Running(rule.ProcessesToClose)
                    : Array.Empty<string>();
                var vm = new ItemViewModel(rule, scan);
                vm.SelectionChanged += OnItemSelectionChanged;
                vm.Evaluate(IsAdmin, running);
                Items.Add(vm);
            }

            var when = data.SavedUtc.ToLocalTime();
            StatusText = Items.Count > 0
                ? $"Showing last scan ({when:g}). Press Rescan for live results."
                : "Ready - press Scan to analyze";
        }
        catch
        {
            StatusText = "Ready - press Scan to analyze";
        }
    }
}
