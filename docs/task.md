# SafeSweep — Task Board (Handoff)

_Last updated: 2026-12-11_

This is the single source of truth for progress. Update it whenever work
completes. Use `[x]` done, `[~]` in progress, `[ ]` todo. Keep the "Current
snapshot" section accurate — it tells the next agent where to start.

---

## 0. Current snapshot

- **Core project:** complete, builds clean.
- **App project:** builds clean (dotnet build SafeSweep.sln -c Debug -> 0 errors, 0 warnings).
- **MainWindow.xaml.cs:** implemented (ctor wiring, ConfigureGrid for all 3 grids, scan/clean handlers, running-row dialog flow, theme handlers, view-log/about/safety/admin handlers).
- **MainViewModel.LogPath:** added (public string LogPath => _logger.LogPath;).
- **Tests:** implemented as dependency-free console runner (	ests/SafeSweep.Tests/Program.cs); dotnet run --project tests/SafeSweep.Tests/SafeSweep.Tests.csproj -> 8 passed, 0 failed.
- **README:** added (README.md), plus .gitignore for GitHub.
- **HTML mockup:** approved (D:\00_Projects\WinClean\SafeSweep.html).

**Recommended next action:** Step 4 - manual smoke test the WPF app on Windows (dotnet run --project src/SafeSweep.App/SafeSweep.App.csproj): scan, totals/filter, theme switch, running-row dialog, clean flow, admin relaunch. Then Step 6 wrap-up as needed.

---

## 1. Build status (verified)

Command: `dotnet build SafeSweep.sln -c Debug`
Result: **SUCCEEDED - 0 errors, 0 warnings**.

