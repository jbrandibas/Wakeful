using Wakeful.Scheduling;

namespace Wakeful.Power;

/// <summary>
/// The power features Wakeful needs from Windows. Call KeepAwake and Release from the same
/// long-lived thread, because Windows tracks the request per thread.
/// </summary>
public interface IPowerService
{
    /// <summary>Prevents sleep, and optionally keeps the screen on. False if Windows refused.</summary>
    bool KeepAwake(bool keepDisplayOn);

    /// <summary>Lets the PC sleep normally again. False if Windows refused.</summary>
    bool Release();

    /// <summary>Reads the current battery state.</summary>
    BatteryStatus ReadBattery();
}
