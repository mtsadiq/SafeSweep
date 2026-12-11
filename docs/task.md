# SafeSweep — Task Board (Handoff)

_Last updated: 2026-12-11_

This is the single source of truth for progress. Update it whenever work
completes. Use `[x]` done, `[~]` in progress, `[ ]` todo. Keep the "Current
snapshot" section accurate — it tells the next agent where to start.

---

## 0. Current snapshot

- **Core project:** complete, builds clean (38 catalog rules, Recycle Bin & Shadow Copy scanners fixed).
- **App project:** builds clean (`dotnet build SafeSweep.sln -c Debug` -> 0 errors, 0 warnings).
- **MainWindow.xaml.cs:** redesigned for v0.2.0 v2 UI (hide `0 B` / `Not found` items, 5-column DataGrid with Select-All & numeric Size sort, unified tier cards, true Dark Mode + DWM title bar, inline banners, drive free-space refresh).
- **MainViewModel.LogPath:** added (`public string LogPath => _logger.LogPath;`).
- **Tests:** implemented as dependency-free console runner (`tests/SafeSweep.Tests/Program.cs`); `dotnet run --project tests/SafeSweep.Tests/SafeSweep.Tests.csproj` -> **9 passed, 0 failed**.
- **GitHub & Releases:** repo initialized and pushed (`github.com/mtsadiq/SafeSweep`), tagged `v0.1.0`–`v0.1.3` with automated Inno Setup + portable zip release workflow.
- **HTML mockups:** v0.1.x (`D:\00_Projects\SoftSweep\SafeSweep.html`) and v0.2.0 redesign (`D:\00_Projects\SoftSweep\SafeSweep-UI-Mockup-v2.html`, approved).

- **Installer & Updater:** `UpdateService` detects per-user `%LOCALAPPDATA%\Programs` and `unins000.exe` Setup installs; `SafeSweep.iss` updated with `CloseApplications=yes`, `RestartApplications=yes`, and `SafeSweep.ico` (`v0.2.0`).

**Recommended next action:** Commit changes and push tag `v0.2.0` to GitHub (`git tag v0.2.0 && git push origin main --tags`) so GitHub Actions builds and publishes `SafeSweep-Setup-win-x64.exe` and `SafeSweep-win-x64-portable.zip`.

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
- [x] Interactive HTML mockup at `D:\00_Projects\SoftSweep\SafeSweep.html` (v0.1.x approved) and `D:\00_Projects\SoftSweep\SafeSweep-UI-Mockup-v2.html` (v0.2.0 approved).

---

## 3. In progress / broken

- [x] Git repo initialized and pushed to `github.com/mtsadiq/SafeSweep` (`v0.1.0`–`v0.1.3`).
- [x] v0.2.0 Task 2 (WPF v2 UI redesign) complete; build and tests passing.
- [x] v0.2.0 Task 3 (Updater/Installer fixes & v0.2.0 release prep) complete; ready to commit & tag `v0.2.0`.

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
| `src/SafeSweep.App/MainWindow.xaml.cs` | done (v0.1.x) |
| `tests/SafeSweep.Tests/Program.cs` | done (9 tests passing) |
| `README.md` | done |
| `.gitignore` | done |
| `docs/blueprint.md`, `docs/layout.md`, `docs/task.md` | done |

---

## 6. Definition of done (v1 / v0.1.x — complete)

- [x] `dotnet build SafeSweep.sln` succeeds with 0 errors.
- [x] App launches and a full Scan populates all three tabs with sizes.
- [x] Category filter and summary chips update correctly.
- [x] Theme switch (Light/Dark/System) works live and persists.
- [x] Safe clean works end-to-end; Moderate shows confirm; Risk requires `CLEAN`.
- [x] Running-app rows open the dialog; force-close + re-check paths work.
- [x] Non-admin users see `NeedsAdmin`; Relaunch as Administrator works.
- [x] No deletion can escape `PathGuard` (verified by tests).
- [x] Test runner passes; README explains build/run/test and catalog extension.

