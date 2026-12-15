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

        Assert.Equal("", Detail(off));
        Assert.Equal("Keeping the PC and screen awake, 42 min left", Detail(active));
        Assert.Equal("Waiting for schedule, next active Mon 08:00", Detail(waiting));

        static string Detail(Decision decision) => DisplayText.StatusDetail(decision, new AppSettings(), Now);
    }

    [Theory]
    [InlineData(KeepAwakeMode.SystemOnly, "Keeping the PC awake")]
    [InlineData(KeepAwakeMode.SystemAndDisplay, "Keeping the PC and screen awake")]
    [InlineData(KeepAwakeMode.SimulateActivity, "Simulating activity")]
    public void StatusDetail_WhileActive_SaysWhatItIsDoing(KeepAwakeMode mode, string expected)
    {
        var active = new Decision(WakefulState.Active, new Session(IsOn: true));
        var settings = new AppSettings { Mode = mode };

        Assert.Equal(expected, DisplayText.StatusDetail(active, settings, Now));
    }

    [Fact]
    public void ActiveMenuText_ShowsTimeLeftOnlyWithATimer()
    {
        var withTimer = new Decision(WakefulState.Active, new Session(IsOn: true, Now.AddMinutes(42)));
        var noTimer = new Decision(WakefulState.Active, new Session(IsOn: true));

        Assert.Equal("Active (42 min left)", DisplayText.ActiveMenuText(withTimer, Now));
        Assert.Equal("Active", DisplayText.ActiveMenuText(noTimer, Now));
        Assert.Equal("Active", DisplayText.ActiveMenuText(new Decision(WakefulState.Off, Session.Off), Now));
    }

    [Fact]
    public void IsRunning_MarksTheChoiceThatStartedTheTimer()
    {
        var timer = new Decision(WakefulState.Active, new Session(IsOn: true, Now.AddMinutes(20)));

        Assert.True(DisplayText.IsRunning(KeepAwakeDuration.Minutes30, timer, KeepAwakeDuration.Minutes30));
        Assert.False(DisplayText.IsRunning(KeepAwakeDuration.Hours1, timer, KeepAwakeDuration.Minutes30));
        Assert.False(DisplayText.IsRunning(null, timer, KeepAwakeDuration.Minutes30));

        // null stands for "Until a specific time".
        Assert.True(DisplayText.IsRunning(null, timer, timerLength: null));
    }

    [Fact]
    public void IsRunning_OnWithoutTimer_MarksIndefinitely()
    {
        // The leftover length from an expired timer must not be marked.
        var noTimer = new Decision(WakefulState.Active, new Session(IsOn: true));

        Assert.True(DisplayText.IsRunning(KeepAwakeDuration.Indefinitely, noTimer, KeepAwakeDuration.Minutes15));
        Assert.False(DisplayText.IsRunning(KeepAwakeDuration.Minutes15, noTimer, KeepAwakeDuration.Minutes15));
    }

    [Fact]
    public void IsRunning_WhenOff_MarksNothing()
    {
        var off = new Decision(WakefulState.Off, Session.Off);

        foreach (var duration in Enum.GetValues<KeepAwakeDuration>())
        {
            Assert.False(DisplayText.IsRunning(duration, off, duration));
        }

        Assert.False(DisplayText.IsRunning(null, off, timerLength: null));
    }

    private static string Tooltip(WakefulState state, Session session, DateTime? nextStart = null) =>
        DisplayText.Tooltip(new Decision(state, session, NextStart: nextStart), new AppSettings(), Now);
}
