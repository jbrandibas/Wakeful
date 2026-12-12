# Wakeful

Windows tray utility that keeps the PC awake. Full design: docs/PLAN.md.

## Stack

C#, .NET 10 LTS (`net10.0-windows`), WinForms, System.Text.Json, xUnit.

## Commands

- Build: `dotnet build`
- Test: `dotnet test`
- Run: `dotnet run --project src/Wakeful`
- Prove it on a real PC: `dotnet run --project tools/Wakeful.Harness -- --mode system`

## Folder layout

- `src/Wakeful/` the app. `Settings/`, `Power/`, `Scheduling/` and `Platform/` exist now;
  `Input/`, `Tray/` and `UI/` arrive with their milestones.
- `tests/Wakeful.Tests/` unit tests
- `tools/Wakeful.Harness/` console proof tool, never shipped
- `assets/` icon sources and generator script (milestone 3)
- `installer/` Inno Setup script (milestone 6)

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
