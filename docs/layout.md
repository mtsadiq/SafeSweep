# SafeSweep — UI Layout Specification

_Last updated: 2026-12-11_

This describes the WPF window layout implemented in
`src/SafeSweep.App/MainWindow.xaml`, the bindings it expects, the DataGrid column
set that must be injected in code-behind, the theme tokens, and the two dialogs.
The approved visual reference for v0.1.x was `D:\00_Projects\SoftSweep\SafeSweep.html`;
the approved v0.2.0 UI redesign mockup is `D:\00_Projects\SoftSweep\SafeSweep-UI-Mockup-v2.html`.
The WPF file is the source of truth for the real app.

---

## 1. Window at a glance

- Title: `SafeSweep — Guided Disk Cleanup`
- Default size `1280 x 820`, min `1040 x 640`, centered on screen.
- Root is a `Grid` with 4 rows: Menu (Auto), Toolbar (Auto), Body (*), Status (Auto).
- Colors are all `DynamicResource` so the theme can swap at runtime.

```
┌──────────────────────────────────────────────────────────────────────────────┐
│ File  Scan  Clean  Settings  Help                                            │  Menu (Row 0)
├──────────────────────────────────────────────────────────────────────────────┤
│ [⌕ Scan] [Clean Selected] [Refresh]                    [☀][☾][▣]  Free on 18 GB│  Toolbar (Row 1)
│                                                                    ▓▓▓▓▓░░░░░│
├───────────────┬──────────────────────────────────────────────────────────────┤
│ THIS PC       │  [SAFE 2.1 GB] [MODERATE 5.4 GB] [RISK 23.8 GB] [SELECTED 0] │  Chips
│  ▸ Local Disk │ ┌──────────────────────────────────────────────────────────┐ │
│    (C:)       │ │ ● Safe │ Moderate │ Risk                                  │ │
│   12 GB free  │ ├──────────────────────────────────────────────────────────┤ │  Body (Row 2)
│               │ │ [x] Name     Category  Location   Size  Regen  Why  Status│ │
│ ───────────── │ │ [x] User Temp Windows  C:\...\Temp 345MB  Yes   ...  Ready│ │
│ CLEANUP       │ │ [x] npm cache Dev      %APPDATA%.. 1.2GB  Yes   ...  Ready│ │
│  All cats     │ │ [ ] Chrome..  Browsers ...         ...    ...   ...  App running
│  AI / ML      │ │ [ ] Ollama    AI/ML    ...         ...    ...   ...  Ready│ │
│  Dev Tools    │ │                                                          │ │
│  Browsers     │ │                                                          │ │
│  Windows Sys  │ └──────────────────────────────────────────────────────────┘ │
│  Communication│                                                              │
│  Media        │                                                              │
├───────────────┴──────────────────────────────────────────────────────────────┤
│ Selected: 0 B   [Standard user]   Ready        ▓▓▓░░░░░░  View log            │  Status (Row 3)
└──────────────────────────────────────────────────────────────────────────────┘
```

---

## 2. Regions and controls

### 2.1 Menu (Row 0)

| Menu | Item | Handler referenced in XAML |
| --- | --- | --- |
| File | Exit | `Exit_Click` |
| Scan | Rescan All | `Scan_Click` |
| Scan | Cancel Scan | `CancelScan_Click` |
| Clean | Clean Selected | `Clean_Click` |
| Settings | Relaunch as Administrator | `RelaunchAdmin_Click` |
| Settings | Relaunch as Standard User | (disabled placeholder) |
| Help | Check for Updates | CheckUpdates_Click |
| Help | Safety Guide | SafetyGuide_Click |
| Help | About | About_Click |

### 2.2 Toolbar (Row 1)

- Left:
  - `scanBtn` — primary "Scan" (`Click="Scan_Click"`).
  - `cleanBtn` — "Clean Selected" (`Click="Clean_Click"`).
  - `refreshBtn` — "Refresh" (`Click="Scan_Click"`).
- Right:
  - Theme segmented control: `themeLight` (`☀`, `ThemeLight_Click`),
    `themeDark` (`☾`, `ThemeDark_Click`), `themeSystem` (`▣`, `ThemeSystem_Click`).
  - Free-space widget: `SelectedDrive.FreeText` + `ProgressBar` bound to
    `SelectedDrive.UsedPercent`.

### 2.3 Sidebar (Body, left column, fixed 264 px)

- "THIS PC" section: `drivesList` (`ItemsSource=Drives`,
  `SelectedItem=SelectedDrive`). Item template shows `DisplayName` + `DetailText`.
