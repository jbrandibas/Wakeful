# Wakeful: implementation plan

## Context

Wakeful is a Windows tray utility that keeps the PC awake, replacing a USB mouse jiggler. The goal is a complete, public-ready GitHub repo, built in 7 milestones. Each one ends with tests, manual check steps, a commit, and a stop for Joe's go-ahead.

## Decisions already made by Joe

| Topic | Decision |
|---|---|
| Framework | **.NET 10 LTS** (`net10.0-windows`), replacing .NET 8, whose support ended 2026-11-10. Every ".NET 8" in the prompt becomes ".NET 10", including the README and runtime links. |
| Settings window | Native Windows look: standard controls, system font. `design.md` applies only to the icon accent color (cyan `#27D3E0`). |
| Settings status line | Added on request: a bold green ACTIVE or red INACTIVE, with the reason or time left. |
| Settings on/off button | Added on request after 0.1.0: Turn on / Turn off beside the status, same as clicking the tray icon, no Save needed. |
| Installer | Added on request: offers to close a running copy, and keeps the Start with Windows choice across upgrades and reinstalls. |
| Timer vs schedule | A hand-picked timer runs even outside the schedule window, then the schedule takes over again. |

## Tools needed

- .NET 10 SDK (pinned by `global.json`)
- Inno Setup 6, only to build the installer (milestone 6)

## File layout

```
Wakeful.sln  global.json  Directory.Build.props   (nullable, warnings as errors, version)
CLAUDE.md  README.md  LICENSE  CHANGELOG.md  .gitignore
docs/PLAN.md
assets/            generate-icons.ps1 (the artwork source), generated .ico files
src/Wakeful/
  Program.cs       startup, single instance, crash and exit hooks
  AppController.cs owns on/off state and timer; connects all modules
  Power/           IPowerService, PowerService, battery reading
  Input/           IInputService, InputService (idle time, F15, mouse nudge), ActivitySimulator
  Scheduling/      Scheduler (pure), Decision, BatteryStatus
  Settings/        AppSettings, SettingsStore
  Platform/        NativeMethods (all P/Invoke), StartupRegistry, SingleInstance, FileLog
  Tray/            TrayApplicationContext, TrayIcon, TrayMenu, DisplayText
  UI/              SettingsForm, UntilTimeDialog, AboutDialog, AppIcons
  Properties/PublishProfiles/   framework-dependent.pubxml, self-contained.pubxml
tests/Wakeful.Tests/
tools/Wakeful.Harness/   console proof tool, never shipped
tools/build-release.ps1  builds all downloads, used by release.yml
installer/wakeful.iss
.github/workflows/ci.yml, release.yml    .github/ISSUE_TEMPLATE/
```

## Architecture

`AppController` runs on the UI thread with a 1-second timer. Each tick it reads the clock and battery, asks the scheduler for a decision, and acts only when the answer changes. The same thread re-asserts the execution state every 60 seconds, because Windows tracks that state per thread.

**Scheduler rules, in priority order:**
1. Switched off: idle.
2. On battery and below the threshold (if enabled): paused. This beats everything, including a timer. An unknown battery level never pauses.
3. Timer running: active, even outside the schedule.
4. Timer expired: notify once. With no schedule, switch off. With a schedule, hand back to rule 5.
5. Schedule enabled: active only inside the window. "Indefinitely" therefore means "follow the schedule".
6. Otherwise: active.

**Tray states (three icons):**

| State | Icon | Tooltip example |
|---|---|---|
| Active | Open eye, bright cyan | `Wakeful: Active (System + display), 42 min left` |
| Waiting for schedule (on, outside the window) | Half-closed eye, cyan outline | `Wakeful: Waiting for schedule, next active Mon 08:00` |
| Idle (off) | Closed eye, gray | `Wakeful: Idle` |

A battery pause uses the gray icon with its own tooltip text. The "next active" time comes from a pure, unit-tested function in the scheduler module (overnight windows, weekday gaps, no weekdays selected).

**Resume from sleep:** handle `SystemEvents.PowerModeChanged` (built into .NET on Windows, no new dependency).
- On resume, move to the UI thread, evaluate immediately, and re-assert the execution state if still active.
- A timer that ended while asleep expires once on wake, with exactly one notification. Timers store an end time, not a countdown, and expiry clears it, so the resume event and the 1-second tick can't both announce it.
- Unsubscribe on exit, because `SystemEvents` is static and would otherwise hold a reference.
- Unit tests cover expiry after a long clock jump and only one expiry being reported.

