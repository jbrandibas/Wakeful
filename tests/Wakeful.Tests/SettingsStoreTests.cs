using Wakeful.Settings;

namespace Wakeful.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "WakefulTests-" + Guid.NewGuid());
    private readonly List<string> _warnings = [];
    private readonly string _path;
    private readonly SettingsStore _store;

    public SettingsStoreTests()
    {
        _path = Path.Combine(_folder, "settings.json");
        _store = new SettingsStore(_path, _warnings.Add);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void MissingFile_GivesDefaultsAndWarns()
    {
        AssertDefaults(_store.Load());
        Assert.Single(_warnings);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{ not json")]
    [InlineData("[]")]
    [InlineData("""{ "activityIntervalSeconds": "soon" }""")]
    [InlineData("""{ "mode": "Turbo" }""")]
    [InlineData("""{ "mode": 99 }""")]
    [InlineData("""{ "schedule": { "start": "25:99" } }""")]
    public void UnusableFile_GivesDefaultsAndWarns(string json)
    {
        WriteFile(json);

        AssertDefaults(_store.Load());
        Assert.Single(_warnings);
    }

    [Fact]
    public void UnknownKeys_AreIgnored()
    {
        WriteFile("""{ "futureFeature": true, "mode": "SystemOnly" }""");

        Assert.Equal(KeepAwakeMode.SystemOnly, _store.Load().Mode);
        Assert.Empty(_warnings);
    }

    [Fact]
    public void MissingKeys_KeepTheirDefaults()
    {
        WriteFile("""{ "battery": { "enabled": true } }""");

        var settings = _store.Load();

        Assert.True(settings.Battery.Enabled);
        Assert.Equal(20, settings.Battery.ThresholdPercent);
        Assert.Equal(240, settings.ActivityIntervalSeconds);
    }

    [Fact]
    public void NullSections_FallBackToDefaults()
    {
        WriteFile("""{ "schedule": null, "battery": null }""");
        AssertDefaults(_store.Load());

        WriteFile("""{ "schedule": { "days": null } }""");
        AssertDefaults(_store.Load());
    }

    [Theory]
    [InlineData(-5, 30)]
    [InlineData(29, 30)]
    [InlineData(30, 30)]
    [InlineData(600, 600)]
    [InlineData(601, 600)]
    public void Interval_IsClamped(int stored, int expected)
    {
        WriteFile($$"""{ "activityIntervalSeconds": {{stored}} }""");
        Assert.Equal(expected, _store.Load().ActivityIntervalSeconds);
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 1)]
    [InlineData(55, 55)]
    [InlineData(101, 100)]
    public void BatteryThreshold_IsClamped(int stored, int expected)
    {
        WriteFile($$"""{ "battery": { "thresholdPercent": {{stored}} } }""");
        Assert.Equal(expected, _store.Load().Battery.ThresholdPercent);
    }

    [Fact]
    public void SaveThenLoad_KeepsEveryValue()
    {
        // Every value differs from its default, so a property that isn't saved fails the test.
        var saved = new AppSettings
        {
            Mode = KeepAwakeMode.SimulateActivity,
            ActivityMethod = ActivityMethod.MouseNudge,
            ActivityIntervalSeconds = 90,
            DefaultDuration = KeepAwakeDuration.Hours2,
            Schedule = new ScheduleSettings
            {
                Enabled = true,
                Days = [DayOfWeek.Saturday, DayOfWeek.Sunday],
                Start = new TimeOnly(22, 0),
                End = new TimeOnly(6, 30),
            },
            Battery = new BatterySettings { Enabled = true, ThresholdPercent = 35 },
            StartMinimized = false,
            ActivateOnLaunch = true,
            ShowNotifications = false,
        };

        _store.Save(saved);
        var loaded = _store.Load();

        Assert.Empty(_warnings);
        Assert.Equal(saved.Schedule.Days, loaded.Schedule.Days);

        // Records compare lists by reference, so share the list before comparing the rest.
        var comparable = loaded with { Schedule = loaded.Schedule with { Days = saved.Schedule.Days } };
        Assert.Equal(saved, comparable);
    }

    [Fact]
    public void Save_ReplacesExistingFileAndLeavesNoTemporaryFile()
    {
        _store.Save(new AppSettings());
        _store.Save(new AppSettings { Mode = KeepAwakeMode.SystemOnly });

        Assert.Equal(KeepAwakeMode.SystemOnly, _store.Load().Mode);
        Assert.Equal([_path], Directory.GetFiles(_folder));
    }

    private void WriteFile(string json)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(_path, json);
    }

    /// <summary>The expected defaults, written out so an accidental change to one is caught.</summary>
    private static void AssertDefaults(AppSettings settings)
    {
        Assert.Equal(KeepAwakeMode.SystemAndDisplay, settings.Mode);
        Assert.Equal(ActivityMethod.F15Key, settings.ActivityMethod);
        Assert.Equal(240, settings.ActivityIntervalSeconds);
        Assert.Equal(KeepAwakeDuration.Indefinitely, settings.DefaultDuration);
        Assert.False(settings.Schedule.Enabled);
        Assert.Equal(
            [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday],
            settings.Schedule.Days);
        Assert.Equal(new TimeOnly(9, 0), settings.Schedule.Start);
        Assert.Equal(new TimeOnly(17, 0), settings.Schedule.End);
        Assert.False(settings.Battery.Enabled);
        Assert.Equal(20, settings.Battery.ThresholdPercent);
        Assert.True(settings.StartMinimized);
        Assert.False(settings.ActivateOnLaunch);
        Assert.True(settings.ShowNotifications);
    }
}
