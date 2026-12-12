using Wakeful.Settings;

namespace Wakeful.Input;

/// <summary>Decides when to send synthetic input, so it never interferes with real use.</summary>
public sealed class ActivitySimulator
{
    private readonly IInputService _input;
    private readonly Action<string> _log;

    private DateTimeOffset _lastAttempt = DateTimeOffset.MinValue;
    private bool _lastAttemptFailed;

    public ActivitySimulator(IInputService input, Action<string> log)
    {
        _input = input;
        _log = log;
    }

    /// <summary>
    /// Call about once a second while simulating. Sends input only if nobody has touched the PC
    /// for the whole interval. Returns true when input was sent.
    /// </summary>
    public bool Update(DateTimeOffset now, AppSettings settings)
    {
        var interval = TimeSpan.FromSeconds(settings.ActivityIntervalSeconds);

        // Our own input resets the idle time, which normally spaces these out. Checking the last
        // attempt too stops a retry every second when Windows refuses, such as while locked.
        var isIdle = _input.ReadIdleTime() >= interval; // An unknown (null) time counts as not idle.
        if (!isIdle || now - _lastAttempt < interval)
        {
            return false;
        }

        _lastAttempt = now;
        var sent = _input.Send(settings.ActivityMethod);
        LogFailureOnce(sent);
        return sent;
    }

    private void LogFailureOnce(bool sent)
    {
        if (!sent && !_lastAttemptFailed)
        {
            _log("Error: Windows refused simulated input. This is normal while the PC is locked.");
        }

        _lastAttemptFailed = !sent;
    }
}
