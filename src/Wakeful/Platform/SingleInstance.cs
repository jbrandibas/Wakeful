namespace Wakeful.Platform;

/// <summary>
/// Makes sure only one copy of Wakeful runs per signed-in user. Windows lets processes share
/// named objects: a mutex shows that a copy is running, one event asks it to show settings, and
/// another asks it to exit. The installer uses the exit event (see installer/wakeful.iss).
/// Windows removes them all when the last process using them ends, even after a crash.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private readonly EventWaitHandle _showRequest;
    private readonly EventWaitHandle _exitRequest;
    private readonly Mutex _mutex;
    private readonly List<RegisteredWaitHandle> _listeners = [];

    public SingleInstance(string name)
    {
        // "Local\" limits the names to this sign-in session, so other users get their own copy.
        _showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + name + ".Show");
        _exitRequest = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + name + ".Exit");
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

    /// <summary>First copy: calls back, on a background thread, for each request.</summary>
    public void Listen(Action onShowRequested, Action onExitRequested)
    {
        ListenFor(_showRequest, onShowRequested);
        ListenFor(_exitRequest, onExitRequested);
    }

    public void Dispose()
    {
        foreach (var listener in _listeners)
        {
            listener.Unregister(null);
        }

        _mutex.Dispose();
        _showRequest.Dispose();
        _exitRequest.Dispose();
    }

    private void ListenFor(EventWaitHandle request, Action callback) =>
        _listeners.Add(ThreadPool.RegisterWaitForSingleObject(
            request,
            (_, _) => callback(),
            state: null,
            Timeout.Infinite,
            executeOnlyOnce: false));
}
