using Wakeful.Platform;
using Wakeful.Scheduling;
using ExecutionState = Wakeful.Platform.NativeMethods.ExecutionState;

namespace Wakeful.Power;

/// <summary>Talks to the real Windows power functions.</summary>
public sealed class PowerService : IPowerService
{
    private const byte OnBattery = 0;
    private const byte UnknownPercent = 255;

    public bool KeepAwake(bool keepDisplayOn)
    {
        var flags = ExecutionState.Continuous | ExecutionState.SystemRequired;
        if (keepDisplayOn)
        {
            flags |= ExecutionState.DisplayRequired;
        }

        return SetState(flags);
    }

    // ES_CONTINUOUS alone clears the earlier system and display requests.
    public bool Release() => SetState(ExecutionState.Continuous);

    public BatteryStatus ReadBattery()
    {
        if (!NativeMethods.GetSystemPowerStatus(out var status))
        {
            return BatteryStatus.Unknown;
        }

        int? percent = status.BatteryLifePercent == UnknownPercent ? null : status.BatteryLifePercent;
        return new BatteryStatus(status.AcLineStatus == OnBattery, percent);
    }

    private static bool SetState(ExecutionState flags) =>
        NativeMethods.SetThreadExecutionState(flags) != ExecutionState.Failed;
}
