using Wakeful.Settings;

namespace Wakeful.Harness;

/// <summary>Command-line choices for the harness.</summary>
internal sealed record HarnessOptions(
    KeepAwakeMode Mode, ActivityMethod Method, int Seconds, int? FakeBatteryPercent)
{
    public const string Usage = """
        Usage: Wakeful.Harness [--mode system|display|f15|mouse] [--seconds N] [--fake-battery PERCENT]

          --mode          system  = prevent sleep only
                          display = also keep the screen on (default)
                          f15, mouse = also send that input after 30 idle seconds
          --seconds       how long the timer runs (default 120)
          --fake-battery  pretend to be on battery at this charge, with the 20% rule on
        """;

    /// <summary>Returns null if the arguments make no sense.</summary>
    public static HarnessOptions? Parse(string[] args)
    {
        var options = new HarnessOptions(
            KeepAwakeMode.SystemAndDisplay, ActivityMethod.F15Key, Seconds: 120, FakeBatteryPercent: null);

        // Arguments come in pairs: a name, then its value.
        for (var i = 0; i < args.Length; i += 2)
        {
            var value = i + 1 < args.Length ? args[i + 1] : "";
            var isNumber = int.TryParse(value, out var number);

            switch (args[i])
            {
                case "--mode" when value == "system":
                    options = options with { Mode = KeepAwakeMode.SystemOnly };
                    break;
                case "--mode" when value == "display":
                    options = options with { Mode = KeepAwakeMode.SystemAndDisplay };
                    break;
                case "--mode" when value == "f15":
                    options = options with { Mode = KeepAwakeMode.SimulateActivity };
                    break;
                case "--mode" when value == "mouse":
                    options = options with
                    {
                        Mode = KeepAwakeMode.SimulateActivity,
                        Method = ActivityMethod.MouseNudge,
                    };
                    break;
                case "--seconds" when isNumber && number > 0:
                    options = options with { Seconds = number };
                    break;
                case "--fake-battery" when isNumber && number is >= 0 and <= 100:
                    options = options with { FakeBatteryPercent = number };
                    break;
                default:
                    return null;
            }
        }

        return options;
    }
}
