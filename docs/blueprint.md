# SafeSweep — Blueprint

_Last updated: 2026-12-11_

This document describes the architecture, safety model, and design decisions for
SafeSweep so a new agent can continue the project without re-deriving context.
For the screen-by-screen UI spec see `docs/layout.md`. For the live status board
(what is done / what is left) see `docs/task.md`.

---

## 1. What SafeSweep is

SafeSweep is a Windows desktop disk-cleanup tool with an **explorer-style,
catalog-driven** UX. It does not scan the whole disk for "junk". Instead it reads
a curated catalog of known cleanable locations, measures each one, and presents
them grouped by a **risk tier** so the user can decide what to remove.

Core principles:

- **Catalog-driven** - every cleanable location is a JSON rule. Adding a location
  is a data change, not a code change.
- **Safety first** - size is shown before anything is deleted; deletion is gated
  by path validation, tier confirmation, and running-process checks.
- **Transparency** - each row explains *why* it is safe and *what* regenerates.
- **No surprises** - Safe items are one-confirm; Moderate gets a confirm dialog;
  Risk requires typing CLEAN.
- **Persistent last scan** - scan results are cached locally so reopening shows the
  previous scan until the user presses Scan/Refresh.
- **Updatable** - app shows version and can check/download the latest GitHub release.

### Non-goals (current scope)

- No full-disk junk scanner / heuristics engine.
- No custom user rules editor (catalog is embedded and edited at build time).
- No per-drive catalog filtering yet - drives only drive the free-space widget;
  scans currently evaluate the full catalog.
- No macOS/Linux build (WPF/Win32). No telemetry.
- Not cross-platform; Windows-only (WPF + Win32 shell APIs).

---

## 2. Tech stack and environment

| Item | Value |
| --- | --- |
| OS target | Windows 10/11 |
| Language / runtime | C# / .NET 6 |
| UI framework | WPF (`net6.0-windows`, `UseWPF=true`) |
| Core library | `net6.0` (UI-free, testable) |
| Serialization | `System.Text.Json` (built in) |
| Tests | dependency-free console runner (`net6.0`) |
| SDK present | .NET SDK `6.0.428` |

Why .NET 6 (not 8/10): the machine's active SDK is 6.0.428. Runtime 6/8/9/10 are
installed, but targeting `net6.0` matches the available SDK and builds offline.
Do **not** silently retarget without checking the SDK.

---

## 3. Solution structure

```
SafeSweep/
  SafeSweep.sln
  docs/                      <- these handoff docs
  src/
    SafeSweep.Core/          <- net6.0, no UI, all real logic
    SafeSweep.App/           <- net6.0-windows, WPF UI (WinExe)
  tests/
    SafeSweep.Tests/         <- net6.0 console test runner
```

Dependencies:

```
SafeSweep.App  ──> SafeSweep.Core
SafeSweep.Tests ──> SafeSweep.Core
```

The **Core** project must stay free of WPF types so it can be unit-tested and
reused (e.g. a future CLI). Everything that decides *what* and *how* to delete
lives in Core. The App only orchestrates and renders.

### Core files

| File | Responsibility |
| --- | --- |
| `Models/CleanupTier.cs` | `CleanupTier` enum + `CleanupTierParser` (`Parse`, `TryParse`, `ToKey`, `ToDisplay`) |
| `Models/CleanupAction.cs` | `CleanupAction` enum + `CleanupActionParser` |
| `Models/CatalogRule.cs` | One catalog rule (immutable `init` properties) |
| `Models/ScanResult.cs` | Scan output: `RuleId`, `Bytes`, `Exists`, `ResolvedPaths` |
| `Models/CleanResult.cs` | Clean output: `FreedBytes`, `DeletedCount`, `SkippedCount`, `Errors` |
| `Services/PathGuard.cs` | Central safety gate: `Normalize`, `IsWithin`, `IsProtected`, `Validate` |
| `Services/PathExpander.cs` | Expands env vars, leading `~`, and `*` / `?` wildcards; drops missing paths |
| `Services/Scanner.cs` | Resolves rule paths, computes directory sizes (skips reparse points) |
| `Services/Cleaner.cs` | Executes actions; enforces `PathGuard`; P/Invoke empty recycle bin; pre/post commands; logs |
| `Services/ProcessChecker.cs` | `IsRunning`, `Running`, `ForceClose` |
| `Services/ActivityLogger.cs` | Appends to `%LOCALAPPDATA%\SafeSweep\logs\activity.log`; exposes `LogPath` |
| `Services/CatalogLoader.cs` | Loads embedded `safe-sweep.catalog.json` (`LoadDefault`), plus `LoadFromFile` / `LoadFromJson` |
| `Catalog/safe-sweep.catalog.json` | Embedded catalog, 38 rules |