- Divider.
- "CLEANUP CATALOG" section: `categoryList` (`ItemsSource=Categories`,
  `SelectedItem=SelectedCategory`). Includes "All categories" + preferred order
  from `MainViewModel.PreferredCategoryOrder`:
  `AI / ML`, `Dev Tools`, `Browsers`, `Windows System`, `Communication`, `Media`,
  `Other`, then any extras.
- Container style: `NavItem` (rounded hover/selected states).

### 2.4 Summary chips (Body, right top)

Four `Border` chips using style `Chip`:

| Chip | Binding | Dot color |
| --- | --- | --- |
| SAFE | `SafeTotalText` | `SafeColor` |
| MODERATE | `ModerateTotalText` | `ModerateColor` |
| RISK | `RiskTotalText` | `RiskColor` |
| SELECTED | `SelectedTotalText` | `Accent` (chip uses `ChipSelectedBg` / `ChipSelectedBorder`) |

### 2.5 Tabs + DataGrids (Body, right bottom)

`TabControl x:Name="tabs"` with three tabs. Each tab hosts a `DataGrid` using
style `CleanupGrid`:

| Tab | DataGrid name | ItemsSource | Accent dot |
| --- | --- | --- | --- |
| Safe | `safeGrid` | `SafeItems` | `SafeColor` |
| Moderate | `moderateGrid` | `ModerateItems` | `ModerateColor` |
| Risk | `riskGrid` | `RiskItems` | `RiskColor` |

All three grids wire `PreviewMouseLeftButtonDown="CleanupGrid_PreviewMouseLeftButtonDown"`
(used to intercept clicks on `Running` rows).

**Important:** the `DataGrid` elements in XAML intentionally have **no columns**.
WPF does not allow sharing a single `DataGridColumn` instance across multiple
grids, so the columns must be created per-grid in code-behind. See §5.

### 2.6 Status bar (Row 3)

- Left: "Selected:" + SelectedTotalText; elevation badge bound to ElevationText
  (styled with RiskBg/RiskColor); status text bound to StatusText.
- Right: ProgressBar bound to ProgressValue; "Check for updates" link
  (CheckUpdates_Click); version (VersionText); "View log" (ViewLog_Click).

---

## 3. Bindings reference (MainViewModel / ItemViewModel / DriveItem)

`MainWindow.DataContext` must be a `MainViewModel` (set in code-behind).

MainViewModel:

| Property | Type | Used by |
| --- | --- | --- |
| `Drives` | `ObservableCollection<DriveItem>` | sidebar list |
| `SelectedDrive` | `DriveItem?` (TwoWay) | sidebar selection + free-space widget |
| `Categories` | `ObservableCollection<string>` | category list |
| `SelectedCategory` | `string` (TwoWay) | category filter |
| `SafeItems` / `ModerateItems` / `RiskItems` | `ObservableCollection<ItemViewModel>` | grids |
| `SafeTotalText` / `ModerateTotalText` / `RiskTotalText` | `string` | chips |
| `SelectedTotalText` | `string` | chip + status bar |
| IsAdmin | ool | internal |
| ElevationText | string | status badge |
| VersionText | string | status bar / About |
| `StatusText` | `string` | status bar |
| `ProgressValue` | `double` 0..100 | status progress bar |
| `IsScanning` | `bool` (private set) | code-behind busy state |
| `Rules` | `IReadOnlyList<CatalogRule>` | scan engine |

ItemViewModel (row bindings):

| Property | Notes |
| --- | --- |
| `Name`, `Category`, `PathText` | display columns |
| `SizeText` | formatted size (`FormatSize`) |
| `RegeneratesText` | `Yes`/`No` |
| `Why`, `Tooltip`, `Impact` | explanation column + tooltip |
| `Tier`, `TierKey` | tier identity |
| `IsChecked` (TwoWay) | checkbox; raises `SelectionChanged` |
| `IsSelectable` | enables checkbox; true only when `Ready` |
| `Status`, `StatusKey`, `StatusText` | status pill + row triggers |

DriveItem:

| Property | Notes |
| --- | --- |
| `DisplayName`, `DetailText` | sidebar |
| `FreeText` | toolbar free-space widget |
| `FreePercent`, `UsedPercent` | toolbar progress |

---

## 4. Row status semantics

`ItemViewModel.StatusKey` drives styling in `RowStyle` and `StatusTemplate`:

