// ProfilerMeterTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Diagnostics;

namespace ilyvion.Laboratory.UnitTests;

// In the collection of the other tests that use static state, through the base class.
public sealed class ProfilerMeterTests : CoroutineTestBase
{
    private static readonly Assembly Own = typeof(ProfilerMeterTests).Assembly;
    private static readonly Assembly Other = typeof(ProfilerMeter).Assembly;

    private double _milliseconds;
    private readonly ProfilerMeter _meter;

    public ProfilerMeterTests()
    {
        _meter = new ProfilerMeter(() =>
            (long)Math.Round(_milliseconds * Stopwatch.Frequency / 1000d)
        );
        _meter.AddFrame();
    }

    protected override void Dispose(bool disposing)
    {
        _meter.Stop();
        base.Dispose(disposing);
    }

    private void Run(
        string label,
        double milliseconds,
        Action? inside = null,
        Assembly? owner = null
    )
    {
        using var _ = _meter.Begin(owner ?? Own, label);
        _milliseconds += milliseconds;
        inside?.Invoke();
    }

    private void AssertTimes(string label, int calls, double perCall, double perFrame)
    {
        var code = Assert.Single(_meter.GetTimes(), code => code.Label == label);
        Assert.Equal(calls, code.Calls);
        Assert.Equal(perCall, code.MillisecondsPerCall, precision: 3);
        Assert.Equal(perFrame, code.MillisecondsPerFrame, precision: 3);
    }

    [Fact]
    public void ScopesWithTheSameLabelAreAveragedTogether()
    {
        Run("a", 1);
        Run("a", 3);
        Run("b", 5);
        _meter.AddFrame();

        AssertTimes("a", calls: 2, perCall: 2, perFrame: 2);
        AssertTimes("b", calls: 1, perCall: 5, perFrame: 2.5);
        Assert.Equal(4.5, _meter.GetMillisecondsPerFrame(Own), precision: 3);
    }

    [Fact]
    public void TimeInNestedScopesCountsForBothLabelsButOnceForTheMod()
    {
        Run("outer", 1, () => Run("inner", 2));

        AssertTimes("outer", calls: 1, perCall: 3, perFrame: 3);
        AssertTimes("inner", calls: 1, perCall: 2, perFrame: 2);
        Assert.Equal(3, _meter.GetMillisecondsPerFrame(Own), precision: 3);
    }

    [Fact]
    public void ALabelInsideItselfCountsItsTimeOnce()
    {
        Run("recursive", 1, () => Run("between", 1, () => Run("recursive", 2)));

        AssertTimes("recursive", calls: 2, perCall: 2, perFrame: 4);
    }

    private void AssertLongest(string label, double milliseconds) =>
        Assert.Equal(
            milliseconds,
            Assert.Single(_meter.GetTimes(), code => code.Label == label).LongestMilliseconds,
            precision: 3
        );

    [Fact]
    public void TheLongestRunIsKeptForEachLabel()
    {
        Run("a", 1);
        Run("a", 30);
        Run("a", 2);
        Run("b", 5);
        _meter.AddFrame();

        AssertLongest("a", 30);
        AssertLongest("b", 5);
    }

    [Fact]
    public void TheLongestRunOfALabelInsideItselfIsTheOutermostOne()
    {
        Run("recursive", 1, () => Run("recursive", 2, () => Run("recursive", 4)));
        Run("recursive", 5);

        AssertLongest("recursive", 7);
    }

    [Fact]
    public void TheSameLabelInTwoModsIsMeasuredSeparately()
    {
        Run("same", 1, () => Run("same", 2, owner: Other));

        Assert.Equal(
            [(Own, 3d), (Other, 2d)],
            _meter.GetTimes().Select(code => (code.Owner, Math.Round(code.MillisecondsPerCall, 3)))
        );
        Assert.Equal(3, _meter.GetMillisecondsPerFrame(Own), precision: 3);
        Assert.Equal(2, _meter.GetMillisecondsPerFrame(Other), precision: 3);
    }