---

## 7. v0.2.0 Checklist (Core Polish & v2 UI)

### Task 1 — Safety & Scanner Fixes + Expanded C: Drive Catalog — DONE
- [x] Fix `Scanner.cs` & `Cleaner.cs`: measure Recycle Bin via `SHQueryRecycleBin`, measure System Restore Points via `vssadmin list shadowstorage` (with `NeedsAdmin` fallback), check exit codes and measure before/after freed bytes on `Command` / `DismCleanup` / `Powercfg`.
- [x] Fix unsafe/broken rules in `safe-sweep.catalog.json`: WinGet narrowed to cache-only paths, `Windows Temp` marked `needsAdmin: true`, `Windows Logs` narrowed to `CBS`/`DISM` under Moderate, removed blanket Antigravity & WSL rules, expanded Chrome/Edge to all profiles + `GPUCache`, added missing `processesToClose` (`studio64`, `ollama`, `LM Studio`), replaced hardcoded `C:\` with env vars.
- [x] Add high-value `C:` drive & app rules (38 total rules): Delivery Optimization Cache, DirectX & GPU Shader Caches, Windows Error Reporting archives, Crash Memory Dumps, Leftover GPU Driver Installers (`NVIDIA`/`AMD`/`Intel`), Firefox, Brave, Discord, Teams, Spotify, Yarn & uv, NuGet, Windows Upgrade temp (`$WINDOWS.~BT` / `$Windows.~WS`), `Windows.old`.
- [x] Update `SafeSweep.Tests` (9 passing tests including safety regressions).

### Task 2 — WPF v2 UI Redesign (Reference: `SafeSweep-UI-Mockup-v2.html`) — DONE
- [x] Hide `0 B` / `Not found` items by default + `"Show empty / not found (N)"` toggle + largest-first sort + friendly empty states.
- [x] Hide empty sidebar categories + show category size badges + read-only storage card.
- [x] Merge summary chips & tabs into unified clickable tier cards (`Safe`, `Moderate`, `Risk`) + Moderate/Risk guidance banners.
- [x] Refactor DataGrid to 5 spacious columns with Select-All header checkbox, numerical `SizeBytes` sort, and inline `Close <App>…` / `Run as Admin` action buttons.
- [x] Simplify toolbar (`Scan`/`Rescan`/`Cancel`, dynamic `Clean Selected (size)`, active theme highlight) and status bar (clean `v0.2.0` without hash, neutral `Standard user` pill, progress bar only when active).
- [x] Fix Dark Mode (dark title bar via DWM, themed tabs/menus/dialogs/inputs) and replace routine `MessageBox` popups with dismissible inline banners; refresh drive free space after cleaning and re-check running apps on cached scan load.

### Task 3 — Installer / Updater Fixes & v0.2.0 Release Prep — DONE
- [x] Fix `UpdateService.IsInstalledInProgramFiles` (`IsInstalledViaSetup`) to also detect per-user `%LOCALAPPDATA%\Programs\SafeSweep` and `unins000.exe` installs so Setup users receive the installer update.
- [x] Add `CloseApplications=yes`, `RestartApplications=yes`, and `Assets\SafeSweep.ico` in `SafeSweep.iss` / `SafeSweep.App.csproj`, sync fallback version to `0.2.0`, update README SmartScreen note, build Release & test.

---

## 8. Future Phases (Backlog)

### v0.3.0 — Multi-Drive & Applications
- [ ] Filter out virtual cloud mounts (e.g., Google Drive `G:`), add per-drive filtering + Large Files & Folders Finder (`C:`, `D:`, `E:`).
- [ ] Add Installed App Uninstaller (sorted by size) + Startup Manager.

### v0.4.0 — Safe Orphan Registry Cleaner
- [ ] Add Safe Orphan Registry Cleaner (ghost uninstall entries, dead startup entries, broken App Paths, MUI cache) with automatic `.reg` backup and one-click restore.