### App files

| File | Responsibility |
| --- | --- |
| `App.xaml` / `App.xaml.cs` | Merges `Themes/Light.xaml`; on startup loads theme + starts system-theme watch |
| `MainWindow.xaml` | Full UI (menu, toolbar, sidebar, chips, 3 DataGrid tabs, status bar) |
| `MainWindow.xaml.cs` | Code-behind: wires DataGrid columns, scan/clean/theme handlers, running-row dialog, update check, log open |
| `Themes/Light.xaml`, `Themes/Dark.xaml` | Resource dictionaries with 28 brush keys |
| `Services/ThemeManager.cs` | `ThemeMode` Light/Dark/System; `Apply`, `Load`, `Save`, `WatchSystem` |
| `Services/ElevationHelper.cs` | `IsAdministrator`, `RelaunchElevated` (UAC `runas`) |
| `Services/UpdateService.cs` | Checks GitHub latest release, downloads asset, launches installer / applies portable update |
| `ViewModels/ObservableObject.cs` | Minimal `INotifyPropertyChanged` base |
| `ViewModels/ItemViewModel.cs` | Row VM: status, selection, size/format, evaluate/mark methods |
| `ViewModels/DriveItem.cs` | Drive info for sidebar + free-space widget |
| `ViewModels/MainViewModel.cs` | Orchestration: rules, drives, categories, scan, clean, totals, last-scan cache, version |
| `RunningAppDialog.xaml(.cs)` | "App is running" dialog: cancel / re-check / force close |
| `CleanConfirmDialog.xaml(.cs)` | Cleanup confirmation; Risk tier requires typing `CLEAN` |

---

## 4. Runtime data flow

### Startup

1. `App.OnStartup` -> `ThemeManager.Load()` (applies saved Light/Dark/System) ->
   `ThemeManager.WatchSystem()` (re-applies when OS theme changes in System mode).
2. `MainWindow` ctor constructs `MainViewModel`, sets `DataContext`, and injects
   DataGrid columns (`ConfigureGrid` per grid).
3. `MainViewModel` ctor:
   - loads fixed drives via `DriveItem.Load()`, selects the first,
   - builds category list from rule categories (preferred order),
   - loads rules via `CatalogLoader.LoadDefault()` (embedded JSON),
   - loads last scan cache (`%LOCALAPPDATA%\SafeSweep\last-scan.json`) if present,
     so previous results show until Scan/Refresh.

### Scan

```
MainViewModel.ScanAsync(ct)
  for each rule:
    Scanner.Scan(rule)            -> paths expanded + bytes measured + Exists
    ProcessChecker.Running(...)   -> names from rule.processesToClose
    new ItemViewModel(rule, scan)
    item.Evaluate(isAdmin, running)
      -> NotFound | NeedsAdmin | Running | Ready
    Items.Add(item)
  RebuildTierCollections()        -> SafeItems / ModerateItems / RiskItems (category filter)
  RecomputeTotals()               -> Safe/Moderate/Risk/Selected text
```

Status precedence in `ItemViewModel.Evaluate` is: `NotFound` → `NeedsAdmin` →
`Running` → `Ready`. Only `Ready` rows are selectable. Safe + Ready rows are
auto-checked after evaluation.

### Clean

```
Clean_Click
  selected = MainViewModel.GetSelected()          // checked && IsSelectable
  CleanConfirmDialog(selected).ShowDialog()
    -> highest tier among selection decides wording + typing requirement
  MainViewModel.CleanAsync(selected, ct)
    for each item:
      skip if item.Rule.NeedsAdmin && !IsAdmin
      skip if item.RunningProcesses.Count > 0
      Cleaner.Clean(rule, scan.ResolvedPaths, ct)
      -> PathGuard.Validate every deletion against allowed roots
      -> deletes / recycle / command / dism / powercfg
      -> ActivityLogger.WriteSummary(...)
    mark items Cleaned / Skipped, update totals + status
```

