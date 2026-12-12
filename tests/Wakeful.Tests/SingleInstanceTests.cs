using Wakeful.Platform;

namespace Wakeful.Tests;

public sealed class SingleInstanceTests
{
    private readonly string _name = "WakefulTests-" + Guid.NewGuid();

    [Fact]
    public void OnlyTheFirstCopyIsFirst_UntilItExits()
    {
        using (var first = new SingleInstance(_name))
        using (var second = new SingleInstance(_name))
        {
            Assert.True(first.IsFirst);
            Assert.False(second.IsFirst);
        }

        using var later = new SingleInstance(_name);
        Assert.True(later.IsFirst);
    }

    [Fact]
    public void EveryRequest_ReachesTheFirstCopy()
    {
        using var first = new SingleInstance(_name);
        using var second = new SingleInstance(_name);
        using var received = new SemaphoreSlim(0);
        first.Listen(() => received.Release(), () => { });

        for (var launch = 0; launch < 2; launch++)
        {
            second.AskFirstToShowSettings();
            Assert.True(received.Wait(TimeSpan.FromSeconds(10)));
        }
    }

    [Fact]
    public void RequestSentBeforeListening_IsNotLost()
    {
        using var first = new SingleInstance(_name);
        using var second = new SingleInstance(_name);
        using var received = new SemaphoreSlim(0);

        second.AskFirstToShowSettings();
        first.Listen(() => received.Release(), () => { });

        Assert.True(received.Wait(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void InstallerExitRequest_ReachesOnlyTheExitCallback()
    {
        using var first = new SingleInstance(_name);
        using var exitRequested = new ManualResetEventSlim();
        var showRequested = false;
        first.Listen(() => showRequested = true, exitRequested.Set);

        // The installer opens the event by this exact name.
        using var installerEvent = EventWaitHandle.OpenExisting(@"Local\" + _name + ".Exit");
        installerEvent.Set();

        Assert.True(exitRequested.Wait(TimeSpan.FromSeconds(10)));
        Assert.False(showRequested);
    }
}