    [Fact]
    public void AScopeThatEndsWithAnExceptionIsMeasured()
    {
        _ = Assert.Throws<InvalidOperationException>(() =>
            Run("throws", 1, () => throw new InvalidOperationException("expected"))
        );
        Run("throws", 3);

        AssertTimes("throws", calls: 2, perCall: 2, perFrame: 4);
    }

    [Fact]
    public void AScopeThatIsStillOpenIsNotListed() =>
        Run("open", 1, () => Assert.Empty(_meter.GetTimes()));

    [Fact]
    public void ScopesOnOtherThreadsAreIgnored()
    {
        Run(
            "main",
            1,
            () =>
            {
                var thread = new Thread(() => Run("other", 2));
                thread.Start();
                thread.Join();
            }
        );

        Assert.Equal(["main"], _meter.GetTimes().Select(code => code.Label));
        Assert.Same(_meter, ProfilerMeter.Current);
    }

    private void RunOnAnotherThread(string label, Assembly owner)
    {
        var thread = new Thread(() => _meter.Begin(owner, label).Dispose());
        thread.Start();
        thread.Join();
    }

    [Fact]
    public void TheLabelsOfScopesOnOtherThreadsAreKeptOnceForEachMod()
    {
        Run("main", 1);
        RunOnAnotherThread("other", Own);
        RunOnAnotherThread("other", Own);
        RunOnAnotherThread("other", Other);

        var labels = _meter.GetOtherThreadLabels();

        Assert.Equal(2, labels.Count);
        Assert.Contains(new ProfiledLabel(Own, "other"), labels);
        Assert.Contains(new ProfiledLabel(Other, "other"), labels);
    }

    [Fact]
    public void AScopeThatIsNeverDisposedIsReportedEvenIfItsLabelRunsAgain()
    {
        _ = _meter.Begin(Own, "forgotten");
        Run("disposed", 1);
        Assert.Empty(_meter.GetUndisposedLabels());

        for (var i = 0; i < 3; i++)
        {
            _meter.AddFrame();
            Run("forgotten", 1);
            Run("disposed", 1);
        }

        Assert.Equal([new ProfiledLabel(Own, "forgotten")], _meter.GetUndisposedLabels());
    }

    [Fact]
    public void TimesGoOnAfterAScopeThatIsNeverDisposed()
    {
        _ = _meter.Begin(Own, "forgotten");
        _meter.AddFrame();
        _meter.AddFrame();

        Run("forgotten", 1, () => Run("disposed", 2));
        _meter.AddFrame();

        AssertTimes("forgotten", calls: 1, perCall: 3, perFrame: 0.75);
        AssertTimes("disposed", calls: 1, perCall: 2, perFrame: 0.5);
        Assert.Equal(0.75, _meter.GetMillisecondsPerFrame(Own), precision: 3);
    }

    // As with a missing 'using' in code that runs all the time.
    [Fact]
    public void TimesGoOnWhileAScopeIsForgottenInEveryFrame()
    {
        for (var i = 0; i < 4; i++)
        {
            _ = _meter.Begin(Own, "forgotten");
            Run("disposed", 1, () => _ = _meter.Begin(Own, "forgotten inside"));
            Run("forgotten", 2);
            _meter.AddFrame();
        }

        AssertTimes("disposed", calls: 4, perCall: 1, perFrame: 0.8);
        AssertTimes("forgotten", calls: 4, perCall: 2, perFrame: 1.6);
        Assert.Equal(2.4, _meter.GetMillisecondsPerFrame(Own), precision: 3);
        Assert.Equal(
            [new ProfiledLabel(Own, "forgotten"), new ProfiledLabel(Own, "forgotten inside")],
            _meter.GetUndisposedLabels()
        );
    }