### Running-app flow

Clicking a greyed-out (Running) row opens `RunningAppDialog`. It can:
- Cancel (no change),
- "I closed it — check again" → verifies via `ProcessChecker.Running`, or
- "Force close" → `ProcessChecker.ForceClose`, then verifies.

On success the handler must call `item.MarkClosed()` and then
`MainViewModel.RefreshItemAsync(item)` to re-measure and update totals.

---

## 5. Safety model (layers)

1. **Catalog allow-list.** Only paths resolved from a rule are ever considered.
2. **PathGuard gate.** Every delete target is validated with
   `PathGuard.Validate(target, allowedRoots)`:
   - target must not be a protected path, and
   - target must equal or live beneath one of the rule's allowed roots.
3. **Protected paths** (`PathGuard.IsProtected`): any drive root, the user
   profile root, `%WINDIR%`, `Program Files`, `Program Files (x86)`, `System32`,
   `ProgramData`, and Common Documents. These are never deletable even if a rule
   points at them.
4. **Reparse points / junctions** are skipped in both scanning and deletion.
5. **Locked / in-use files** are skipped and recorded in `CleanResult.Errors`
   (cleaning continues).
6. **Tiered confirmation UX.** Safe: single confirm. Moderate: confirm dialog.
   Risk: type `CLEAN` before the confirm button enables.
7. **Running-process guard.** Rules declare `processesToClose`; the row is
   `Running` (non-selectable) until those processes exit or are force-closed.
8. **Admin gating.** Rules with `needsAdmin` are `NeedsAdmin` and skipped when
   not elevated; UI offers "Relaunch as Administrator".
9. **Audit log.** Each clean writes a summary line + any errors to the activity
   log under `%LOCALAPPDATA%\SafeSweep\logs\activity.log`.

**Rule for future contributors:** never add a code path that deletes a path
without first passing it through `PathGuard.Validate` with the rule's allowed
roots. Do not weaken `IsProtected`.

---

## 6. Catalog schema

File: `src/SafeSweep.Core/Catalog/safe-sweep.catalog.json`
Embedded resource name: `safe-sweep.catalog.json` (set via `LogicalName`).

Top level: `{ "version": 1, "rules": [ ... ] }`

Each rule:

| Field | Type | Required | Notes |
| --- | --- | --- | --- |
| `id` | string | yes | Unique stable id, e.g. `safe.temp.user` |
| `name` | string | recommended | Display name |
| `category` | string | no (default `Other`) | Drives sidebar grouping |
| `tier` | `safe`\|`moderate`\|`risk` | yes | Parsed by `CleanupTierParser` |
| `paths` | string[] | no | Env vars, leading `~`, `*`/`?` wildcards allowed |
| `action` | enum (below) | yes | Parsed by `CleanupActionParser` |
| `command` | string | for `command` action | Run via `cmd.exe /c` |
| `preCommand` / `postCommand` | string | no | Run via `cmd.exe /c` before/after |
| `processesToClose` | string[] | no | Process names (`.exe` optional) |
| `needsAdmin` | bool | no (default false) | Skip unless elevated |
| `regenerates` | bool | no (default false in loader) | Shown as `Yes`/`No` |
| `impact` | string | no | Used in tooltips / confirmation |
| `why` | string | no | "Why it's safe" column text |

`action` values:

| Action | Behaviour |
| --- | --- |
| `deleteContents` | Delete every child entry inside each resolved directory, keep the directory |
| `deleteFiles` | Delete each resolved file (allowed roots = their parent directories) |
| `deleteDir` | Delete directory tree then recreate the empty directory |
| `command` | Run `command` via `cmd.exe /c` (does not delete directly) |
| `recycleBin` | Empty recycle bin via `SHEmptyRecycleBin` |
| `dismCleanup` | `dism.exe /Online /Cleanup-Image /StartComponentCleanup /ResetBase` |
| `powercfg` | `powercfg.exe /h off` (disables hibernation) |

Catalog (38 rules): 23 Safe, 8 Moderate, 7 Risk across categories
`Windows System`, `Dev Tools`, `Browsers`, `AI / ML`, `Communication`, `Media`.
Recycle Bin uses `SHQueryRecycleBin` to measure all local drives' Recycle Bins;
System Restore Points uses `vssadmin list shadowstorage` (with elevation fallback
so standard users see `Needs admin`). Edit this file to add/adjust rules, but
note it is **embedded**, so a rebuild is required for changes to take effect in
the app.