```
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

---

## 2. Completed

### Solution & infrastructure
- [x] Create `SafeSweep.sln` with 3 projects and references
      (`App -> Core`, `Tests -> Core`).
- [x] Target `net6.0` / `net6.0-windows` to match installed SDK 6.0.428.
- [x] `SafeSweep.Core` builds with 0 warnings / 0 errors.

### Core (`src/SafeSweep.Core`) — done
- [x] `Models/CleanupTier.cs` + `CleanupTierParser` (Parse/TryParse/ToKey/ToDisplay).
- [x] `Models/CleanupAction.cs` + `CleanupActionParser` (7 actions).
- [x] `Models/CatalogRule.cs` (id, name, category, tier, paths, action, commands,
      processesToClose, needsAdmin, regenerates, impact, why).
- [x] `Models/ScanResult.cs`, `Models/CleanResult.cs` (+ `Merge`).
- [x] `Services/PathGuard.cs` (Normalize, IsWithin, IsProtected, Validate).
- [x] `Services/PathExpander.cs` (env vars, `~`, wildcard segments).
- [x] `Services/Scanner.cs` (resolve + size; skips reparse points).
- [x] `Services/Cleaner.cs` (deleteContents/deleteFiles/deleteDir/command/
      recycleBin/dismCleanup/powercfg; pre/post commands; logs summaries).
- [x] `Services/ProcessChecker.cs` (IsRunning / Running / ForceClose).
- [x] `Services/ActivityLogger.cs` (writes `%LOCALAPPDATA%\SafeSweep\logs\activity.log`).
- [x] `Services/CatalogLoader.cs` (embedded `LoadDefault`, file/JSON/stream loaders).
- [x] `Catalog/safe-sweep.catalog.json` with 26 seed rules (13 Safe, 7 Moderate, 6 Risk).
- [x] Embed catalog with `LogicalName="safe-sweep.catalog.json"`.

### App (`src/SafeSweep.App`) — partial
- [x] App build config: `ImplicitUsings` enabled in `SafeSweep.App.csproj` and
      `using System.IO;` added to `ThemeManager.cs` (Step 1 complete).
- [x] `App.xaml` / `App.xaml.cs` (merge Light theme; load theme + watch system on startup).
- [x] `Themes/Light.xaml` and `Themes/Dark.xaml` (28 brush keys each).
- [x] `Services/ThemeManager.cs` (Light/Dark/System, Apply/Load/Save/WatchSystem, registry detection).
- [x] `Services/ElevationHelper.cs` (IsAdministrator, RelaunchElevated).
- [x] `ViewModels/ObservableObject.cs`.
- [x] `ViewModels/ItemViewModel.cs` (`ItemStatus`, StatusKey/StatusText, Evaluate,
      MarkClosed/MarkCleaned/MarkSkipped, FormatSize).
- [x] `ViewModels/DriveItem.cs` (loads fixed drives).
- [x] `ViewModels/MainViewModel.cs` (rules, drives, categories, ScanAsync,
      RefreshItemAsync, GetSelected, CleanAsync, RebuildTierCollections, totals).
- [x] `RunningAppDialog.xaml` + `.cs` (cancel / re-check / force close).
- [x] `CleanConfirmDialog.xaml` + `.cs` (tier wording; Risk requires typing `CLEAN`).
- [x] `MainWindow.xaml` (full layout, styles, templates, chips, tabs, status bar;
      DataGrids intentionally column-less).

### Reference
- [x] Interactive HTML mockup at `D:\00_Projects\WinClean\SafeSweep.html` (approved).

---

## 3. In progress / broken

- [ ] Smoke test not run in this session (build + automated tests verified only).
- [ ] No git repo initialized yet (user plans to upload to GitHub).

---

## 4. Remaining work (ordered)

### Step 1 — Fix App compile (unblocks everything) — DONE
- [x] Add `<ImplicitUsings>enable</ImplicitUsings>` to
      `src/SafeSweep.App/SafeSweep.App.csproj`.
- [x] Add `using System.IO;` to `Services/ThemeManager.cs` (Path/File/Directory).
- [x] Build: `dotnet build SafeSweep.sln` → now only the 34 expected
      `MainWindow.xaml` missing-handler errors remain (next step).

### Step 2 — Implement `MainWindow.xaml.cs`
Replace the default template. Requirements:

- [ ] Fields: `private readonly MainViewModel _vm;` and
      `private CancellationTokenSource? _scanCts;`.
- [ ] Ctor: `InitializeComponent(); _vm = new MainViewModel(); DataContext = _vm;`
      then `ConfigureGrid(safeGrid); ConfigureGrid(moderateGrid); ConfigureGrid(riskGrid);`
- [ ] `ConfigureGrid(DataGrid grid)` — add 8 columns per `docs/layout.md` §5
      (checkbox, Name, Category, Location, Size, Regenerates, Why, Status),
      using `FindResource(...)` for templates/styles. Create new column instances
      per grid (cannot be shared).

Handlers referenced by `MainWindow.xaml` (must all exist):
- [ ] `Exit_Click` → `Close()`.
- [ ] `Scan_Click` → run `RunScanAsync(reset:true)` (also used by Refresh).
- [ ] `CancelScan_Click` → `_scanCts?.Cancel()`.
- [ ] `Clean_Click` → `var selected = _vm.GetSelected();` if empty show message;
      else show `CleanConfirmDialog(selected)`; if confirmed run
      `await _vm.CleanAsync(selected, token)` and show a summary (freed size,
      cleaned/skipped counts, errors).
- [ ] `RelaunchAdmin_Click` → `ElevationHelper.RelaunchElevated(); Close();`.
- [ ] `SafetyGuide_Click` → `MessageBox` with safety explanation.
- [ ] `About_Click` → `MessageBox` (name, version, catalog-driven note).
- [ ] `ThemeLight_Click` / `ThemeDark_Click` / `ThemeSystem_Click` →
      `ThemeManager.Apply(...)` + `ThemeManager.Save(...)`.
- [ ] `CleanupGrid_PreviewMouseLeftButtonDown` → find `DataGridRow` via
      `FindAncestor<DataGridRow>`; if the row item is `ItemViewModel` with
      `StatusKey == "running"`, open `RunningAppDialog(item.RunningProcesses)`;
      on `true`: `item.MarkClosed(); await _vm.RefreshItemAsync(item);`
      (mark `e.Handled = true` so selection doesn't fight the dialog).
- [ ] `ViewLog_Click` → if log file exists, open with
      `Process.Start(new ProcessStartInfo(path){ UseShellExecute = true })`,
      else show a message. Needs `MainViewModel.LogPath` (Step 3).
- [ ] `RunScanAsync(bool reset)` → new CTS; disable toolbar buttons (`scanBtn`,
      `cleanBtn`, `refreshBtn`); `try await _vm.ScanAsync(ct)`; catch
      `OperationCanceledException` (set status "Scan cancelled"); `finally`
      re-enable buttons, dispose/reset CTS.
- [ ] `FindAncestor<T>(DependencyObject)` helper using `VisualTreeHelper`
      (or `LogicalTreeHelper`) until `T` or null.

Add required usings: `System.Diagnostics`, `System.Windows.Controls`,
`System.Windows.Input`, `System.Windows.Media`, `SafeSweep.App.Services`,
`SafeSweep.App.ViewModels`.

### Step 3 — Small view-model fix (do together with Step 2 — needed for ViewLog)
- [x] Add to `MainViewModel`: `public string LogPath => _logger.LogPath;` (`_logger` already exists).
      (`_logger` already exists).

### Step 4 — Rebuild and fix
- [ ] `dotnet build SafeSweep.sln -c Debug` → 0 errors.
- [ ] `dotnet run --project src/SafeSweep.App/SafeSweep.App.csproj` and smoke test:
      scan completes, chips/totals populate, checkboxes work, category filter
      rebuilds tabs, theme switch works, running rows open the dialog,
      clean flow works (test with a tiny Safe item first).

### Step 5 — Tests (`tests/SafeSweep.Tests/Program.cs`)
Dependency-free runner: run checks, print PASS/FAIL, set non-zero exit code on
failure. Suggested coverage:
- [ ] `PathGuard.IsWithin` — same path, child, sibling, parent, case-insensitive,
      trailing separators.
- [ ] `PathGuard.IsProtected` — drive root, user profile, Windows, Program Files
      are protected; a cache subfolder is not.
- [ ] `PathGuard.Validate` — allows a path under an allowed root; denies a path
      outside all roots; denies a protected root.
- [ ] `CleanupTierParser.TryParse` / `ToKey` / `ToDisplay` for all tiers + invalid.
- [ ] `CleanupActionParser.TryParse` for all 7 actions + invalid.
- [ ] `CatalogLoader.LoadDefault()` → 26 rules; unique ids; every tier/action
      parses; non-empty `why`.
- [ ] `PathExpander.ExpandVariables` for `~`, `~/x`, `%TEMP%`.
- [ ] `ItemViewModel.FormatSize` boundaries (B/KB/MB/GB).
- [ ] Run: `dotnet run --project tests/SafeSweep.Tests/SafeSweep.Tests.csproj`.

### Step 6 — Documentation
- [x] Write `README.md`: what it is, build/run/test, safety model summary, how to add a catalog rule, log location, admin note.
      safety model summary, how to add a catalog rule, log location, admin note.
- [x] Keep `docs/task.md` updated as items complete.

### Step 7 — Optional / future
- [ ] Wire `CatalogLoader.LoadFromFile` to an optional user override catalog
      (e.g. `%LOCALAPPDATA%\SafeSweep\catalog.json`) with embedded fallback.
- [ ] Per-drive rule scoping (currently drives are informational only).
- [ ] Search/filter box over item names.
- [ ] Persist column widths / last selected category.
- [ ] Publish profile (self-contained / single-file) if distribution is needed.

---

## 5. File inventory and status

| Path | Status |
| --- | --- |
| `SafeSweep.sln` | done |
| `src/SafeSweep.Core/**` | done (builds) |
| `src/SafeSweep.App/SafeSweep.App.csproj` | done (`ImplicitUsings` enabled) |
| `src/SafeSweep.App/App.xaml(.cs)` | done |
| `src/SafeSweep.App/Themes/Light.xaml`, `Dark.xaml` | done |
| `src/SafeSweep.App/Services/ThemeManager.cs` | done |
| `src/SafeSweep.App/Services/ElevationHelper.cs` | done |
| `src/SafeSweep.App/ViewModels/*.cs` | done (includes `MainViewModel.LogPath`) |
| `src/SafeSweep.App/RunningAppDialog.xaml(.cs)` | done |
| `src/SafeSweep.App/CleanConfirmDialog.xaml(.cs)` | done |
| `src/SafeSweep.App/MainWindow.xaml` | done (column-less grids by design) |
| `src/SafeSweep.App/MainWindow.xaml.cs` | **default template — implement** |
| `tests/SafeSweep.Tests/Program.cs` | **default — write tests** |
| `README.md` | done |`n| `.gitignore` | done |
| `docs/blueprint.md`, `docs/layout.md`, `docs/task.md` | done |

---

## 6. Definition of done (v1)

- [x] `dotnet build SafeSweep.sln` succeeds with 0 errors.
- [ ] App launches and a full Scan populates all three tabs with sizes.
- [ ] Category filter and summary chips update correctly.
- [ ] Theme switch (Light/Dark/System) works live and persists.
- [ ] Safe clean works end-to-end; Moderate shows confirm; Risk requires `CLEAN`.
- [ ] Running-app rows open the dialog; force-close + re-check paths work.
- [ ] Non-admin users see `NeedsAdmin`; Relaunch as Administrator works.
- [ ] No deletion can escape `PathGuard` (verified by tests).
- [x] Test runner passes; README explains build/run/test and catalog extension.
