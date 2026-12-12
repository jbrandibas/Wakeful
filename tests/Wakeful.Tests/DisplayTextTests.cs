using Wakeful.Scheduling;
using Wakeful.Settings;
using Wakeful.Tray;

namespace Wakeful.Tests;

public sealed class DisplayTextTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(1, "1 min left")]
    [InlineData(42 * 60, "42 min left")]
    [InlineData((41 * 60) + 1, "42 min left")]
    [InlineData(3600, "1 h left")]
    [InlineData(3601, "1 h 1 min left")]
    [InlineData(4 * 3600, "4 h left")]
    public void ActiveWithTimer_ShowsTimeLeft(int secondsLeft, string expected)
    {
        var session = new Session(IsOn: true, Now.AddSeconds(secondsLeft));
        Assert.Equal($"Wakeful: Active (System + display), {expected}", Tooltip(WakefulState.Active, session));
    }

    [Fact]
    public void OtherStates_SaySo()
    {
        var on = new Session(IsOn: true);

        Assert.Equal("Wakeful: Active (System + display)", Tooltip(WakefulState.Active, on));
        Assert.Equal("Wakeful: Paused, battery below 20%", Tooltip(WakefulState.PausedOnBattery, on));
        Assert.Equal("Wakeful: Idle", Tooltip(WakefulState.Off, Session.Off));
        Assert.Equal(
            "Wakeful: Waiting for schedule, next active Mon 08:00",
            Tooltip(WakefulState.WaitingForSchedule, on, new DateTime(2026, 12, 14, 8, 0, 0)));
        Assert.Equal(
            "Wakeful: Waiting for schedule, no days selected",
            Tooltip(WakefulState.WaitingForSchedule, on));
    }

    [Fact]
    public void StatusDetail_ExplainsEachState()
    {
        var off = new Decision(WakefulState.Off, Session.Off);
        var active = new Decision(WakefulState.Active, new Session(IsOn: true, Now.AddMinutes(42)));

        var waiting = new Decision(
            WakefulState.WaitingForSchedule, new Session(IsOn: true), NextStart: new DateTime(2026, 12, 14, 8, 0, 0));

        Assert.Equal("Click the tray icon to turn it on.", Detail(off));
        Assert.Equal("System + display, 42 min left", Detail(active));
        Assert.Equal("Waiting for schedule, next active Mon 08:00", Detail(waiting));

        static string Detail(Decision decision) => DisplayText.StatusDetail(decision, new AppSettings(), Now);
    }

    private static string Tooltip(WakefulState state, Session session, DateTime? nextStart = null) =>
        DisplayText.Tooltip(new Decision(state, session, NextStart: nextStart), new AppSettings(), Now);
}