| key | Meaning | Row effect | Pill color |
| --- | --- | --- | --- |
| `ready` | selectable, cleanable | normal | `SafeColor` on `ReadyBg` |
| `running` | a `processesToClose` app is open | opacity 0.55, `Cursor=Hand` | `ModerateColor` on `RunningBg` |
| `admin` | needs elevation, not elevated | opacity 0.6 | neutral |
| `notfound` | path missing | opacity 0.55 | `TextTertiary` |
| `cleaned` | cleaned this session | normal | `SafeColor` on `ReadyBg` |
| `skipped` | skipped/error | normal | neutral |

Safe + Ready rows are auto-checked by `Evaluate`. Non-Ready rows are unchecked
and not selectable.

---

## 5. DataGrid columns to inject (`ConfigureGrid`)

Implement in `MainWindow.xaml.cs`. For each of `safeGrid`, `moderateGrid`,
`riskGrid`, add **new** column instances (do not share instances). Use resources
via `FindResource(...)`. Suggested column set (8 columns):

| # | Header | Kind | Width | Binding / resource |
| --- | --- | --- | --- | --- |
| 1 | (blank) | `DataGridTemplateColumn` | `40` | `CellTemplate = (DataTemplate)FindResource("CheckTemplate")` |
| 2 | Name | `DataGridTextColumn` | `1.3*` | `Binding = new Binding("Name")`, `ElementStyle = (Style)FindResource("CellName")` |
| 3 | Category | `DataGridTemplateColumn` | `118` | `CellTemplate = (DataTemplate)FindResource("CategoryTemplate")` |
| 4 | Location | `DataGridTemplateColumn` | `1.7*` | `CellTemplate = (DataTemplate)FindResource("PathCellTemplate")` |
| 5 | Size | `DataGridTextColumn` | `84` | `Binding = new Binding("SizeText")`, `ElementStyle = CellSize` |
| 6 | Regenerates | `DataGridTextColumn` | `96` | `Binding = new Binding("RegeneratesText")`, `ElementStyle = CellMuted` |
| 7 | Why it's safe | `DataGridTemplateColumn` | `1.3*` | `CellTemplate = (DataTemplate)FindResource("WhyCellTemplate")` |
| 8 | Status | `DataGridTemplateColumn` | `130` | `CellTemplate = (DataTemplate)FindResource("StatusTemplate")` |

Notes:
- Set `IsReadOnly = true` on text columns; the checkbox template handles
  editing of `IsChecked`.
- Column widths use `DataGridLength` (pixel or `new DataGridLength(1.3, DataGridLengthUnitType.Star)`).
- `CleanupGrid` style already sets `AutoGenerateColumns=False`, so only these
  explicit columns appear.

Resource keys available in `MainWindow.xaml`:
`ToolButton`, `PrimaryButton`, `ThemeButton`, `SideHeader`, `NavItem`, `ColHeader`,
`RowStyle`, `CleanupGrid`, `CellText`, `CellName`, `CellSize`, `CellMono`,
`CellMuted`, `CheckTemplate`, `CategoryTemplate`, `StatusTemplate`,
`PathCellTemplate`, `WhyCellTemplate`, `Chip`, `TabHeaderText`.

---

## 6. Theme system

- Modes: `ThemeMode.Light`, `ThemeMode.Dark`, `ThemeMode.System`.
- `ThemeManager.Apply(mode)` replaces
  `Application.Current.Resources.MergedDictionaries[0]` with
  `Themes/<Light|Dark>.xaml`.
- `ThemeManager.Load()` reads the saved mode from
  `%LOCALAPPDATA%\SafeSweep\theme.txt` (defaults to `System`).
- `ThemeManager.Save(mode)` persists the choice (call it from theme click handlers).
- `WatchSystem()` subscribes to `SystemEvents.UserPreferenceChanged` and
  re-applies when the current mode is `System`.
- System dark detection: registry
  `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize\AppsUseLightTheme`
  (`0` = dark).

Theme brush keys (present in both `Light.xaml` and `Dark.xaml`, all
`DynamicResource`):

```
WindowBg, PanelBg, CardBg, TextPrimary, TextSecondary, TextTertiary,
Border1, Border2, HoverBg, SelectedBg, Accent, AccentHover, AccentText,
SafeColor, SafeBg, ModerateColor, ModerateBg, RiskColor, RiskBg,
TrackBg, TableHeaderBg, RowHover, ReadyBg, RunningBg, NeutralBg,
ChipSelectedBg, ChipSelectedBorder, BadgeBg
```

Palette anchors: Safe `#2E7D32`, Moderate `#EF6C00`, Risk `#C62828`.
Do not hardcode colors in new UI; add/use theme keys so both themes work.

