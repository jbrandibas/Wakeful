using System.Globalization;
using Wakeful.Scheduling;
using Wakeful.Settings;

namespace Wakeful.Tests;

/// <summary>Dates used here: 2026-12-11 is a Friday, so 12-12 is Saturday and 12-14 Monday.</summary>
public sealed class SchedulerTests
{
    private static readonly BatteryStatus PluggedIn = new(IsOnBattery: false, ChargePercent: 100);
    private static readonly Session On = new(IsOn: true);

    private static readonly AppSettings NoSchedule = new();
    private static readonly AppSettings OfficeHours =
        WithSchedule("09:00", "17:00", new ScheduleSettings().Days.ToArray());

    [Fact]
    public void SwitchedOff_IsOffEvenInsideWindow()
    {
        var decision = Evaluate("2026-12-11 12:00", OfficeHours, Session.Off);

        Assert.Equal(WakefulState.Off, decision.State);
        Assert.False(decision.TimerExpired);
    }

    [Fact]
    public void SwitchedOnWithoutSchedule_IsActive() =>
        Assert.True(Evaluate("2026-12-12 03:00", NoSchedule, On).ShouldBeActive);

    // ---- Schedule windows ----

    [Theory]
    [InlineData("2026-12-11 08:59:59", false)]
    [InlineData("2026-12-11 09:00", true)]
    [InlineData("2026-12-11 16:59:59", true)]
    [InlineData("2026-12-11 17:00", false)]
    [InlineData("2026-12-12 12:00", false)] // Saturday is not selected.
    [InlineData("2026-12-14 12:00", true)]
    public void DaytimeWindow_RespectsTimesAndWeekdays(string now, bool active) =>
        Assert.Equal(active, Evaluate(now, OfficeHours, On).ShouldBeActive);

    [Theory]
    [InlineData("2026-12-11 05:00", false)] // Early Friday belongs to Thursday.
    [InlineData("2026-12-11 21:59", false)]
    [InlineData("2026-12-11 22:00", true)]
    [InlineData("2026-12-12 00:00", true)]
    [InlineData("2026-12-12 05:59", true)]  // Early Saturday belongs to Friday.
    [InlineData("2026-12-12 06:00", false)]
    [InlineData("2026-12-12 22:00", false)]
    public void OvernightWindow_BelongsToTheDayItStarts(string now, bool active)
    {
        var settings = WithSchedule("22:00", "06:00", DayOfWeek.Friday);
        Assert.Equal(active, Evaluate(now, settings, On).ShouldBeActive);
    }

    [Theory]
    [InlineData("2026-12-11 08:59", false)]
    [InlineData("2026-12-11 09:00", true)]
    [InlineData("2026-12-12 08:59", true)]
    [InlineData("2026-12-12 09:00", false)]
    public void EqualStartAndEnd_Covers24Hours(string now, bool active)
    {
        var settings = WithSchedule("09:00", "09:00", DayOfWeek.Friday);
        Assert.Equal(active, Evaluate(now, settings, On).ShouldBeActive);
    }

    // ---- Next start ----

    [Theory]
    [InlineData("2026-12-11 07:00", "2026-12-11 09:00")] // Later today.
    [InlineData("2026-12-11 17:00", "2026-12-14 09:00")] // Friday evening skips to Monday.
    [InlineData("2026-12-12 12:00", "2026-12-14 09:00")]
    public void Waiting_ReportsNextStart(string now, string expected)
    {
        var decision = Evaluate(now, OfficeHours, On);

        Assert.Equal(WakefulState.WaitingForSchedule, decision.State);
        Assert.Equal(At(expected).DateTime, decision.NextStart);
    }

    [Fact]
    public void Waiting_WithOneDaySelected_FindsNextWeek()
    {
        var settings = WithSchedule("09:00", "17:00", DayOfWeek.Friday);
        var decision = Evaluate("2026-12-11 18:00", settings, On);
        Assert.Equal(At("2026-12-18 09:00").DateTime, decision.NextStart);
    }

    [Fact]
    public void Waiting_WithNoDaysSelected_HasNoNextStart()
    {
        var decision = Evaluate("2026-12-11 12:00", WithSchedule("09:00", "17:00"), On);

        Assert.Equal(WakefulState.WaitingForSchedule, decision.State);
        Assert.Null(decision.NextStart);
    }

    // ---- Timers ----

    [Fact]
    public void RunningTimer_OverridesSchedule()
    {
        var decision = Evaluate("2026-12-12 20:00", OfficeHours, TimerUntil("2026-12-12 21:00"));

        Assert.True(decision.ShouldBeActive);
        Assert.False(decision.TimerExpired);
    }

