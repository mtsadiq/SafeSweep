# SafeSweep

SafeSweep is a Windows desktop disk-cleanup tool (WPF, .NET 6) with a catalog-driven, safety-first UX. It scans a curated catalog of known cleanable locations, shows sizes grouped by risk tier, and only deletes items you explicitly select and confirm.

## What it does

- Catalog-driven rules (`id`, `tier`, `paths`, `action`, `why`, etc.) define what can be cleaned.
- Three risk tiers: **Safe** (auto-selected, one confirmation), **Moderate** (confirmation), **Risk** (type `CLEAN` to confirm).
- Safety gates: allow-list roots from the catalog, protected-path blocking, running-process checks, admin gating, and an activity log.
- Light/Dark/System theme, drive free-space display, per-category filtering.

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
- `src/SafeSweep.App/` - WPF app (MVVM-lite): MainWindow, view models, themes, dialogs.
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
- Windows only (WPF/Win32). No macOS build. Run as Administrator for rules marked 
eedsAdmin.
- Releases are built by GitHub Actions on version tags (*) and publish a portable zip and a Windows Setup .exe installer. The app shows its version and has a Help > Check for Updates action.
