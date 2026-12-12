using Wakeful.Settings;

namespace Wakeful.Scheduling;

/// <summary>
/// Decides whether Wakeful should be active. Pure logic: everything it needs is passed in,
/// so the same inputs always give the same answer and tests can pretend it is any time.
/// </summary>
public static class Scheduler
{
    private const int DaysInWeek = 7;

    /// <summary>Applies the rules in order of priority. The first one that matches wins.</summary>
    /// <param name="now">Current time, with the PC's local UTC offset.</param>
    public static Decision Evaluate(
        DateTimeOffset now, AppSettings settings, Session session, BatteryStatus battery)
    {
        // Handle expiry first, so a timer that ends during a battery pause is still reported.
        var expired = session.IsOn && session.TimerEnd <= now;
        if (expired)
        {
            // With a schedule, the schedule takes over. Without one, Wakeful switches off.
            session = settings.Schedule.Enabled ? new Session(IsOn: true) : Session.Off;
        }

        if (!session.IsOn)
        {
            return new Decision(WakefulState.Off, session, expired);
        }

        if (IsBatteryTooLow(settings.Battery, battery))
        {
            return new Decision(WakefulState.PausedOnBattery, session, expired);
        }

        // A running timer was picked by hand, so it overrides the schedule.
        var ignoreSchedule = session.TimerEnd is not null || !settings.Schedule.Enabled;
        if (ignoreSchedule || IsInWindow(now.DateTime, settings.Schedule))
        {
            return new Decision(WakefulState.Active, session, expired);
        }

        var nextStart = FindNextStart(now.DateTime, settings.Schedule);
        return new Decision(WakefulState.WaitingForSchedule, session, expired, nextStart);
    }

    /// <summary>
    /// True inside the schedule window. The start time is included and the end time is not.
    /// An overnight window belongs to the day it starts on, so "Friday 22:00 to 06:00"
    /// covers early Saturday. Equal start and end times cover 24 hours from the start.
    /// </summary>
    public static bool IsInWindow(DateTime localNow, ScheduleSettings schedule)
    {
        var time = TimeOnly.FromDateTime(localNow);
        var startsToday = schedule.Days.Contains(localNow.DayOfWeek);

        if (schedule.Start < schedule.End)
        {
            return startsToday && time >= schedule.Start && time < schedule.End;
        }

        // Crosses midnight: either tonight's window has opened, or last night's is still open.
        var startedYesterday = schedule.Days.Contains(localNow.AddDays(-1).DayOfWeek);
        return (startsToday && time >= schedule.Start)
            || (startedYesterday && time < schedule.End);
    }

    /// <summary>Finds when the window next opens, or null if no weekdays are selected.</summary>
    public static DateTime? FindNextStart(DateTime localNow, ScheduleSettings schedule)
    {
        // Day 7 is this weekday next week, needed when it's the only day and today's has begun.
        for (var offset = 0; offset <= DaysInWeek; offset++)
        {
            var start = localNow.Date.AddDays(offset) + schedule.Start.ToTimeSpan();
            if (start > localNow && schedule.Days.Contains(start.DayOfWeek))
            {
                return start;
            }
        }

        return null;
    }

    private static bool IsBatteryTooLow(BatterySettings rule, BatteryStatus battery) =>
        // Comparing a null percent gives false, so an unknown level never pauses.
        rule.Enabled && battery.IsOnBattery && battery.ChargePercent < rule.ThresholdPercent;
}