    [Fact]
    public void ExpiredTimer_WithoutSchedule_SwitchesOff()
    {
        var decision = Evaluate("2026-12-12 21:00", NoSchedule, TimerUntil("2026-12-12 21:00"));

        Assert.True(decision.TimerExpired);
        Assert.Equal(WakefulState.Off, decision.State);
        Assert.Equal(Session.Off, decision.Session);
    }

    [Theory]
    [InlineData("2026-12-11 12:00", WakefulState.Active)]
    [InlineData("2026-12-11 20:00", WakefulState.WaitingForSchedule)]
    public void ExpiredTimer_WithSchedule_HandsBackToSchedule(string now, WakefulState expected)
    {
        var decision = Evaluate(now, OfficeHours, TimerUntil(now));

        Assert.True(decision.TimerExpired);
        Assert.Equal(expected, decision.State);
        Assert.Equal(On, decision.Session);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TimerThatEndedDuringSleep_IsReportedOnlyOnce(bool scheduleEnabled)
    {
        var settings = scheduleEnabled ? OfficeHours : NoSchedule;

        // The PC slept from before 21:00 on Friday until Sunday.
        var onWake = Evaluate("2026-12-13 10:00:00", settings, TimerUntil("2026-12-11 21:00"));
        var nextTick = Evaluate("2026-12-13 10:00:01", settings, onWake.Session);

        Assert.True(onWake.TimerExpired);
        Assert.False(nextTick.TimerExpired);
        Assert.Equal(onWake.State, nextTick.State);
    }

    [Fact]
    public void Timer_CountsRealTimeWhenClocksChange()
    {
        // 01:30 at UTC-4 and 01:30 at UTC-5 are an hour apart (clocks going back in autumn).
        var end = new DateTimeOffset(2026, 11, 1, 1, 30, 0, TimeSpan.FromHours(-5));
        var now = new DateTimeOffset(2026, 11, 1, 1, 30, 0, TimeSpan.FromHours(-4));

        var decision = Scheduler.Evaluate(now, NoSchedule, new Session(true, end), PluggedIn);

        Assert.False(decision.TimerExpired);
        Assert.True(decision.ShouldBeActive);
    }

    // ---- Battery ----

    [Theory]
    [InlineData(true, true, 19, WakefulState.PausedOnBattery)]
    [InlineData(true, true, 20, WakefulState.Active)]         // At the threshold is not below it.
    [InlineData(true, false, 5, WakefulState.Active)]         // Plugged in.
    [InlineData(true, true, null, WakefulState.Active)]       // Unknown charge.
    [InlineData(false, true, 5, WakefulState.Active)]         // Rule switched off.
    public void BatteryRule_PausesOnlyBelowThreshold(
        bool ruleEnabled, bool onBattery, int? percent, WakefulState expected)
    {
        var settings = NoSchedule with { Battery = new BatterySettings { Enabled = ruleEnabled } };
        var decision = Evaluate("2026-12-11 12:00", settings, On, new BatteryStatus(onBattery, percent));
        Assert.Equal(expected, decision.State);
    }

    [Fact]
    public void LowBattery_BeatsTimerButKeepsIt()
    {
        var settings = NoSchedule with { Battery = new BatterySettings { Enabled = true } };
        var session = TimerUntil("2026-12-11 13:00");

        var decision = Evaluate("2026-12-11 12:00", settings, session, new BatteryStatus(true, 10));

        Assert.Equal(WakefulState.PausedOnBattery, decision.State);
        Assert.Equal(session, decision.Session);
    }

    [Fact]
    public void TimerEndingDuringBatteryPause_IsStillReported()
    {
        var settings = NoSchedule with { Battery = new BatterySettings { Enabled = true } };

        var decision = Evaluate(
            "2026-12-11 13:00", settings, TimerUntil("2026-12-11 13:00"), new BatteryStatus(true, 10));

        Assert.True(decision.TimerExpired);
        Assert.Equal(WakefulState.Off, decision.State);
    }

    // ---- Helpers ----

    private static Decision Evaluate(
        string now, AppSettings settings, Session session, BatteryStatus? battery = null) =>
        Scheduler.Evaluate(At(now), settings, session, battery ?? PluggedIn);

    private static Session TimerUntil(string end) => new(IsOn: true, At(end));

    // A fixed UTC offset keeps results the same on every PC.
    private static DateTimeOffset At(string text) =>
        new(DateTime.Parse(text, CultureInfo.InvariantCulture), TimeSpan.Zero);

    private static AppSettings WithSchedule(string start, string end, params DayOfWeek[] days) => new()
    {
        Schedule = new ScheduleSettings
        {
            Enabled = true,
            Days = days,
            Start = TimeOnly.Parse(start, CultureInfo.InvariantCulture),
            End = TimeOnly.Parse(end, CultureInfo.InvariantCulture),
        },
    };
}