**Behaviors worth knowing:**
- The schedule does not switch Wakeful on by itself. It must be toggled on, or set to activate on launch. README: auto-starting on a schedule = Start with Windows + Activate on launch.
- If a timer expires *inside* the schedule window, Wakeful stays active, because the schedule has taken over.
- Activate on launch uses the default duration, unless a schedule is enabled. Then it follows the schedule.
- Overnight windows belong to the day they start: Friday 22:00 to 06:00 covers Saturday morning. Equal start and end means 24 hours from the start time.
- "Until a specific time" rolls to tomorrow if that time has already passed.
- Default mode is System + display.

**Implementation points:**
- **Click handling:** Windows sends a single click before a double click. The toggle waits for the system double-click time (about half a second) so opening settings doesn't also toggle.
- **Simulated input:** sent only when idle time reaches the interval. Our own input resets Windows' idle clock, which naturally spaces it out.
- **Release of state:** on off, pause, exit, unhandled exception and process exit. If the process is killed outright, Windows drops the request itself.
- **Start with Windows:** the registry value is the only source of truth and is not copied into JSON, so the installer and the app can't disagree.
- **Single instance:** named Mutex plus EventWaitHandle. The second launch signals "show settings" and exits.
- **Settings:** missing or corrupt file gives defaults plus a log warning; unknown keys ignored; out-of-range numbers clamped. Saves go to a temp file, then replace the original.
- **`AllowUnsafeBlocks`** must be on, because `[LibraryImport]` generates unsafe code. We write none ourselves.

**Dependencies:** none in the app. Tests need `xunit`, `xunit.runner.visualstudio` and `Microsoft.NET.Test.Sdk`, the standard set for running xUnit. Workflows use only `actions/checkout`, `actions/setup-dotnet` and the built-in `gh` CLI.

## Milestones

- [x] **1. Scaffold and settings.** Install SDK, `git init`, solution, `docs/PLAN.md` (this plan), `CLAUDE.md` (under 60 lines), LICENSE, `.gitignore`, settings module with tests, `ci.yml`.
- [x] **2. Power and scheduler.** P/Invoke layer, power service, pure scheduler with tests, console harness with a `--fake-battery` option.
- [x] **3. Tray.** Three state icons and their script, resume-from-sleep handling, menu, toggle, quick timers, "until" dialog, countdown tooltip, notifications, log file, release of state on every exit path.
- [x] **4. Settings window.** All controls, Save/Cancel applied live, start with Windows, single instance, About.
- [x] **5. Simulate activity.** F15 and mouse nudge with idle detection; battery rule and schedule wired into the running app.
- [x] **6. Packaging.** Two publish profiles, per-user Inno Setup script, exe icon, version info.
- [x] **7. Release.** `release.yml` (builds, zips, SHA-256 checksums, notes from CHANGELOG), README with FAQ, CHANGELOG, issue templates, local `v0.1.0` tag. No push.

Controls for features that arrive in milestone 5 are saved in milestone 4 but have no effect until then.

## Verification

Every milestone: `dotnet build` with zero warnings, `dotnet test` passing, then exact click-by-click steps for Joe.

| Milestone | Hand check |
|---|---|
| 1 | Build and tests pass. CI itself can't be confirmed until the repo is pushed. |
| 2 | Run the harness. Admin `powercfg /requests` lists it under SYSTEM (and DISPLAY in that mode), then nothing after it stops. |
| 3 | Same check through the tray app: toggle, timer expiry, Exit, and ending it from Task Manager. Start a 15 min timer, sleep the PC past its end, wake it: one notification, idle state. Repeat with time remaining: still active and listed in `powercfg /requests`. |
| 4 | Change settings, save, restart, confirm they persist. Corrupt `settings.json` and confirm it still starts. Launch twice and confirm one instance. Check the Run value appears and disappears. |
| 5 | Leave the PC untouched past the Teams/Slack away threshold and confirm status stays Available. Confirm no input is sent while typing. Set a schedule that excludes the current time: waiting icon and correct "next active" tooltip. |
| 6 | Run each output; install and uninstall without an admin prompt; check icon and version in Explorer. |
| 7 | Review README and the tag. The release workflow gets its first real run when Joe approves a push. |

## Known limits to document in the README

- Wakeful can't block sleep you trigger yourself (Start menu, power button, lid close).
- Simulated input doesn't work while the PC is locked, so chat status may still go Away.
- Windows (UIPI) blocks simulated input while an elevated (admin) window has focus. `SendInput` doesn't report this as the cause, so it may silently do nothing.
- Some terminal programs can react to F15. The mouse nudge is the alternative.
- On Modern Standby laptops, Windows drops the request on battery 5 minutes after the sleep timeout.
- Keeping the display on doesn't stop a screen saver.
- Teams and Slack control their own away rules, so green status can't be guaranteed.
