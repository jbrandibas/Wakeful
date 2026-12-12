namespace Wakeful.Scheduling;

public enum WakefulState
{
    /// <summary>Switched off.</summary>
    Off,

    /// <summary>Keeping the PC awake.</summary>
    Active,

    /// <summary>Switched on, but outside the schedule window.</summary>
    WaitingForSchedule,

    /// <summary>Switched on, but paused because the battery is low.</summary>
    PausedOnBattery,
}

/// <summary>What the user has asked for right now.</summary>
/// <param name="IsOn">True when Wakeful is switched on.</param>
/// <param name="TimerEnd">When the current timer ends, or null when there is no timer.</param>
public sealed record Session(bool IsOn, DateTimeOffset? TimerEnd = null)
{
    public static Session Off { get; } = new(IsOn: false);
}

/// <summary>The scheduler's answer.</summary>
/// <param name="State">What Wakeful should be doing.</param>
/// <param name="Session">
/// The session to use next time. An expired timer is already removed from it, so keeping
/// this value guarantees each expiry is reported only once.
/// </param>
/// <param name="TimerExpired">True if the timer ran out, so the user can be notified.</param>
/// <param name="NextStart">While waiting: when the schedule next opens, in local time.</param>
public sealed record Decision(
    WakefulState State,
    Session Session,
    bool TimerExpired = false,
    DateTime? NextStart = null)
{
    public bool ShouldBeActive => State == WakefulState.Active;
}
