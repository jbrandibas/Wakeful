using Wakeful.Power;
using Wakeful.Scheduling;
using Wakeful.Settings;

namespace Wakeful.Tests;

public sealed class AppControllerTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "WakefulTests-" + Guid.NewGuid());
    private readonly FakePower _power = new();
    private readonly FakeInput _input = new(); // Says the user has been idle for an hour.
    private readonly FakeClock _clock = new(); // Starts Friday 2026-12-11 12:00.
    private readonly List<string> _log = [];
    private readonly List<Decision> _expiries = [];

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void StartsIdleByDefault()
    {
        var controller = Create();

        Assert.Equal(WakefulState.Off, controller.Current.State);
        Assert.Empty(_power.Calls);
    }

    [Fact]
    public void Toggle_HoldsThenReleases()
    {
        var controller = Create();

        controller.Toggle();
        controller.Toggle();

        Assert.Equal(["display", "release"], _power.Calls);
    }

    [Fact]
    public void Toggle_UsesDefaultDuration()
    {
        var controller = Create(new AppSettings { DefaultDuration = KeepAwakeDuration.Hours2 });

        controller.Toggle();

        Assert.Equal(_clock.GetLocalNow().AddHours(2), controller.Current.Session.TimerEnd);
    }

    [Fact]
    public void RemembersWhichChoiceStartedTheTimer()
    {
        var controller = Create(new AppSettings { DefaultDuration = KeepAwakeDuration.Hours2 });

        controller.KeepAwakeFor(KeepAwakeDuration.Minutes30);
        Assert.Equal(KeepAwakeDuration.Minutes30, controller.TimerLength);

        controller.KeepAwakeUntil(new TimeOnly(17, 0));
        Assert.Null(controller.TimerLength);

        controller.Toggle(); // Off
        controller.Toggle(); // On again, for the default duration
        Assert.Equal(KeepAwakeDuration.Hours2, controller.TimerLength);
    }

    [Fact]
    public void WhileActive_ReassertsEvery60Seconds()
    {
        var controller = Create();
        controller.Toggle();

        TickAfter(controller, TimeSpan.FromSeconds(59));
        Assert.Single(_power.Calls);

        TickAfter(controller, TimeSpan.FromSeconds(1));
        Assert.Equal(["display", "display"], _power.Calls);
    }

    [Fact]
    public void SetMode_AppliesImmediatelyAndIsSaved()
    {
        var controller = Create();
        controller.Toggle();

        controller.SetMode(KeepAwakeMode.SystemOnly);

        Assert.Equal(["display", "system"], _power.Calls);
        Assert.Equal(KeepAwakeMode.SystemOnly, CreateStore().Load().Mode);
    }

    [Fact]
    public void ApplySettings_TakesEffectImmediatelyAndIsSaved()
    {
        var controller = Create();
        controller.Toggle();

        // The clock says 12:00, so a window starting at 13:00 is not open yet.
        controller.ApplySettings(new AppSettings
        {
            Schedule = new ScheduleSettings { Enabled = true, Start = new TimeOnly(13, 0) },
        });

        Assert.Equal(WakefulState.WaitingForSchedule, controller.Current.State);
        Assert.Equal(["display", "release"], _power.Calls);
        Assert.True(CreateStore().Load().Schedule.Enabled);
    }

    [Fact]
    public void TimerExpiry_ReleasesAndNotifiesOnce()
    {
        var controller = Create();
        controller.KeepAwakeFor(KeepAwakeDuration.Minutes15);

        TickAfter(controller, TimeSpan.FromMinutes(15));
        TickAfter(controller, TimeSpan.FromSeconds(1));

        Assert.Single(_expiries);
        Assert.Equal("release", _power.Calls[^1]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TimerThatEndedDuringSleep_NotifiesOnce(bool resumeEventComesFirst)
    {
        var controller = Create();
        controller.KeepAwakeFor(KeepAwakeDuration.Minutes15);
        _clock.Advance(TimeSpan.FromHours(9));

        if (resumeEventComesFirst)
        {
            controller.OnResume();
            controller.Tick();
        }
        else
        {
            controller.Tick();
            controller.OnResume();
        }

        Assert.Single(_expiries);
        Assert.Equal(WakefulState.Off, controller.Current.State);
        Assert.Equal("release", _power.Calls[^1]);
    }

    [Fact]
    public void Resume_WithTimeLeft_ReassertsImmediately()
    {
        var controller = Create();
        controller.KeepAwakeFor(KeepAwakeDuration.Hours1);
        _clock.Advance(TimeSpan.FromSeconds(10));

        controller.OnResume();

        Assert.Equal(["display", "display"], _power.Calls);
        Assert.Empty(_expiries);
    }

    [Fact]
    public void Resume_WhileIdle_HoldsNothing()
    {
        var controller = Create();
        controller.OnResume();
        Assert.Empty(_power.Calls);
    }

    [Theory]
    [InlineData(12, 30, "2026-12-11 12:30")]
    [InlineData(12, 0, "2026-12-12 12:00")] // Exactly now means tomorrow.
    [InlineData(6, 0, "2026-12-12 06:00")]
    public void KeepAwakeUntil_PicksNextOccurrence(int hour, int minute, string expected)
    {
        var controller = Create();

        controller.KeepAwakeUntil(new TimeOnly(hour, minute));

        Assert.Equal(expected, controller.Current.Session.TimerEnd?.ToString("yyyy-MM-dd HH:mm"));
    }

    [Fact]
    public void ActivateOnLaunch_UsesDefaultDuration()
    {
        var controller = Create(new AppSettings
        {
            ActivateOnLaunch = true,
            DefaultDuration = KeepAwakeDuration.Minutes30,
        });

        Assert.Equal(WakefulState.Active, controller.Current.State);
        Assert.NotNull(controller.Current.Session.TimerEnd);
    }

    [Fact]
    public void ActivateOnLaunch_WithSchedule_FollowsSchedule()
    {
        var controller = Create(new AppSettings
        {
            ActivateOnLaunch = true,
            DefaultDuration = KeepAwakeDuration.Minutes30,
            Schedule = new ScheduleSettings { Enabled = true, Start = new TimeOnly(13, 0) },
        });
        Assert.Equal(WakefulState.WaitingForSchedule, controller.Current.State);

        TickAfter(controller, TimeSpan.FromHours(1));

        Assert.Equal(WakefulState.Active, controller.Current.State);
    }

    [Fact]
    public void SimulateActivity_KeepsDisplayOnAndSendsInput()
    {
        Create(new AppSettings { Mode = KeepAwakeMode.SimulateActivity }).Toggle();

        Assert.Equal(["display"], _power.Calls);
        Assert.Equal([ActivityMethod.F15Key], _input.Sent);
    }

    [Theory]
    [InlineData(KeepAwakeMode.SystemOnly)]
    [InlineData(KeepAwakeMode.SystemAndDisplay)]
    public void OtherModes_NeverSendInput(KeepAwakeMode mode)
    {
        Create(new AppSettings { Mode = mode }).Toggle();
        Assert.Empty(_input.Sent);
    }

    [Fact]
    public void SimulateActivity_SendsNothingWhileOffOrWaitingOrPaused()
    {
        var controller = Create(new AppSettings { Mode = KeepAwakeMode.SimulateActivity });
        controller.Tick(); // Off.

        controller.ApplySettings(controller.Settings with
        {
            Schedule = new ScheduleSettings { Enabled = true, Start = new TimeOnly(13, 0) },
        });
        controller.Toggle();
        Assert.Equal(WakefulState.WaitingForSchedule, controller.Current.State);

        _power.Battery = new BatteryStatus(IsOnBattery: true, ChargePercent: 10);
        controller.ApplySettings(controller.Settings with
        {
            Schedule = new ScheduleSettings(),
            Battery = new BatterySettings { Enabled = true },
        });
        Assert.Equal(WakefulState.PausedOnBattery, controller.Current.State);

        Assert.Empty(_input.Sent);
    }

    [Fact]
    public void RefusedPowerRequest_IsLogged()
    {
        _power.Succeeds = false;
        Create().Toggle();
        Assert.Contains(_log, line => line.StartsWith("Error:"));
    }

    // ---- Helpers ----

    private SettingsStore CreateStore() => new(Path.Combine(_folder, "settings.json"), _ => { });

    private AppController Create(AppSettings? settings = null)
    {
        var store = CreateStore();
        store.Save(settings ?? new AppSettings());

        var controller = new AppController(_power, _input, store, _clock, _log.Add);
        controller.TimerExpired += _expiries.Add;
        controller.Start();
        return controller;
    }

    private void TickAfter(AppController controller, TimeSpan time)
    {
        _clock.Advance(time);
        controller.Tick();
    }

    private sealed class FakePower : IPowerService
    {
        public List<string> Calls { get; } = [];
        public bool Succeeds { get; set; } = true;
        public BatteryStatus Battery { get; set; } = BatteryStatus.Unknown;

        public bool KeepAwake(bool keepDisplayOn)
        {
            Calls.Add(keepDisplayOn ? "display" : "system");
            return Succeeds;
        }

        public bool Release()
        {
            Calls.Add("release");
            return Succeeds;
        }

        public BatteryStatus ReadBattery() => Battery;
    }

    private sealed class FakeClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan time) => _now += time;
    }
}