---

## 7. Dialogs

### 7.1 `RunningAppDialog`

- Opened when a `Running` row in a grid is clicked (see
  `CleanupGrid_PreviewMouseLeftButtonDown`).
- Ctor: `RunningAppDialog(IReadOnlyList<string> runningProcesses)`.
- Shows app name(s); buttons: `Cancel` (DialogResult=false),
  `I closed it — check again` (`Check_Click` re-verifies),
  `Force close <app>` (`Force_Click` calls `ProcessChecker.ForceClose` then
  verifies). Errors update `errorText` inline.
- Returns `DialogResult = true` only when no target process is running.
- Caller on `true`: `item.MarkClosed(); await vm.RefreshItemAsync(item);`

### 7.2 `CleanConfirmDialog`

- Ctor: `CleanConfirmDialog(IReadOnlyList<ItemViewModel> items)`.
- Highest tier in the selection sets the header/wording:
  - Safe: "These items are safe to delete and will regenerate automatically."
  - Moderate: warns rebuild/re-download may be slow.
  - Risk: shows `typePanel`; confirm disabled until the box equals `CLEAN`.
- Lists each item (name, category, `SizeText`) and total (`totalText`).
- `Confirm_Click` → `DialogResult = true`; `Cancel_Click` → `false`.

---

## 8. Interaction details to implement in code-behind

- **Scan**: `Scan_Click` starts `RunScanAsync`; `CancelScan_Click` cancels the
  active `CancellationTokenSource`.
- **Busy state**: while scanning/cleaning, disable `scanBtn`/`cleanBtn`/`refreshBtn`,
  reflect `IsScanning`/`StatusText`/`ProgressValue`; restore afterwards.
- **Clean**: gather `GetSelected()`; if empty show a message; open
  `CleanConfirmDialog`; on confirm call `CleanAsync`; show a summary (freed bytes,
  cleaned/skipped counts, any errors).
- **Running row click**: resolve `DataGridRow` via `FindAncestor<DataGridRow>`;
  only when `StatusKey == "running"` and left button, open `RunningAppDialog`.
- **Theme clicks**: `ThemeManager.Apply(...)` + `ThemeManager.Save(...)`.
- **Relaunch admin**: `ElevationHelper.RelaunchElevated()` then close the app.
- **Safety Guide / About**: informational `MessageBox`.
- **View log**: ensure the log exists; Process.Start(new ProcessStartInfo(path){ UseShellExecute = true }). MainViewModel.LogPath is exposed for this.
- **Check for updates**: UpdateService.CheckForUpdateAsync(); on confirm download asset and apply (installer exe launched; portable exe replaced via temp script then relaunched).
- **Last scan**: MainViewModel loads cached scan on startup and saves after each successful scan (%LOCALAPPDATA%\SafeSweep\last-scan.json); Scan/Refresh reruns a real scan.

See `docs/task.md` for the exact pending checklist and known build errors.

---

## 9. v0.2.0 Approved UI Spec (Reference: `SafeSweep-UI-Mockup-v2.html`)

Approved redesign targets for the next WPF UI pass (Task 2):

- **Hide empty (`0 B`) and `Not found` items by default**; sort largest-first by default; provide a quiet `"Show empty / not found (N)"` toggle and friendly empty states.
- **Hide empty categories** dynamically; show category size badges in the sidebar.
- **Read-only storage card** in sidebar (replacing fake drive-selection filtering until multi-drive filtering is implemented in v0.3.0).
- **Merge summary chips and tabs** into one clickable row of 3 tier cards (`Safe`, `Moderate`, `Risk`) that reflect the active category filter, plus Moderate/Risk guidance banners.
- **5-column table** with Select-All header checkbox, 2-line Item cell (name + tag + reason/short path), Category pill, right-aligned Size (sorted numerically by `SizeBytes`), and clickable `Close <App>…` / `Run as Admin` pills.
- **Simplified toolbar & status bar:** single `Scan`/`Rescan` button (becomes `Cancel` while running), `Clean Selected (size)` primary button disabled when 0 items checked, active highlight on theme switcher (`Light` / `Dark` / `Auto`), clean `v0.2.0` version text without commit hash, progress bar shown only when active, and neutral `Standard user` pill.
- **True Dark Mode & inline banners:** dark Windows title bar (`DwmSetWindowAttribute`), themed menus/tabs/dialogs/inputs, and dismissible inline feedback banners replacing routine `MessageBox` popups.



