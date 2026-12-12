namespace Wakeful.Scheduling;

/// <summary>Battery facts the scheduler needs. A null percent means Windows doesn't know.</summary>
public readonly record struct BatteryStatus(bool IsOnBattery, int? ChargePercent)
{
    /// <summary>Used when Windows can't say. It never causes a pause.</summary>
    public static BatteryStatus Unknown => new(IsOnBattery: false, ChargePercent: null);
}
