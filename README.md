# SafeSweep

SafeSweep is a Windows desktop disk-cleanup tool (WPF, .NET 6) with a catalog-driven, safety-first UX. It scans a curated catalog of known cleanable locations, shows sizes grouped by risk tier, and only deletes items you explicitly select and confirm.

## What it does

- Catalog-driven rules (`id`, `tier`, `paths`, `action`, `why`, etc.) define what can be cleaned (38 curated rules covering Windows system caches, browsers, dev tools, and AI/ML models).
- Unified risk-tier cards: **Safe** (auto-selected, one confirmation), **Moderate** (confirmation), **Risk** (type `CLEAN` to confirm).
- Clean, clutter-free UI: hides empty (`0 B`) and missing items by default (with an optional toggle), sorts largest-first, and refreshes drive free space after cleaning.
- Safety gates: allow-list roots from the catalog, protected-path blocking, running-process checks, admin gating, and an activity log.
- Light/Dark/System theme with native dark title bar and dialogs, drive free-space meter, and per-category filtering.
- Persists the last scan result locally so reopening the app shows previous results until you press Scan/Refresh.
- Shows app version and supports **Help > Check for Updates** (downloads the latest GitHub release asset; portable build self-replaces/restarts, installer build launches Setup).

## Download

Windows only (WPF/Win32). Get the latest from [Releases](https://github.com/mtsadiq/SafeSweep/releases/latest):
- `SafeSweep-Setup-win-x64.exe` - installer
- `SafeSweep-win-x64-portable.zip` - portable (extract and run `SafeSweep.App.exe`)

No macOS build.

> **Windows SmartScreen note:** Because SafeSweep is currently distributed as an unsigned open-source build, Windows Defender SmartScreen may display *"Windows protected your PC"* on first launch. Click **More info → Run anyway**, or build directly from source using the commands below.

## Build / Run / Test

Requires Windows and the .NET 6 SDK (project targets `net6.0` / `net6.0-windows`).

```powershell
# from repo root
dotnet build SafeSweep.sln -c Debug

# run the app
dotnet run --project src/SafeSweep.App/SafeSweep.App.csproj

# run tests (dependency-free console runner)
dotnet run --project tests/SafeSweep.Tests/SafeSweep.Tests.csproj
```

## Project layout

- `src/SafeSweep.Core/` - UI-free logic: catalog models, path guard/expander, scanner, cleaner, process checks, logging.
- `src/SafeSweep.App/` - WPF app (MVVM-lite): MainWindow, view models, themes, dialogs, update service.
- `tests/SafeSweep.Tests/` - small console test runner (no external test framework/NuGet).
- `docs/` - `blueprint.md` (architecture/safety), `layout.md` (UI spec), `task.md` (status board).

## Safety model (summary)

- Only catalog-resolved paths are considered; every delete target passes `PathGuard.Validate` against the rule's allowed roots.
- Protected locations (drive roots, user profile root, Windows/Program Files/System32/ProgramData, Common Documents) are never deletable.
- Reparse points/junctions are skipped; locked files are skipped and recorded.
- Items with running owner processes are blocked until closed/force-closed; admin-required items need elevation.
- Cleaning writes an audit log to `%LOCALAPPDATA%\SafeSweep\logs\activity.log`.

## Adding a catalog rule

Edit `src/SafeSweep.Core/Catalog/safe-sweep.catalog.json` and rebuild (the catalog is embedded). A rule looks like:

```json
{
  "id": "safe.example",
  "name": "Example cache",
  "category": "Dev Tools",
  "tier": "safe",
  "paths": ["%LOCALAPPDATA%\\Example\\Cache"],
  "action": "deleteContents",
  "processesToClose": ["example"],
  "needsAdmin": false,
  "regenerates": true,
  "impact": "Rebuilt on next run.",
  "why": "Disposable cache."
}
```

Actions: `deleteContents`, `deleteFiles`, `deleteDir`, `command`, `recycleBin`, `dismCleanup`, `powercfg`. When unsure, pick a higher-risk tier and set clear `why`/`impact`.

## Notes

- Drives are currently informational (free-space widget); the scan evaluates the full catalog.
- Run as Administrator for rules marked `needsAdmin`.
- Releases are built by GitHub Actions on version tags (`v*`) and publish a Setup `.exe` installer and a portable zip.
- Last scan cache: `%LOCALAPPDATA%\SafeSweep\last-scan.json`. Theme/logs also live under `%LOCALAPPDATA%\SafeSweep\`.