---

## 7. UI architecture (summary — details in `docs/layout.md`)

- MVVM-lite: `MainViewModel` + `ItemViewModel`, no MVVM framework.
- Data binding only; DataGrid columns are created in code-behind
  (`ConfigureGrid`) because WPF cannot share a `DataGridColumn` instance across
  three grids, while templates/styles can be shared via resources.
- Three grid collections (`SafeItems`, `ModerateItems`, `RiskItems`) are rebuilt
  from `Items` on scan and whenever the category filter changes.
- Theme switching replaces `Application.Resources.MergedDictionaries[0]` with
  `Themes/Light.xaml` or `Themes/Dark.xaml`; all brushes are `DynamicResource`.

---

## 8. Build, run, test

Run from the repo root (`D:\00_Projects\SoftSweep\SafeSweep`):

```powershell
dotnet build SafeSweep.sln

# Run the WPF app (Windows only)
dotnet run --project src/SafeSweep.App/SafeSweep.App.csproj

# Run the dependency-free test runner
dotnet run --project tests/SafeSweep.Tests/SafeSweep.Tests.csproj
```

Releases: GitHub Actions builds on `v*` tags and publishes `SafeSweep-Setup-win-x64.exe` (installer) and `SafeSweep-win-x64-portable.zip`.

Current build state and remaining work are tracked in `docs/task.md`.

---

## 9. Design decisions / constraints

- **Split Core vs App** so logic is testable without WPF.
- **Embedded catalog** keeps a single-file app easy, at the cost of requiring a
  rebuild to change rules. `CatalogLoader.LoadFromFile` already exists for a
  future external/override catalog; it is not wired to the UI yet.
- **Dependency-free tests** (console `Main` returning an exit code) to avoid
  NuGet restore in an offline environment. Do not assume xUnit/NUnit is
  available.
- **`ImplicitUsings`** is enabled in all three projects (Core, App, Tests).
  `ThemeManager` also needs an explicit `using System.IO;` because WPF's implicit
  using set does not include it. The only remaining App build errors are the
  not-yet-written `MainWindow.xaml` event handlers (see `docs/task.md`).
- **Drives are informational** today: `SelectedDrive` only feeds the free-space
  widget. Catalog rules are not filtered by drive. If per-drive behavior is
  desired later, add a drive scope to rules and filter in `ScanAsync`.

---

## 10. Extension guide

**Add a cleanable location**
1. Add a rule object to `safe-sweep.catalog.json` following the schema above.
2. Pick the correct tier (default to a higher-risk tier when unsure).
3. Provide `why` and `impact`; list `processesToClose` if the app typically
   holds the files open; set `needsAdmin` if the path needs elevation.
4. Rebuild; the rule appears in the corresponding tab after Scan.

**Add a new action type**
1. Add a member to `CleanupAction` and a case in `CleanupActionParser`.
2. Implement handling in `Cleaner.Clean` (must use `PathGuard` for any deletion).
3. Map it in the catalog JSON and document it in §6.

---

## 11. Roadmap (v0.2.0 – v0.4.0)

- **v0.2.0 (Core Polish & v2 UI):**
  - Safety/scanner fixes (WinGet cache-only, removed blanket Antigravity/WSL rules, Recycle Bin & Shadow Copy measurement, all browser profiles, expanded `C:` drive rules).
  - v2 WPF UI redesign (hide `0 B` / `Not found` items by default, unified tier cards, 5-column table, true Dark Mode, inline feedback banners, drive meter refresh).
  - Fix Inno Setup vs `UpdateService` detection for per-user `%LOCALAPPDATA%\Programs` installs and ship `v0.2.0` via GitHub Releases.
- **v0.3.0 (Multi-Drive & Apps):**
  - Large Files & Folders Finder across local drives (`C:`, `D:`, `E:`), ignoring virtual cloud mounts.
  - Installed App Uninstaller (sorted by size) + Startup Manager.
- **v0.4.0 (Safe Orphan Registry):**
  - Safe Orphan Registry Cleaner covering ghost uninstall entries, dead startup items, broken App Paths, and MUI cache, with automatic `.reg` backup and one-click restore.




