using Wakeful.Scheduling;

namespace Wakeful.Tray;

/// <summary>The icon in the notification area: picture, tooltip, clicks and notifications.</summary>
internal sealed class TrayIcon : IDisposable
{
    private const int NotificationMilliseconds = 5000; // Windows may use its own duration instead.

    private readonly Icon _activeIcon = LoadIcon("active.ico");
    private readonly Icon _waitingIcon = LoadIcon("waiting.ico");
    private readonly Icon _idleIcon = LoadIcon("idle.ico");
    private readonly NotifyIcon _notifyIcon;

    // Windows reports a double-click as a single click first. Waiting for the system's
    // double-click time lets us cancel the toggle if a second click follows.
    private readonly System.Windows.Forms.Timer _singleClickTimer =
        new() { Interval = SystemInformation.DoubleClickTime };

    public TrayIcon(ContextMenuStrip menu)
    {
        _notifyIcon = new NotifyIcon { Icon = _idleIcon, ContextMenuStrip = menu, Visible = true };
        _notifyIcon.MouseClick += OnMouseClick;
        _notifyIcon.MouseDoubleClick += OnMouseDoubleClick;
        _singleClickTimer.Tick += OnSingleClickConfirmed;
    }

    /// <summary>A left click that turned out not to be a double-click.</summary>
    public event Action? Clicked;

    public void Update(WakefulState state, string tooltip)
    {
        // Called every second, so only touch what has changed.
        var icon = IconFor(state);
        if (_notifyIcon.Icon != icon)
        {
            _notifyIcon.Icon = icon;
        }

        if (_notifyIcon.Text != tooltip)
        {
            _notifyIcon.Text = tooltip;
        }
    }

    public void ShowNotification(string title, string text) =>
        _notifyIcon.ShowBalloonTip(NotificationMilliseconds, title, text, ToolTipIcon.Info);

    public void Dispose()
    {
        _singleClickTimer.Dispose();
        _notifyIcon.Visible = false; // Otherwise a dead icon lingers until the mouse passes over it.
        _notifyIcon.Dispose();
        _activeIcon.Dispose();
        _waitingIcon.Dispose();
        _idleIcon.Dispose();
    }

    private Icon IconFor(WakefulState state) => state switch
    {
        WakefulState.Active => _activeIcon,
        WakefulState.WaitingForSchedule => _waitingIcon,
        _ => _idleIcon,
    };

    private void OnMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _singleClickTimer.Start();
        }
    }

    private void OnMouseDoubleClick(object? sender, MouseEventArgs e)
    {
        // Cancels the pending toggle. Milestone 4 also opens the settings window here.
        _singleClickTimer.Stop();
    }

    private void OnSingleClickConfirmed(object? sender, EventArgs e)
    {
        _singleClickTimer.Stop();
        Clicked?.Invoke();
    }

    private static Icon LoadIcon(string name)
    {
        using var stream = typeof(TrayIcon).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Icon {name} is missing from the exe.");
        return new Icon(stream, SystemInformation.SmallIconSize);
    }
}
