using Wakeful.Settings;
using Wakeful.UI;

namespace Wakeful.Tests;

public sealed class SettingsFormTests
{
    [Fact]
    public void Form_ReturnsTheValuesItWasGiven()
    {
        // Every value differs from its default, so a control that isn't connected fails the test.
        var original = new AppSettings
        {
            Mode = KeepAwakeMode.SimulateActivity,
            ActivityMethod = ActivityMethod.MouseNudge,
            ActivityIntervalSeconds = 90,
            DefaultDuration = KeepAwakeDuration.Hours2,
            Schedule = new ScheduleSettings
            {
                Enabled = true,
                Days = [DayOfWeek.Tuesday, DayOfWeek.Sunday],
                Start = new TimeOnly(22, 0),
                End = new TimeOnly(6, 30),
            },
            Battery = new BatterySettings { Enabled = true, ThresholdPercent = 35 },
            StartMinimized = false,
            ActivateOnLaunch = true,
            ShowNotifications = false,
        };

        var (read, startWithWindows) = ShowAndRead(original, startWithWindows: true);

        Assert.True(startWithWindows);
        Assert.Equal(original.Schedule.Days, read.Schedule.Days);

        // Records compare lists by reference, so share the list before comparing the rest.
        Assert.Equal(original, read with { Schedule = read.Schedule with { Days = original.Schedule.Days } });
    }

    [Theory]
    [InlineData(KeepAwakeMode.SystemOnly)]
    [InlineData(KeepAwakeMode.SystemAndDisplay)]
    public void Form_ReturnsOtherModes(KeepAwakeMode mode) =>
        Assert.Equal(mode, ShowAndRead(new AppSettings { Mode = mode }, false).Settings.Mode);

    /// <summary>WinForms controls need a single-threaded apartment, which xUnit doesn't use.</summary>
    private static (AppSettings Settings, bool StartWithWindows) ShowAndRead(
        AppSettings settings, bool startWithWindows)
    {
        (AppSettings, bool) result = default;
        Exception? failure = null;

        var thread = new Thread(() =>
        {
            try
            {
                using var form = new SettingsForm(settings, startWithWindows, (_, _) => { });
                result = (form.ReadValues(), form.StartWithWindows);
            }
            catch (Exception ex)
            {
                failure = ex; // Reported below, on the test's own thread.
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(failure);
        return result;
    }
}
