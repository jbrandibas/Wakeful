using Wakeful.Settings;

namespace Wakeful.Input;

/// <summary>The keyboard and mouse features Wakeful needs from Windows.</summary>
public interface IInputService
{
    /// <summary>Time since the last keyboard or mouse input, or null if Windows can't say.</summary>
    TimeSpan? ReadIdleTime();

    /// <summary>Sends one harmless key press or mouse nudge. False if Windows refused it.</summary>
    bool Send(ActivityMethod method);
}
