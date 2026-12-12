using System.Runtime.CompilerServices;
using Wakeful.Platform;
using Wakeful.Settings;
using static Wakeful.Platform.NativeMethods;

namespace Wakeful.Input;

/// <summary>Talks to the real Windows input functions.</summary>
public sealed class InputService : IInputService
{
    public TimeSpan? ReadIdleTime()
    {
        var info = new LastInputInfo { Size = (uint)Unsafe.SizeOf<LastInputInfo>() };
        if (!GetLastInputInfo(ref info))
        {
            return null;
        }

        // Both values count milliseconds since Windows started and wrap to 0 about every 49.7
        // days. Unsigned subtraction still gives the right answer across that wrap.
        var now = unchecked((uint)Environment.TickCount);
        return TimeSpan.FromMilliseconds(unchecked(now - info.Time));
    }

    public bool Send(ActivityMethod method)
    {
        // Both halves go in one call, so no real input can land between them.
        Span<InputEvent> events = method == ActivityMethod.MouseNudge
            ? [MouseMove(1), MouseMove(-1)]
            : [F15(KeyEventFlags.KeyDown), F15(KeyEventFlags.KeyUp)];

        var accepted = SendInput((uint)events.Length, events, Unsafe.SizeOf<InputEvent>());
        return accepted == events.Length;
    }

    private static InputEvent F15(KeyEventFlags flags) => new()
    {
        Type = InputType.Keyboard,
        Data = new InputData { Keyboard = new KeyboardInput { VirtualKey = VirtualKeyF15, Flags = flags } },
    };

    private static InputEvent MouseMove(int pixels) => new()
    {
        Type = InputType.Mouse,
        Data = new InputData { Mouse = new MouseInput { X = pixels, Flags = MouseEventFlags.Move } },
    };
}
