using Wakeful.Input;
using Wakeful.Settings;

namespace Wakeful.Tests;

public sealed class ActivitySimulatorTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
    private static readonly AppSettings EveryMinute = new() { ActivityIntervalSeconds = 60 };

    private readonly FakeInput _input = new();
    private readonly List<string> _log = [];
    private readonly ActivitySimulator _simulator;

    public ActivitySimulatorTests() => _simulator = new ActivitySimulator(_input, _log.Add);

    [Theory]
    [InlineData(0, false)]
    [InlineData(59, false)]
    [InlineData(60, true)]
    [InlineData(500, true)]
    public void Sends_OnlyAfterAFullIdleInterval(int idleSeconds, bool sends)
    {
        _input.IdleTime = TimeSpan.FromSeconds(idleSeconds);
        Assert.Equal(sends, _simulator.Update(Start, EveryMinute));
    }

    [Fact]
    public void UnknownIdleTime_SendsNothing()
    {
        _input.IdleTime = null;
        Assert.False(_simulator.Update(Start, EveryMinute));
        Assert.Empty(_input.Sent);
    }

    [Theory]
    [InlineData(ActivityMethod.F15Key)]
    [InlineData(ActivityMethod.MouseNudge)]
    public void Sends_TheChosenMethod(ActivityMethod method)
    {
        _simulator.Update(Start, EveryMinute with { ActivityMethod = method });
        Assert.Equal([method], _input.Sent);
    }

    [Fact]
    public void RefusedInput_RetriesOncePerIntervalAndLogsOnce()
    {
        _input.Accepts = false;

        // Idle time keeps growing, because refused input doesn't reset it.
        for (var second = 0; second < 180; second++)
        {
            _simulator.Update(Start.AddSeconds(second), EveryMinute);
        }

        Assert.Equal(3, _input.Sent.Count);
        Assert.Single(_log);
    }

    [Fact]
    public void FailureAfterASuccess_IsLoggedAgain()
    {
        _input.Accepts = false;
        _simulator.Update(Start, EveryMinute);
        _input.Accepts = true;
        _simulator.Update(Start.AddMinutes(1), EveryMinute);
        _input.Accepts = false;
        _simulator.Update(Start.AddMinutes(2), EveryMinute);

        Assert.Equal(2, _log.Count);
    }
}

/// <summary>Records what would have been sent, without touching the real keyboard or mouse.</summary>
internal sealed class FakeInput : IInputService
{
    public TimeSpan? IdleTime { get; set; } = TimeSpan.FromHours(1);
    public bool Accepts { get; set; } = true;
    public List<ActivityMethod> Sent { get; } = [];

    public TimeSpan? ReadIdleTime() => IdleTime;

    public bool Send(ActivityMethod method)
    {
        Sent.Add(method);
        return Accepts;
    }
}
