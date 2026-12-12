# Wakeful

Windows tray utility that keeps the PC awake. Full design: docs/PLAN.md.

## Stack

C#, .NET 10 LTS (`net10.0-windows`), WinForms, System.Text.Json, xUnit.

## Commands

- Build: `dotnet build`
- Test: `dotnet test`
- Run: `dotnet run --project src/Wakeful`
- Prove it on a real PC: `dotnet run --project tools/Wakeful.Harness -- --mode system`
- Small exe (needs .NET 10): `dotnet publish src/Wakeful -p:PublishProfile=framework-dependent`
- Standalone exe: `dotnet publish src/Wakeful -p:PublishProfile=self-contained`
- Installer, after the standalone exe: `ISCC.exe installer/wakeful.iss` (Inno Setup 6)
- Everything for a release, with checksums: `pwsh tools/build-release.ps1 -Tag v0.1.0`
- All of these go to `artifacts/`. The version is set once, in `Directory.Build.props`.

## Folder layout

- `src/Wakeful/` the app. `AppController.cs` connects the modules.
- `tests/Wakeful.Tests/` unit tests
- `tools/build-release.ps1` builds the downloads; `release.yml` runs it on version tags
- `tools/Wakeful.Harness/` console proof tool, never shipped
- `assets/` tray icons and `generate-icons.ps1`, the script that draws them
- `installer/` Inno Setup script

## Conventions

- Nullable is on and warnings are errors.
- Short functions. Write for someone returning to programming.
- All P/Invoke uses `[LibraryImport]` and lives in `Platform/NativeMethods.cs`.
  Comment every Win32 call and flag.
- Windows calls sit behind small interfaces. `Scheduling/` is pure logic: pass in the
  time and battery state, never read them there.
- `Tray/` and `UI/` are presentation only.

## Rules

- Update docs/PLAN.md checkboxes as milestones finish.
- After each milestone: run the tests, give hand-check steps, commit, then stop and wait.
- Conventional commits (`feat:`, `fix:`, `docs:`, `ci:`).
- Don't push or create a remote repo until asked.
- Ask before adding a dependency or a feature that isn't in the plan.
- No network access, no telemetry, never require admin.
