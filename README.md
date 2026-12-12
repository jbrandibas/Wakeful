# Wakeful

A small Windows tray app that keeps your PC awake. It's a software replacement for a USB mouse
jiggler, so there's nothing to plug in and nothing to wiggle your mouse while you're using it.

It never needs admin rights, never connects to the network, and collects nothing.

<!-- Screenshot: save one of the settings window as docs/screenshot.png, then replace the line below with:
![The Wakeful settings window](docs/screenshot.png) -->
*Screenshot coming soon.*

## Download

Get the latest version from the [Releases page](../../releases/latest). Not sure which one you
need? Take the installer.

| File | Pick this if | Needs .NET? |
|---|---|---|
| `Wakeful-Setup-x.y.z.exe` | You want the usual install, with a Start menu shortcut and an uninstaller. | No |
| `Wakeful-x.y.z-standalone.zip` | You want one exe you can run from any folder. | No |
| `Wakeful-x.y.z-needs-dotnet10.zip` | You want the smallest download and already have the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). | Yes |
| `SHA256SUMS.txt` | You want to [check your download](#why-does-my-antivirus-flag-it). | |

Wakeful is for 64-bit (x64) Windows. It's built and tested on Windows 11.

## Using it

Wakeful lives in the notification area, next to the clock. If you don't see it, click the **^** arrow.

- **Left-click** turns it on or off.
- **Double-click** opens Settings.
- **Right-click** opens the menu, with the quick timers and modes.

| Icon | Meaning |
|---|---|
| Open cyan eye | Active. Your PC is being kept awake. |
| Half-closed cyan eye | On, but waiting for your schedule. |
| Closed gray eye | Off, or paused because the battery is low. |

Saving your settings doesn't turn Wakeful on. Click the icon, or tick **Activate automatically on
launch**.

### The three modes

| Mode | PC stays awake | Screen stays on | Chat apps see activity |
|---|---|---|---|
| **System only** | Yes | No | No |
| **System + display** | Yes | Yes | No |
| **Simulate activity** | Yes | Yes | Yes |

**Simulate activity** presses the F15 key, which almost no program reacts to, or moves the mouse
1 pixel and back. It only does that once you've been idle for the whole interval (4 minutes unless
you change it), so it never interferes while you're working.

### Timers, schedule and battery

- A **timer** you start by hand runs even outside your schedule. When it ends, the schedule takes
  over again.
- The **schedule** limits when Wakeful is active. It doesn't turn Wakeful on by itself. For fully
  automatic use, tick both **Start with Windows** and **Activate automatically on launch**.
- An end time before the start time runs overnight. Friday 22:00 to 06:00 ends on Saturday morning.
- The **battery** rule pauses Wakeful below the charge you set, even during a timer.

## Known limits

- **Sleep you trigger yourself still works.** Wakeful doesn't block the power button, closing the
  lid, or Sleep in the Start menu.
- **Some newer laptops stop listening on battery.** On PCs that use Modern Standby, Windows drops
  keep-awake requests while on battery, 5 minutes after the PC would normally have gone to sleep.
  Plugging in avoids this. To see if yours is one, run `powercfg /a` and look for "S0 Low Power Idle".
- **System only and System + display don't stop a screen saver.** Turn the screen saver off if it
  gets in your way.
- **Simulated input doesn't work while the PC is locked.**
- **Simulated input can be blocked by admin windows.** If the window in front runs as administrator,
  Windows ignores Wakeful's input and doesn't report it.
- **Some terminal programs react to F15.** Use the mouse nudge instead if yours does.

## FAQ

### Why does Windows say it protected my PC?

That's SmartScreen. It warns about apps that aren't signed with a paid certificate and that few
people have downloaded yet, which describes Wakeful. To run it, click **More info**, then
**Run anyway**.

### Why does my antivirus flag it?

Two reasons, and both are by design. Wakeful can send simulated input, which some malware also does,
and the standalone exe is compressed, so scanners can't see inside it as easily.

You can check that your download is exactly what was published. Open PowerShell in your download
folder and run this with your file's name:

```powershell
Get-FileHash .\Wakeful-Setup-0.1.0.exe -Algorithm SHA256
```

Compare the result with the line for that file in `SHA256SUMS.txt`. Upper or lower case doesn't
matter. If it doesn't match, delete the file. You can also read the code and build it yourself.

### Is keeping my PC awake the same as keeping my chat status green?

No. Windows going to sleep and a chat app marking you Away are separate things. **System only** and
**System + display** stop your PC from sleeping, but an app like Teams or Slack can still mark you
Away, since it looks at keyboard and mouse activity.

**Simulate activity** is the mode for that. It can't be guaranteed, because each app makes its own
rules and can change them. If your status still goes Away, try a shorter interval.

### Can I use this on a work computer?

Check your organization's IT policy first. Some workplaces restrict tools like this.

### How is this different from PowerToys Awake?

[Microsoft PowerToys](https://learn.microsoft.com/windows/powertoys/awake) includes a tool called
Awake that keeps your PC awake, with timers and an option to keep the screen on. If that's all you
need, it's a good choice. Wakeful adds activity simulation, a weekly schedule, and battery rules.

### Where are my settings and logs?

- Settings: `%APPDATA%\Wakeful\settings.json`
- Logs: `%LOCALAPPDATA%\Wakeful\logs`

Uninstalling leaves both, so a reinstall picks up where you left off. Delete the two `Wakeful`
folders if you want them gone.

### How do I check that it's working?

Turn Wakeful on, then run `powercfg /requests` in PowerShell as administrator. `Wakeful.exe` should
be listed under SYSTEM, and under DISPLAY too unless you're using System only.

## Build it yourself

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). From the
repo folder:

```powershell
dotnet build
dotnet test
dotnet run --project src/Wakeful
```

To build the downloads:

```powershell
# Small exe that needs the .NET 10 Desktop Runtime
dotnet publish src/Wakeful -p:PublishProfile=framework-dependent

# Standalone exe
dotnet publish src/Wakeful -p:PublishProfile=self-contained
```

Both go into the `artifacts` folder. To build the installer, zips and checksums as well, install
[Inno Setup 6](https://jrsoftware.org/isinfo.php) and run this in PowerShell 7, with the version in
`Directory.Build.props`:

```powershell
pwsh tools/build-release.ps1 -Tag v0.1.0
```

## License

[MIT](LICENSE). Copyright (c) 2026 Joe Brandibas.