    [Fact]
    public void AScopeThatIsDisposedAfterItWasGivenUpDoesNotCount()
    {
        var late = _meter.Begin(Own, "late");
        _meter.AddFrame();
        _meter.AddFrame();
        _milliseconds += 50;
        late.Dispose();
        Assert.Empty(_meter.GetTimes());

        Run("late", 1, () => Run("late", 2));
        _meter.AddFrame();

        AssertTimes("late", calls: 2, perCall: 1.5, perFrame: 0.75);
        AssertLongest("late", 3);
        Assert.Equal(0.75, _meter.GetMillisecondsPerFrame(Own), precision: 3);
    }

    [Fact]
    public void AScopeThatIsOpenWhileAnotherIsGivenUpIsStillMeasured()
    {
        _ = _meter.Begin(Own, "same");
        _meter.AddFrame();

        Run("same", 1, _meter.AddFrame);

        Assert.Equal([new ProfiledLabel(Own, "same")], _meter.GetUndisposedLabels());
        AssertTimes("same", calls: 1, perCall: 1, perFrame: 0.333);
        Assert.Equal(0.333, _meter.GetMillisecondsPerFrame(Own), precision: 3);
    }

    [Fact]
    public void ScopesThatEndInTheOrderTheyBeganAreBothMeasured()
    {
        var first = _meter.Begin(Own, "first");
        _milliseconds += 1;
        var second = _meter.Begin(Own, "second");
        _milliseconds += 2;
        first.Dispose();
        _milliseconds += 4;
        second.Dispose();

        AssertTimes("first", calls: 1, perCall: 3, perFrame: 3);
        AssertTimes("second", calls: 1, perCall: 6, perFrame: 6);
        _meter.AddFrame();
        _meter.AddFrame();
        Assert.Empty(_meter.GetUndisposedLabels());
    }

    // Such as one around the code that draws the window.
    [Fact]
    public void AScopeThatIsOpenWhenAskedInEveryFrameIsNotReportedAsUndisposed()
    {
        for (var i = 0; i < 5; i++)
        {
            Run(
                "around the window",
                1,
                () =>
                {
                    _meter.AddFrame();
                    Assert.Empty(_meter.GetUndisposedLabels());
                }
            );
        }
    }

    // The game can throw the window away without closing it.
    [Fact]
    public void TheMeasuringEndsWhenNoMoreFramesAreAdded()
    {
        _milliseconds = ProfilerMeter.Timeout * 1000d;
        Run("in time", 1);
        Assert.Same(_meter, ProfilerMeter.Current);

        Run("too late", 1);
        Assert.Null(ProfilerMeter.Current);
        Assert.Equal(["in time"], _meter.GetTimes().Select(code => code.Label));
    }

    [Fact]
    public void AScopeThatStartsTooLateDoesNotCountAsOpen()
    {
        _milliseconds = (ProfilerMeter.Timeout * 1000d) + 1;
        Run("late", 1);
        _meter.AddFrame();
        Run("late", 2);

        // The time is only added once no scope is open.
        AssertTimes("late", calls: 1, perCall: 2, perFrame: 1);
        Assert.Equal(1, _meter.GetMillisecondsPerFrame(Own), precision: 3);
    }

    // Reading the time takes a large part of a scope's cost, which is in the time of outer scopes.
    [Fact]
    public void AScopeReadsTheTimeOnlyWhenItStartsAndEnds()
    {
        var readings = 0;
        var meter = new ProfilerMeter(() => readings++);
        meter.AddFrame();
        readings = 0;

        meter.Begin(Own, "a").Dispose();

        meter.Stop();
        Assert.Equal(2, readings);
    }

    [Fact]
    public void StoppingAMeterLeavesTheOneThatTookOverRunning()
    {
        new ProfilerMeter(() => 0).Stop();
        Assert.Same(_meter, ProfilerMeter.Current);

        _meter.Stop();
        Assert.Null(ProfilerMeter.Current);
    }

    [Fact]
    public void AScopeWithoutAMeterMeasuresNothing()
    {
        ProfilerScope scope = default;
        scope.Dispose();

        Assert.Empty(_meter.GetTimes());
    }
}
