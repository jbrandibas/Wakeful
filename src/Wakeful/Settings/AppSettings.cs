namespace Wakeful.Settings;

/// <summary>How hard Wakeful works to keep the PC awake.</summary>
public enum KeepAwakeMode
{
    /// <summary>Prevents sleep. The screen can still turn off.</summary>
    SystemOnly,

    /// <summary>Prevents sleep and keeps the screen on.</summary>
    SystemAndDisplay,

    /// <summary>Same as SystemAndDisplay, plus small synthetic input so chat apps see activity.</summary>
    SimulateActivity,
}

/// <summary>Which synthetic input SimulateActivity sends.</summary>
public enum ActivityMethod
{
    F15Key,
    MouseNudge,
}

/// <summary>The quick timer choices. Each number is the length in minutes; 0 means no end.</summary>
public enum KeepAwakeDuration
{
    Indefinitely = 0,
    Minutes15 = 15,
    Minutes30 = 30,
    Hours1 = 60,
    Hours2 = 120,
    Hours4 = 240,
}

/// <summary>
/// Everything the user can configure. Instances never change after creation, so editing
/// means making a copy ("with { ... }") and saving that. Property initializers are the defaults.
/// "Start with Windows" is not here: the registry is its only source of truth.
/// </summary>
public sealed record AppSettings
{
    public const int MinIntervalSeconds = 30;
    public const int MaxIntervalSeconds = 600;

    public KeepAwakeMode Mode { get; init; } = KeepAwakeMode.SystemAndDisplay;
    public ActivityMethod ActivityMethod { get; init; } = ActivityMethod.F15Key;
    public int ActivityIntervalSeconds { get; init; } = 240;
    public KeepAwakeDuration DefaultDuration { get; init; } = KeepAwakeDuration.Indefinitely;
    public ScheduleSettings Schedule { get; init; } = new();
    public BatterySettings Battery { get; init; } = new();
    public bool StartMinimized { get; init; } = true;
    public bool ActivateOnLaunch { get; init; }
    public bool ShowNotifications { get; init; } = true;

    /// <summary>Returns a copy with missing parts filled in and numbers pulled into range.</summary>
    public AppSettings Normalize() => this with
    {
        ActivityIntervalSeconds =
            Math.Clamp(ActivityIntervalSeconds, MinIntervalSeconds, MaxIntervalSeconds),

        // JSON can contain an explicit null even though these types say "never null".
        Schedule = (Schedule ?? new ScheduleSettings()).Normalize(),
        Battery = (Battery ?? new BatterySettings()).Normalize(),
    };
}

/// <summary>Weekly window in which Wakeful may be active. End before start means overnight.</summary>
public sealed record ScheduleSettings
{
    private static readonly DayOfWeek[] Weekdays =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
        DayOfWeek.Thursday, DayOfWeek.Friday,
    ];

    public bool Enabled { get; init; }
    public IReadOnlyList<DayOfWeek> Days { get; init; } = Weekdays;
    public TimeOnly Start { get; init; } = new(9, 0);
    public TimeOnly End { get; init; } = new(17, 0);

    public ScheduleSettings Normalize() => this with
    {
        Days = (Days ?? Weekdays).Distinct().ToArray(),
    };
}

/// <summary>Optional pause when running on battery below a set charge.</summary>
public sealed record BatterySettings
{
    public const int MinThresholdPercent = 1;
    public const int MaxThresholdPercent = 100;

    public bool Enabled { get; init; }
    public int ThresholdPercent { get; init; } = 20;

    public BatterySettings Normalize() => this with
    {
        ThresholdPercent = Math.Clamp(ThresholdPercent, MinThresholdPercent, MaxThresholdPercent),
    };
}
