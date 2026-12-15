using Wakeful.Input;
using Wakeful.Power;
using Wakeful.Scheduling;
using Wakeful.Settings;

namespace Wakeful;

/// <summary>
/// Holds the current on/off state and carries out the scheduler's decisions. It knows nothing
/// about the tray or windows. Use it from one thread only, because Windows tracks the
/// keep-awake request per thread.
/// </summary>
public sealed class AppController
{
    private static readonly TimeSpan ReassertInterval = TimeSpan.FromSeconds(60);

    private readonly IPowerService _power;
    private readonly ActivitySimulator _simulator;
    private readonly SettingsStore _store;
    private readonly TimeProvider _time;
    private readonly Action<string> _log;

    private Session _session = Session.Off;
    private PowerRequest _appliedRequest = PowerRequest.None;
    private DateTimeOffset _lastApplied;

    /// <param name="time">The clock. Tests pass a fake one they can move.</param>
    public AppController(
        IPowerService power, IInputService input, SettingsStore store, TimeProvider time, Action<string> log)
    {
        _simulator = new ActivitySimulator(input, log);
        _power = power;
        _store = store;
        _time = time;
        _log = log;
        Settings = store.Load();
    }

    private enum PowerRequest
    {
        None,
        System,
        SystemAndDisplay,
    }

    /// <summary>Raised after every evaluation, so the tray can refresh its countdown.</summary>
    public event Action? Updated;

    /// <summary>Raised once when a timer runs out, with the state that follows it.</summary>
    public event Action<Decision>? TimerExpired;

    public AppSettings Settings { get; private set; }

    public Decision Current { get; private set; } = new(WakefulState.Off, Session.Off);

    public DateTimeOffset Now => _time.GetLocalNow();

    /// <summary>
    /// The "Keep awake for" length that started the current timer, or null if it was
    /// "Until a specific time". Only meaningful while a timer is running.
    /// </summary>
    public KeepAwakeDuration? TimerLength { get; private set; }

    /// <summary>Call once at startup.</summary>
    public void Start()
    {
        if (Settings.ActivateOnLaunch)
        {
            // A timer would override the schedule, so follow the schedule when there is one.
            var duration = Settings.Schedule.Enabled
                ? KeepAwakeDuration.Indefinitely
                : Settings.DefaultDuration;
            _session = CreateSession(duration);
        }

        Evaluate();
    }

    /// <summary>Switches off if on, or on for the default duration if off.</summary>
    public void Toggle()
    {
        _session = _session.IsOn ? Session.Off : CreateSession(Settings.DefaultDuration);
        Evaluate();
    }

    public void KeepAwakeFor(KeepAwakeDuration duration)
    {
        _session = CreateSession(duration);
        Evaluate();
    }

    /// <summary>Stays on until the next time the clock shows this time, today or tomorrow.</summary>
    public void KeepAwakeUntil(TimeOnly endTime)
    {
        var now = Now;
        var end = now.Date + endTime.ToTimeSpan();
        if (end <= now.DateTime)
        {
            end = end.AddDays(1);
        }

        // Look up the offset for that moment, in case the clocks change before then.
        TimerLength = null;
        _session = new Session(IsOn: true, new DateTimeOffset(end, _time.LocalTimeZone.GetUtcOffset(end)));
        Evaluate();
    }

    /// <summary>Saves new settings and applies them now. Throws if the file can't be written.</summary>
    public void ApplySettings(AppSettings settings)
    {
        _store.Save(settings);
        Settings = settings.Normalize();
        Evaluate();
    }

    /// <summary>Changes the mode from the tray menu. A failed save is only logged.</summary>
    public void SetMode(KeepAwakeMode mode)
    {
        Settings = Settings with { Mode = mode };
        try
        {
            _store.Save(Settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log($"Error: could not save settings. {ex.Message}"); // Still applies until exit.
        }

        Evaluate();
    }

    /// <summary>Call about once a second.</summary>
    public void Tick() => Evaluate();

    /// <summary>Call when the PC wakes up. Re-asserts straight away instead of within 60 seconds.</summary>
    public void OnResume() => Evaluate(forceReassert: true);

    /// <summary>Lets the PC sleep normally. Safe to call more than once, on any exit path.</summary>
    public void Release()
    {
        _power.Release();
        _appliedRequest = PowerRequest.None;
    }

    private Session CreateSession(KeepAwakeDuration duration)
    {
        TimerLength = duration;

        // Each enum value is its length in minutes.
        DateTimeOffset? end = duration == KeepAwakeDuration.Indefinitely
            ? null
            : Now.AddMinutes((int)duration);
        return new Session(IsOn: true, end);
    }

    private void Evaluate(bool forceReassert = false)
    {
        var previousState = Current.State;
        Current = Scheduler.Evaluate(Now, Settings, _session, _power.ReadBattery());
        _session = Current.Session; // An expired timer is already gone from this one.

        ApplyPowerRequest(forceReassert);
        if (Current.ShouldBeActive && Settings.Mode == KeepAwakeMode.SimulateActivity)
        {
            _simulator.Update(Now, Settings);
        }

        if (Current.State != previousState)
        {
            _log($"State: {Current.State}");
        }

        Updated?.Invoke();

        if (Current.TimerExpired)
        {
            TimerExpired?.Invoke(Current);
        }
    }

    private void ApplyPowerRequest(bool forceReassert)
    {
        var wanted = GetWantedRequest();
        var changed = wanted != _appliedRequest;
        var reassert = wanted != PowerRequest.None
            && (forceReassert || Now - _lastApplied >= ReassertInterval);
        if (!changed && !reassert)
        {
            return;
        }

        var succeeded = wanted == PowerRequest.None
            ? _power.Release()
            : _power.KeepAwake(keepDisplayOn: wanted == PowerRequest.SystemAndDisplay);

        _appliedRequest = wanted;
        _lastApplied = Now;

        if (!succeeded)
        {
            _log($"Error: Windows refused the power request ({wanted}).");
        }
        else if (changed)
        {
            _log($"Power request: {wanted}");
        }
    }

    private PowerRequest GetWantedRequest()
    {
        if (!Current.ShouldBeActive)
        {
            return PowerRequest.None;
        }

        return Settings.Mode == KeepAwakeMode.SystemOnly
            ? PowerRequest.System
            : PowerRequest.SystemAndDisplay;
    }
}
