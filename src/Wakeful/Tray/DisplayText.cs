using System.Globalization;
using Wakeful.Scheduling;
using Wakeful.Settings;

namespace Wakeful.Tray;

/// <summary>Turns states and settings into the words shown to the user.</summary>
public static class DisplayText
{
    public static string NameOf(KeepAwakeMode mode) => mode switch
    {
        KeepAwakeMode.SystemOnly => "System only",
        KeepAwakeMode.SystemAndDisplay => "System + display",
        KeepAwakeMode.SimulateActivity => "Simulate activity",
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };

    public static string NameOf(KeepAwakeDuration duration) => duration switch
    {
        KeepAwakeDuration.Indefinitely => "Indefinitely",
        KeepAwakeDuration.Minutes15 => "15 minutes",
        KeepAwakeDuration.Minutes30 => "30 minutes",
        KeepAwakeDuration.Hours1 => "1 hour",
        KeepAwakeDuration.Hours2 => "2 hours",
        KeepAwakeDuration.Hours4 => "4 hours",
        _ => throw new ArgumentOutOfRangeException(nameof(duration)),
    };

    /// <summary>The tray tooltip, for example "Wakeful: Active (System + display), 42 min left".</summary>
    public static string Tooltip(Decision decision, AppSettings settings, DateTimeOffset now) =>
        "Wakeful: " + Describe(decision, settings, now);

    /// <summary>Explains the ACTIVE or INACTIVE status in the settings window.</summary>
    public static string StatusDetail(Decision decision, AppSettings settings, DateTimeOffset now) =>
        decision.State switch
        {
            WakefulState.Off => "",
            WakefulState.Active => Doing(settings.Mode) + TimeLeft(decision.Session.TimerEnd, now),
            _ => Describe(decision, settings, now),
        };

    /// <summary>The tray menu's on/off item, for example "Active (42 min left)".</summary>
    public static string ActiveMenuText(Decision decision, DateTimeOffset now) =>
        decision.Session.TimerEnd is { } end ? $"Active ({TimeLeftText(end, now)})" : "Active";

    /// <summary>
    /// True if this "Keep awake for" choice is the one running, so the menu can mark it.
    /// </summary>
    /// <param name="choice">A length, or null for "Until a specific time".</param>
    /// <param name="timerLength">The length that started the timer, from AppController.</param>
    public static bool IsRunning(KeepAwakeDuration? choice, Decision decision, KeepAwakeDuration? timerLength)
    {
        if (!decision.Session.IsOn)
        {
            return false;
        }

        // On without a timer means Indefinitely, however it was switched on.
        return decision.Session.TimerEnd is null
            ? choice == KeepAwakeDuration.Indefinitely
            : choice == timerLength;
    }

    /// <summary>What Wakeful is doing while active, for example "Simulating activity".</summary>
    private static string Doing(KeepAwakeMode mode) => mode switch
    {
        KeepAwakeMode.SystemOnly => "Keeping the PC awake",
        KeepAwakeMode.SystemAndDisplay => "Keeping the PC and screen awake",
        KeepAwakeMode.SimulateActivity => "Simulating activity",
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };

    private static string Describe(Decision decision, AppSettings settings, DateTimeOffset now) =>
        decision.State switch
        {
            WakefulState.Active => $"Active ({NameOf(settings.Mode)}){TimeLeft(decision.Session.TimerEnd, now)}",
            WakefulState.WaitingForSchedule => $"Waiting for schedule{NextActive(decision.NextStart)}",
            WakefulState.PausedOnBattery => $"Paused, battery below {settings.Battery.ThresholdPercent}%",
            _ => "Idle",
        };

    private static string TimeLeft(DateTimeOffset? timerEnd, DateTimeOffset now) =>
        timerEnd is null ? "" : ", " + TimeLeftText(timerEnd.Value, now);

    private static string TimeLeftText(DateTimeOffset timerEnd, DateTimeOffset now)
    {
        // Round up, so a new 15-minute timer says 15 and the last minute says 1.
        var totalMinutes = (int)Math.Ceiling((timerEnd - now).TotalMinutes);
        var (hours, minutes) = Math.DivRem(totalMinutes, 60);

        return (hours, minutes) switch
        {
            (0, _) => $"{minutes} min left",
            (_, 0) => $"{hours} h left",
            _ => $"{hours} h {minutes} min left",
        };
    }

    private static string NextActive(DateTime? nextStart) => nextStart is null
        ? ", no days selected"
        : ", next active " + nextStart.Value.ToString("ddd HH:mm", CultureInfo.InvariantCulture);
}
