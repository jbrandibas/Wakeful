using Microsoft.Win32;
using Wakeful.Platform;
using Wakeful.Scheduling;
using Wakeful.Settings;
using Wakeful.UI;

namespace Wakeful.Tray;

/// <summary>Keeps the app running without a main window, and connects the tray to the controller.</summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly AppController _controller;
    private readonly StartupRegistry _startup;
    private readonly TrayMenu _menu = new();
    private readonly TrayIcon _icon;
    private readonly System.Windows.Forms.Timer _tickTimer = new() { Interval = 1000 };
    private readonly SynchronizationContext _uiThread;
    private UntilTimeDialog? _untilTimeDialog;
    private SettingsForm? _settingsForm;
    private bool _aboutIsOpen;

    public TrayApplicationContext(AppController controller, StartupRegistry startup)
    {
        _controller = controller;
        _startup = startup;
        _icon = new TrayIcon(_menu.Strip);

        // Creating the menu above made WinForms set this up for the UI thread.
        _uiThread = SynchronizationContext.Current
            ?? throw new InvalidOperationException("Must be created on the UI thread.");

        _icon.Clicked += controller.Toggle;
        _icon.DoubleClicked += ShowSettings;
        _menu.ToggleClicked += controller.Toggle;
        _menu.DurationClicked += controller.KeepAwakeFor;
        _menu.ModeClicked += OnModeClicked;
        _menu.UntilTimeClicked += AskForEndTime;
        _menu.SettingsClicked += ShowSettings;
        _menu.AboutClicked += ShowAbout;
        _menu.ExitClicked += ExitThread;

        controller.Updated += Refresh;
        controller.TimerExpired += NotifyTimerExpired;

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        _tickTimer.Tick += OnTick;

        controller.Start();
        _tickTimer.Start();

        if (!controller.Settings.StartMinimized)
        {
            ShowSettings();
        }
    }

    /// <summary>Safe to call from any thread. Used when Wakeful is launched a second time.</summary>
    public void RequestShowSettings() => _uiThread.Post(_ => ShowSettings(), null);

    /// <summary>Safe to call from any thread. Used when the installer needs Wakeful closed.</summary>
    public void RequestExit() => _uiThread.Post(_ => ExitThread(), null);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // SystemEvents is static, so it would keep this object alive if still subscribed.
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            _controller.Updated -= Refresh;
            _controller.TimerExpired -= NotifyTimerExpired;
            _tickTimer.Dispose();
            _untilTimeDialog?.Dispose();
            _settingsForm?.Dispose();
            _icon.Dispose();
            _menu.Dispose();
        }

        base.Dispose(disposing);
    }

    private void OnTick(object? sender, EventArgs e) => _controller.Tick();

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            // This event can arrive on another thread, but the power request belongs to the UI thread.
            _uiThread.Post(_ => _controller.OnResume(), null);
        }
    }

    private void Refresh()
    {
        var decision = _controller.Current;
        _icon.Update(decision.State, DisplayText.Tooltip(decision, _controller.Settings, _controller.Now));
        _menu.Update(decision, _controller.Settings.Mode, _controller.TimerLength, _controller.Now);
        _settingsForm?.ShowStatus(
            decision.ShouldBeActive,
            decision.State != WakefulState.Off,
            DisplayText.StatusDetail(decision, _controller.Settings, _controller.Now));
    }

    private void NotifyTimerExpired(Decision next)
    {
        if (!_controller.Settings.ShowNotifications)
        {
            return;
        }

        var text = next.State == WakefulState.Off
            ? "Wakeful is now idle, so your PC can sleep normally."
            : "Wakeful is following your schedule again.";
        _icon.ShowNotification("Keep-awake timer finished", text);
    }

    private void OnModeClicked(KeepAwakeMode mode)
    {
        _controller.SetMode(mode);

        // Otherwise an open settings window would still show the old mode, and saving it
        // would quietly undo the change made here.
        _settingsForm?.ShowMode(mode);
    }

    private void ShowSettings()
    {
        if (_settingsForm is null)
        {
            _settingsForm = new SettingsForm(_controller.Settings, _startup.IsEnabled, SaveSettings);
            _settingsForm.ToggleClicked += _controller.Toggle;
            _settingsForm.FormClosed += (_, _) => _settingsForm = null;
            Refresh(); // Fills in the status line before the window appears.
            _settingsForm.Show();
        }

        _settingsForm.Activate(); // Brings it to the front.
    }

    private void SaveSettings(AppSettings settings, bool startWithWindows)
    {
        // Only touch the registry on a real change, so saving something else never removes
        // an entry that belongs to a copy of Wakeful in another folder.
        if (startWithWindows != _startup.IsEnabled)
        {
            _startup.SetEnabled(startWithWindows);
        }

        _controller.ApplySettings(settings);
    }

    private void ShowAbout()
    {
        if (_aboutIsOpen)
        {
            return;
        }

        _aboutIsOpen = true;
        AboutDialog.Show();
        _aboutIsOpen = false;
    }

    private void AskForEndTime()
    {
        if (_untilTimeDialog is not null)
        {
            _untilTimeDialog.Activate(); // Already open, so bring it forward.
            return;
        }

        using (_untilTimeDialog = new UntilTimeDialog(_controller.Now.DateTime.AddHours(1)))
        {
            if (_untilTimeDialog.ShowDialog() == DialogResult.OK)
            {
                _controller.KeepAwakeUntil(_untilTimeDialog.SelectedTime);
            }
        }

        _untilTimeDialog = null;
    }
}
