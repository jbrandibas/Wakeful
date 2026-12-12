namespace Wakeful.Platform;

/// <summary>
/// Makes sure only one copy of Wakeful runs per signed-in user. Windows lets processes share
/// named objects: a mutex shows that a copy is running, and an event asks it to show settings.
/// Windows removes both when the last process using them ends, even after a crash.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private readonly EventWaitHandle _showRequest;
    private readonly Mutex _mutex;
    private RegisteredWaitHandle? _listener;

    public SingleInstance(string name)
    {
        // "Local\" limits the names to this sign-in session, so other users get their own copy.
        _showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + name + ".Show");
        _mutex = new Mutex(initiallyOwned: false, @"Local\" + name, out var createdNew);
        IsFirst = createdNew;
    }

    public bool IsFirst { get; }

    /// <summary>Second copy: asks the running one to show its settings window.</summary>
    public void AskFirstToShowSettings()
    {
        // Windows only lets the program the user just started take the foreground.
        // This passes that right on, so the running copy can bring its window to the front.
        NativeMethods.AllowSetForegroundWindow(NativeMethods.AnyProcess);
        _showRequest.Set();
    }

    /// <summary>First copy: calls back, on a background thread, each time another copy asks.</summary>
    public void Listen(Action onShowRequested) =>
        _listener = ThreadPool.RegisterWaitForSingleObject(
            _showRequest,
            (_, _) => onShowRequested(),
            state: null,
            Timeout.Infinite,
            executeOnlyOnce: false);

    public void Dispose()
    {
        _listener?.Unregister(null);
        _mutex.Dispose();
        _showRequest.Dispose();
    }
}
