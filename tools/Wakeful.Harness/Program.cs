using Wakeful.Harness;
using Wakeful.Input;
using Wakeful.Power;
using Wakeful.Scheduling;
using Wakeful.Settings;

var options = HarnessOptions.Parse(args);
if (options is null)
{
    Console.WriteLine(HarnessOptions.Usage);
    return 1;
}

IPowerService power = new PowerService();
var simulator = new ActivitySimulator(new InputService(), Log);
var settings = new AppSettings
{
    Mode = options.Mode,
    ActivityMethod = options.Method,
    ActivityIntervalSeconds = AppSettings.MinIntervalSeconds,
    Battery = new BatterySettings { Enabled = options.FakeBatteryPercent is not null },
};
var keepDisplayOn = options.Mode != KeepAwakeMode.SystemOnly;
var session = StartTimer();
WakefulState? lastState = null;
var lastAssert = DateTimeOffset.MinValue;

Console.WriteLine($"Mode: {options.Mode}. Timer: {options.Seconds} seconds.");
Console.WriteLine("Press Enter to switch on or off, Esc to exit.");

try
{
    // Everything stays on this one thread, because Windows tracks the request per thread.
    while (true)
    {
        var decision = Scheduler.Evaluate(DateTimeOffset.Now, settings, session, ReadBattery());
        session = decision.Session;

        if (decision.TimerExpired)
        {
            Log("Timer expired.");
        }

        Apply(decision.State);

        var simulating = decision.ShouldBeActive && settings.Mode == KeepAwakeMode.SimulateActivity;
        if (simulating && simulator.Update(DateTimeOffset.Now, settings))
        {
            Log($"Sent {settings.ActivityMethod}.");
        }

        // With no keyboard attached (a script), stop once there is nothing left to do.
        if (Console.IsInputRedirected ? !session.IsOn : HandleKeys())
        {
            return 0;
        }

        Thread.Sleep(250);
    }
}
finally
{
    power.Release();
}

Session StartTimer() => new(IsOn: true, DateTimeOffset.Now.AddSeconds(options.Seconds));

BatteryStatus ReadBattery() => options.FakeBatteryPercent is int percent
    ? new BatteryStatus(IsOnBattery: true, percent)
    : power.ReadBattery();

void Apply(WakefulState state)
{
    var changed = state != lastState;
    var isActive = state == WakefulState.Active;
    var reassertDue = isActive && DateTimeOffset.Now - lastAssert >= TimeSpan.FromSeconds(60);
    if (!changed && !reassertDue)
    {
        return;
    }

    var succeeded = isActive ? power.KeepAwake(keepDisplayOn) : power.Release();
    lastAssert = DateTimeOffset.Now;
    lastState = state;
    Log($"{(changed ? "State" : "Re-asserted")}: {state}. Windows accepted: {succeeded}");
}

// Returns true when the user wants to exit.
bool HandleKeys()
{
    while (Console.KeyAvailable)
    {
        var key = Console.ReadKey(intercept: true).Key;
        if (key == ConsoleKey.Escape)
        {
            return true;
        }

        if (key == ConsoleKey.Enter)
        {
            session = session.IsOn ? Session.Off : StartTimer();
        }
    }

    return false;
}

static void Log(string message) => Console.WriteLine($"{DateTime.Now:HH:mm:ss}  {message}");
