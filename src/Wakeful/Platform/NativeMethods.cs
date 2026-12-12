using System.Runtime.InteropServices;

namespace Wakeful.Platform;

/// <summary>Every direct call into Windows lives here, so there is one place to look.</summary>
internal static partial class NativeMethods
{
    /// <summary>Flags for <see cref="SetThreadExecutionState"/>.</summary>
    [Flags]
    internal enum ExecutionState : uint
    {
        /// <summary>Not a real flag. Windows returns 0 when the call fails.</summary>
        Failed = 0,

        /// <summary>ES_SYSTEM_REQUIRED: don't let the PC go to sleep from inactivity.</summary>
        SystemRequired = 0x00000001,

        /// <summary>ES_DISPLAY_REQUIRED: don't let the screen turn off from inactivity.</summary>
        DisplayRequired = 0x00000002,

        /// <summary>
        /// ES_CONTINUOUS: keep the other flags in force until the next call that uses it.
        /// Without it, a call only restarts the idle countdown once. On its own, it clears
        /// the other flags, which is how a request is released.
        /// </summary>
        Continuous = 0x80000000,
    }

    /// <summary>
    /// Tells Windows what the calling thread needs. Windows tracks this per thread and drops
    /// it when the thread ends. Returns the thread's previous flags, or 0 on failure.
    /// </summary>
    [LibraryImport("kernel32.dll")]
    internal static partial ExecutionState SetThreadExecutionState(ExecutionState flags);

    /// <summary>SYSTEM_POWER_STATUS. Field order and sizes must match Windows exactly.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct SystemPowerStatus
    {
        /// <summary>0 = on battery, 1 = plugged in, 255 = unknown.</summary>
        internal byte AcLineStatus;

        /// <summary>Charge level flags. 128 = the PC has no battery.</summary>
        internal byte BatteryFlag;

        /// <summary>Charge from 0 to 100, or 255 = unknown.</summary>
        internal byte BatteryLifePercent;

        /// <summary>1 = battery saver is on.</summary>
        internal byte SystemStatusFlag;

        /// <summary>Estimated seconds left, or -1 = unknown.</summary>
        internal int BatteryLifeTime;

        /// <summary>Estimated seconds on a full charge, or -1 = unknown.</summary>
        internal int BatteryFullLifeTime;
    }

    /// <summary>Reads whether the PC is plugged in and how charged it is. False on failure.</summary>
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)] // Windows BOOL is 4 bytes; a C# bool is 1.
    internal static partial bool GetSystemPowerStatus(out SystemPowerStatus status);

    /// <summary>ASFW_ANY: allow any process, instead of one process id.</summary>
    internal const int AnyProcess = -1;

    /// <summary>
    /// Lets another process bring its window to the front. Only works while the caller has
    /// that right itself, as a program the user has just started does. False on failure.
    /// </summary>
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool AllowSetForegroundWindow(int processId);

    /// <summary>LASTINPUTINFO. Size must be filled in before the call.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct LastInputInfo
    {
        internal uint Size;

        /// <summary>When the last input happened, in milliseconds since Windows started.</summary>
        internal uint Time;
    }

    /// <summary>Reads when this user last touched the keyboard or mouse. False on failure.</summary>
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetLastInputInfo(ref LastInputInfo info);

    /// <summary>
    /// VK_F15: a key that real keyboards no longer have, so almost no program reacts to it,
    /// but Windows still counts it as activity.
    /// </summary>
    internal const ushort VirtualKeyF15 = 0x7E;

    /// <summary>Says which part of <see cref="InputData"/> is filled in.</summary>
    internal enum InputType : uint
    {
        Mouse = 0,
        Keyboard = 1,
    }

    internal enum KeyEventFlags : uint
    {
        KeyDown = 0,

        /// <summary>KEYEVENTF_KEYUP: the key is being released.</summary>
        KeyUp = 2,
    }

    internal enum MouseEventFlags : uint
    {
        /// <summary>MOUSEEVENTF_MOVE: move by X and Y, relative to the current position.</summary>
        Move = 1,
    }

    /// <summary>INPUT: one key or mouse event.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct InputEvent
    {
        internal InputType Type;
        internal InputData Data;
    }

    /// <summary>A C union: both fields share the same memory, so only one is used at a time.</summary>
    [StructLayout(LayoutKind.Explicit)]
    internal struct InputData
    {
        [FieldOffset(0)]
        internal MouseInput Mouse;

        [FieldOffset(0)]
        internal KeyboardInput Keyboard;
    }

    /// <summary>MOUSEINPUT. Unused fields stay 0 but must exist so the size is right.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct MouseInput
    {
        internal int X;
        internal int Y;
        internal uint MouseData;
        internal MouseEventFlags Flags;
        internal uint Time;
        internal nuint ExtraInfo;
    }

    /// <summary>KEYBDINPUT.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct KeyboardInput
    {
        internal ushort VirtualKey;
        internal ushort ScanCode;
        internal KeyEventFlags Flags;
        internal uint Time;
        internal nuint ExtraInfo;
    }

    /// <summary>
    /// Adds events to the keyboard and mouse input stream. Returns how many were accepted; fewer
    /// than asked means they were blocked. Windows also ignores them without saying so when the
    /// window in front runs as administrator (this protection is called UIPI).
    /// </summary>
    [LibraryImport("user32.dll")]
    internal static partial uint SendInput(uint count, ReadOnlySpan<InputEvent> events, int eventSize);
}
