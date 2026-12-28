// ThrottleTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;

namespace ilyvion.Laboratory.UnitTests;

public sealed class ThrottleTests : IDisposable
{
    // In seconds. Starts at 0, where the default value's time is too.
    private double _now;
    private RealTimeThrottle _realTime;

    private int _tick;
    private object? _game = new();
    private TickThrottle _ticks;

    public ThrottleTests()
    {
        CacheClock.CurrentTick = () => _tick;
        CacheClock.CurrentGame = () => _game;
    }

    public void Dispose()
    {
        CacheClock.ResetCurrentTick();
        CacheClock.ResetCurrentGame();
    }

    private bool RealTime(float seconds = 0.25f) =>
        _realTime.TryRun((long)(_now * Stopwatch.Frequency), seconds);

    private bool Ticks(int ticks = 60) => TickThrottle.Every(ref _ticks, ticks);

    [Fact]
    public void RealTimeReturnsTrueOncePerInterval()
    {
        Assert.True(RealTime());
        Assert.False(RealTime());
        _now = 0.125;
        Assert.False(RealTime());
        _now = 0.25;
        Assert.True(RealTime());
        Assert.False(RealTime());
        _now = 0.375;
        Assert.False(RealTime());
    }

    [Fact]
    public void RealTimeStartsAgainWithTheDefaultValue()
    {
        Assert.True(RealTime());
        _realTime = default;
        Assert.True(RealTime());
        Assert.False(RealTime());
    }

    [Fact]
    public void RealTimeUsesTheRealClock()
    {
        RealTimeThrottle throttle = default;

        Assert.True(RealTimeThrottle.Every(ref throttle, 3600f));
        Assert.False(RealTimeThrottle.Every(ref throttle, 3600f));
        Assert.True(RealTimeThrottle.Every(ref throttle, 0f));
    }

    [Fact]
    public void TicksReturnTrueOncePerInterval()
    {
        Assert.True(Ticks());
        Assert.False(Ticks());
        _tick = 59;
        Assert.False(Ticks());
        _tick = 60;
        Assert.True(Ticks());
        _tick = 119;
        Assert.False(Ticks());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void WithoutAnIntervalItIsAlwaysTrue(int interval)
    {
        Assert.True(Ticks(interval));
        Assert.True(Ticks(interval));
        Assert.True(RealTime(interval));
        Assert.True(RealTime(interval));
    }

    // The other game can be at an earlier tick, which would otherwise take long to catch up.
    [Fact]
    public void TicksStartAgainInAnotherGame()
    {
        _tick = 100_000;
        Assert.True(Ticks());

        _game = new();
        _tick = 5;

        Assert.True(Ticks());
        Assert.False(Ticks());
    }

    [Fact]
    public void TicksThrowWithoutAGame()
    {
        _game = null;

        _ = Assert.Throws<InvalidOperationException>(() => Ticks());
    }
}
