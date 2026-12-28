// LogThrottleTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;

namespace ilyvion.Laboratory.UnitTests;

public sealed class LogThrottleTests
{
    // In seconds. Starts at 0, where the default value's time of the last message is too.
    private long _now;

    private LogThrottle _throttle;

    /// <returns>How many messages were left out before, or null if this one is left out.</returns>
    private int? Log(ref LogThrottle throttle, float intervalSeconds = 60f) =>
        throttle.ShouldLog(_now * Stopwatch.Frequency, intervalSeconds, out var leftOut)
            ? leftOut
            : null;

    private int? Log(float intervalSeconds = 60f) => Log(ref _throttle, intervalSeconds);

    [Fact]
    public void OnlyTheFirstMessageInAnIntervalIsLogged()
    {
        Assert.Equal(0, Log());
        Assert.Null(Log());
        _now += 59;
        Assert.Null(Log());
    }

    [Fact]
    public void TheNextLoggedMessageHasTheNumberOfThoseLeftOut()
    {
        _ = Log();
        _ = Log();
        _ = Log();
        _now += 60;

        Assert.Equal(2, Log());

        _ = Log();
        _now += 60;

        Assert.Equal(1, Log());

        _now += 60;

        Assert.Equal(0, Log());
    }

    [Fact]
    public void AMessageThatIsLeftOutDoesNotStartTheIntervalAgain()
    {
        _ = Log();
        _now += 40;
        _ = Log();
        _now += 20;

        Assert.Equal(1, Log());
    }

    [Fact]
    public void TheIntervalStartsAgainWithEachLoggedMessage()
    {
        _ = Log();
        _now += 90;
        _ = Log();
        _now += 40;

        Assert.Null(Log());
    }

    [Fact]
    public void ThrottlesDoNotAffectEachOther()
    {
        LogThrottle other = default;
        _ = Log();
        _ = Log();

        Assert.Equal(0, Log(ref other));
        _now += 60;
        Assert.Equal(0, Log(ref other));
        Assert.Equal(1, Log());
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void WithoutAnIntervalEveryMessageIsLogged(float intervalSeconds)
    {
        Assert.Equal(0, Log(intervalSeconds));
        Assert.Equal(0, Log(intervalSeconds));
    }
}
