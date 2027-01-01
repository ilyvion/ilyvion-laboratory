// TickCallbacksTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class TickCallbacksTests : CoroutineTestBase
{
    private readonly DiagnosticsRegistry _original = DiagnosticsRegistry.Current;
    private readonly DiagnosticsRegistry _registry = new();

    // The game's tick, which goes up before the coroutines run, as in the game.
    private int _tick = 1000;

    public TickCallbacksTests()
    {
        DiagnosticsRegistry.Current = _registry;
        CacheClock.CurrentTick = () => _tick;
        // The default needs the game.
        InvolvedPatches.NameOfMod = _ => null;
    }

    protected override void Dispose(bool disposing)
    {
        DiagnosticsRegistry.Current = _original;
        InvolvedPatches.ResetNameOfMod();
        base.Dispose(disposing);
    }

    private void Tick(CoroutineScheduler scheduler, int times = 1)
    {
        for (var i = 0; i < times; i++)
        {
            _tick++;
            scheduler.Tick();
        }
    }

    private static void UpdatePaused(CoroutineScheduler scheduler, int times)
    {
        for (var i = 0; i < times; i++)
        {
            scheduler.Update(isGamePaused: true, CoroutineScheduler.PausedStepInterval);
        }
    }

    private static CoroutineHandle RunAfter(
        int ticks,
        Action callback,
        Func<bool>? isOwnerGone = null,
        Action<Exception>? failedCallback = null,
        bool runWhileGamePaused = false
    ) =>
        CoroutineScheduler.RunAfter(
            ticks,
            callback,
            isOwnerGone,
            failedCallback,
            runWhileGamePaused
        );

    private static void RunEvery(
        int interval,
        Action callback,
        Func<bool>? isOwnerGone = null,
        Func<Exception, FailureResponse>? failedCallback = null
    ) => CoroutineScheduler.RunEvery(interval, callback, isOwnerGone, failedCallback);

    private static void Throw() => throw new InvalidOperationException("Expected");

    /// <summary>Remembers the ticks it was called on.</summary>
    private sealed class Recorder(TickCallbacksTests test)
    {
        public List<int> Ticks { get; } = [];

        public void Call() => Ticks.Add(test._tick);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public void ADelayedCallbackRunsOnceAfterThatManyTicks(int ticks) =>
        WithScheduler(scheduler =>
        {
            Recorder recorder = new(this);
            var handle = RunAfter(ticks, recorder.Call);

            Tick(scheduler, 20);

            Assert.Equal([1000 + ticks], recorder.Ticks);
            Assert.True(handle.IsCompleted);
            Assert.Empty(CoroutineScheduler.GetCoroutineSnapshots());
        });

    // A thing's tick comes before the coroutines in the same game tick.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public void ADelayFromEarlierInATickDoesNotCountThatTick(int ticks) =>
        WithScheduler(scheduler =>
        {
            Recorder recorder = new(this);
            _tick++;
            _ = RunAfter(ticks, recorder.Call);
            scheduler.Tick();

            Tick(scheduler, 20);

            Assert.Equal([1001 + ticks], recorder.Ticks);
        });

    [Fact]
    public void ADelayFromACoroutineOrAnotherCallbackDoesNotCountThatTick() =>
        WithScheduler(scheduler =>
        {
            Recorder first = new(this);
            Recorder second = new(this);
            Coroutine Starts()
            {
                _ = RunAfter(
                    1,
                    () =>
                    {
                        first.Call();
                        _ = RunAfter(1, second.Call);
                    }
                );
                yield break;
            }
            _ = CoroutineScheduler.StartCoroutine(Starts());

            Tick(scheduler, 10);

            Assert.Equal([1002], first.Ticks);
            Assert.Equal([1003], second.Ticks);
        });

    [Fact]
    public void ADelayedCallbackWaitsWhileTheGameIsPausedUnlessItOptedIn() =>
        WithScheduler(scheduler =>
        {
            Recorder normal = new(this);
            Recorder optedIn = new(this);
            _ = RunAfter(2, normal.Call);
            _ = RunAfter(2, optedIn.Call, runWhileGamePaused: true);

            UpdatePaused(scheduler, 5);
            Assert.Empty(normal.Ticks);
            Assert.Equal([1000], optedIn.Ticks);

            Tick(scheduler, 5);
            Assert.Equal([1002], normal.Ticks);
            _ = Assert.Single(optedIn.Ticks);
        });

    [Fact]
    public void ACancelledDelayedCallbackIsNotCalled() =>
        WithScheduler(scheduler =>
        {
            Recorder recorder = new(this);
            var handle = RunAfter(3, recorder.Call);
            Tick(scheduler);
            handle.Cancel();

            Tick(scheduler, 5);

            Assert.Empty(recorder.Ticks);
        });

    [Fact]
    public void ADelayedCallbackIsNotCalledIfItsOwnerIsGoneByThen() =>
        WithScheduler(scheduler =>
        {
            Recorder recorder = new(this);
            var isGone = false;
            _ = RunAfter(3, recorder.Call, () => isGone);
            Tick(scheduler, 2);
            isGone = true;

            Tick(scheduler, 5);

            Assert.Empty(recorder.Ticks);
        });

    [Fact]
    [WarningsExpected("A delayed call of TickCallbacksTests.* threw an exception:")]
    public void AFailingDelayedCallbackIsReportedForItsModAndDoesNotStopOthers() =>
        WithScheduler(scheduler =>
        {
            Recorder recorder = new(this);
            var handle = RunAfter(1, () => throw new InvalidOperationException("Expected"));
            _ = RunAfter(1, recorder.Call);

            Tick(scheduler);

            Assert.Equal("Expected", handle.Exception?.Message);
            _ = Assert.Single(recorder.Ticks);
            var failure = Assert.Single(_registry.GetEvents());
            Assert.Equal([typeof(TickCallbacksTests).Assembly], failure.Sources);
        });

    // An immediate run goes through its own coroutines as fast as it can, and until they have ended.
    [Fact]
    public void CallbacksStartedInAnImmediateRunStillWaitForTheGamesTicks() =>
        WithScheduler(scheduler =>
        {
            Recorder delayed = new(this);
            Recorder recurring = new(this);
            Coroutine Starts()
            {
                _ = RunAfter(3, delayed.Call);
                RunEvery(2, recurring.Call);
                yield break;
            }

            CoroutineScheduler.RunCoroutineImmediatelyToCompletion(Starts(), out var exceptions);
            Assert.Null(exceptions);
            Assert.Empty(delayed.Ticks);
            Assert.Empty(recurring.Ticks);

            Tick(scheduler, 4);
            Assert.Equal([1003], delayed.Ticks);
            Assert.Equal([1001, 1003], recurring.Ticks);
        });

    [Fact]
    public void ACallbackOutlivesTheCoroutineThatStartedIt() =>
        WithScheduler(scheduler =>
        {
            Recorder delayed = new(this);
            Recorder recurring = new(this);
            Coroutine Starts()
            {
                _ = RunAfter(3, delayed.Call);
                RunEvery(1, recurring.Call);
                yield return new ResumeWhenTrue(() => false);
            }
            var starter = CoroutineScheduler.StartCoroutine(Starts());
            Tick(scheduler);
            starter.Cancel();

            Tick(scheduler, 5);

            _ = Assert.Single(delayed.Ticks);
            Assert.Equal(6, recurring.Ticks.Count);
        });

    [Theory]
    [InlineData(600, 60, 10, 10)]
    [InlineData(10, 60, 0, 1)]
    [InlineData(90, 60, 1, 2)]
    [InlineData(5, 1, 5, 5)]
    public void RecurringCallbacksAreSpreadEvenlyOverTheInterval(
        int count,
        int interval,
        int fewestPerTick,
        int mostPerTick
    ) =>
        WithScheduler(scheduler =>
        {
            Recorder[] recorders = [.. Enumerable.Range(0, count).Select(_ => new Recorder(this))];
            foreach (var recorder in recorders)
            {
                RunEvery(interval, recorder.Call);
            }

            Tick(scheduler, interval * 3);

            for (var tick = 1001; tick <= 1000 + (interval * 3); tick++)
            {
                var calls = recorders.Sum(recorder => recorder.Ticks.Count(t => t == tick));
                Assert.InRange(calls, fewestPerTick, mostPerTick);
            }
            Assert.All(
                recorders,
                recorder =>
                {
                    Assert.Equal(3, recorder.Ticks.Count);
                    Assert.Equal(interval, recorder.Ticks[1] - recorder.Ticks[0]);
                    Assert.Equal(interval, recorder.Ticks[2] - recorder.Ticks[1]);
                }
            );
        });

    [Fact]
    public void OtherCallbacksComingAndGoingDoNotChangeWhenACallbackIsCalled() =>
        WithScheduler(scheduler =>
        {
            Recorder recorder = new(this);
            Recorder[] others = [.. Enumerable.Range(0, 25).Select(_ => new Recorder(this))];
            RunEvery(10, others[0].Call);
            RunEvery(10, recorder.Call);
            foreach (var other in others.Skip(1))
            {
                RunEvery(10, other.Call);
                Tick(scheduler);
            }
            foreach (var other in others)
            {
                Assert.True(CoroutineScheduler.StopRunning(other.Call));
                Tick(scheduler);
            }

            var gaps = recorder.Ticks.Zip(recorder.Ticks.Skip(1), (a, b) => b - a);
            Assert.True(recorder.Ticks.Count >= 4);
            Assert.All(gaps, gap => Assert.Equal(10, gap));
        });

    [Fact]
    public void NewCallbacksFillTheGapsThatStoppedOnesLeave() =>
        WithScheduler(scheduler =>
        {
            Recorder[] recorders = [.. Enumerable.Range(0, 20).Select(_ => new Recorder(this))];
            foreach (var recorder in recorders)
            {
                RunEvery(10, recorder.Call);
            }
            // The callbacks at the same place in both halves share a tick.
            foreach (var recorder in recorders.Where((_, i) => i % 10 < 5))
            {
                _ = CoroutineScheduler.StopRunning(recorder.Call);
            }
            Recorder[] added = [.. Enumerable.Range(0, 10).Select(_ => new Recorder(this))];
            foreach (var recorder in added)
            {
                RunEvery(10, recorder.Call);
            }

            Tick(scheduler, 10);

            var calls = recorders.Concat(added).SelectMany(recorder => recorder.Ticks);
            Assert.All(calls.GroupBy(tick => tick), group => Assert.Equal(2, group.Count()));
        });

    [Fact]
    public void StartingTheSameCallbackAgainDoesNotCallItTwice() =>
        WithScheduler(scheduler =>
        {
            Recorder recorder = new(this);
            RunEvery(5, recorder.Call);
            RunEvery(5, recorder.Call);

            Tick(scheduler, 10);
            Assert.Equal(2, recorder.Ticks.Count);

            recorder.Ticks.Clear();
            RunEvery(2, recorder.Call);
            Tick(scheduler, 10);
            Assert.Equal(5, recorder.Ticks.Count);
        });

    // A thing can despawn and spawn again between two calls.
    [Fact]
    public void StartingTheSameCallbackAgainReplacesItsOwner() =>
        WithScheduler(scheduler =>
        {
            Recorder recorder = new(this);
            RunEvery(5, recorder.Call, () => true);
            RunEvery(5, recorder.Call, () => false);

            Tick(scheduler, 10);

            Assert.Equal(2, recorder.Ticks.Count);
        });

    [Fact]
    public void ARecurringCallbackEndsWhenItsOwnerIsGoneAndCanBeStartedAgain() =>
        WithScheduler(scheduler =>
        {
            Recorder recorder = new(this);
            Recorder other = new(this);
            var isGone = false;
            RunEvery(1, recorder.Call, () => isGone);
            RunEvery(1, other.Call);
            Tick(scheduler, 2);
            isGone = true;
            Tick(scheduler, 2);
            isGone = false;
            Tick(scheduler, 2);
            Assert.Equal([1001, 1002], recorder.Ticks);
            Assert.False(CoroutineScheduler.StopRunning(recorder.Call));

            RunEvery(1, recorder.Call, () => isGone);
            Tick(scheduler);
            Assert.Equal([1001, 1002, 1007], recorder.Ticks);
            Assert.Equal(7, other.Ticks.Count);
        });

    [Fact]
    public void CallbacksCanStopThemselvesAndOthersAndStartNewOnes() =>
        WithScheduler(scheduler =>
        {
            Recorder stopped = new(this);
            Recorder started = new(this);
            Recorder last = new(this);
            var calls = 0;
            void StopsBoth()
            {
                calls++;
                Assert.True(CoroutineScheduler.StopRunning(StopsBoth));
                Assert.True(CoroutineScheduler.StopRunning(stopped.Call));
                RunEvery(1, started.Call);
            }
            RunEvery(1, StopsBoth);
            RunEvery(1, stopped.Call);
            RunEvery(1, last.Call);

            Tick(scheduler, 3);

            Assert.Equal(1, calls);
            Assert.Empty(stopped.Ticks);
            Assert.Equal([1002, 1003], started.Ticks);
            Assert.Equal([1001, 1002, 1003], last.Ticks);
        });

    [Fact]
    public void NoCoroutineIsLeftOnceAllCallbacksHaveStopped() =>
        WithScheduler(scheduler =>
        {
            Recorder recorder = new(this);
            RunEvery(5, recorder.Call);
            Tick(scheduler);
            _ = Assert.Single(CoroutineScheduler.GetCoroutineSnapshots());

            _ = CoroutineScheduler.StopRunning(recorder.Call);
            Tick(scheduler);
            Assert.Empty(CoroutineScheduler.GetCoroutineSnapshots());

            RunEvery(5, recorder.Call);
            Tick(scheduler, 5);
            Assert.Equal(2, recorder.Ticks.Count);
        });

    [Fact]
    [ErrorsExpected("every 1 ticks, threw an exception[^.]*\\.\n", "no longer called")]
    public void ACallbackThatKeepsFailingIsStoppedAndDoesNotAffectOthers() =>
        WithScheduler(scheduler =>
        {
            var calls = 0;
            void Fails()
            {
                calls++;
                throw new InvalidOperationException("Expected");
            }
            Recorder recorder = new(this);
            RunEvery(1, Fails);
            RunEvery(1, recorder.Call);

            Tick(scheduler, 10);

            Assert.Equal(RecurringCallbacks.MaxFailuresInARow, calls);
            Assert.Equal(10, recorder.Ticks.Count);
            var failure = Assert.Single(_registry.GetEvents());
            Assert.Equal([typeof(TickCallbacksTests).Assembly], failure.Sources);
            Assert.Equal(
                RecurringCallbacks.MaxFailuresInARow,
                Assert.IsType<RecurringCallbackFailedEvent>(failure).Count
            );
            Assert.Equal(HealthStatus.Broken, failure.Status);
        });

    private string[] ReportIntroductions() =>
        [.. _registry.GetEvents().Select(e => e.ReportText.Split('\n')[0])];

    // Regression guard: every error was reported as that of a coroutine that had stopped, although
    // the callback was still called.
    [Fact]
    [ErrorsExpected("threw an exception", "no longer called")]
    public void ACallbackIsOnlyReportedAsStoppedOnceItIs() =>
        WithScheduler(scheduler =>
        {
            const string Name = $"{nameof(TickCallbacksTests)}.{nameof(Throw)}";
            RunEvery(1, Throw);

            Tick(scheduler);
            Assert.Equal([$"A regular call of {Name} failed:"], ReportIntroductions());

            Tick(scheduler, 10);
            Assert.Equal(
                [
                    $"The regular calls of {Name} were stopped, because it failed "
                        + "(3 times, this is the latest):",
                ],
                ReportIntroductions()
            );
        });

    [Fact]
    [ErrorsExpected("threw an exception")]
    public void ACallbackThatItsFailedCallbackKeepsIsNotReportedAsStopped() =>
        WithScheduler(scheduler =>
        {
            RunEvery(1, Throw, failedCallback: _ => FailureResponse.Continue);

            Tick(scheduler, 10);

            Assert.Equal(
                [
                    $"A regular call of {nameof(TickCallbacksTests)}.{nameof(Throw)} failed "
                        + "(10 times, this is the latest):",
                ],
                ReportIntroductions()
            );
        });

    /// <summary>Fails, like the callbacks of several things of the same kind.</summary>
    private sealed class Failing
    {
        public void Call() => Throw();
    }

    // The callbacks of several things share a name, and so what is reported.
    [Fact]
    [ErrorsExpected("no longer called, as its failed callback decided", "threw an exception")]
    public void AStoppedCallbackStaysReportedWhenAnotherWithItsNameFails() =>
        WithScheduler(scheduler =>
        {
            RunEvery(1, new Failing().Call, failedCallback: _ => FailureResponse.Stop);
            RunEvery(1, new Failing().Call, failedCallback: _ => FailureResponse.Continue);

            Tick(scheduler, 2);

            Assert.Equal(
                [
                    "The regular calls of Failing.Call were stopped, because it failed "
                        + "(3 times, this is the latest):",
                ],
                ReportIntroductions()
            );
        });

    [Fact]
    [WarningsExpected("A delayed call of .* threw an exception:")]
    public void ADelayedCallbackTellsItsFailedCallbackAboutTheException() =>
        WithScheduler(scheduler =>
        {
            List<string> messages = [];
            _ = RunAfter(1, Throw, failedCallback: e => messages.Add(e.Message));
            _ = RunAfter(1, () => { }, failedCallback: e => messages.Add("Unexpected"));

            Tick(scheduler, 3);

            Assert.Equal(["Expected"], messages);
        });

    // Regression guard: the log and the report said that a coroutine had failed, which the mod's
    // author never started.
    [Fact]
    [WarningsExpected(@"A delayed call of TickCallbacksTests\.Throw threw an exception:")]
    [ErrorsExpected(@"The failed callback of TickCallbacksTests\.Throw threw an exception:")]
    public void AFailedDelayedCallbackIsNotReportedAsACoroutine() =>
        WithScheduler(scheduler =>
        {
            const string Name = $"{nameof(TickCallbacksTests)}.{nameof(Throw)}";
            for (var i = 0; i < 2; i++)
            {
                _ = RunAfter(
                    1,
                    Throw,
                    failedCallback: _ => throw new InvalidOperationException("Again")
                );
            }

            Tick(scheduler);

            Assert.Equal(
                [
                    $"A delayed call of {Name} failed (2 times, this is the latest):",
                    $"The failed callback of {Name} failed (2 times, this is the latest):",
                ],
                ReportIntroductions()
            );
        });

    [Fact]
    [ErrorsExpected("A delayed call of .* threw an exception after it was cancelled:")]
    public void ADelayedCallbackThatCancelsItselfAndFailsIsNotReportedAsACoroutine() =>
        WithScheduler(scheduler =>
        {
            CoroutineHandle? handle = null;
            void CancelsItself()
            {
                handle!.Cancel();
                Throw();
            }
            handle = RunAfter(1, CancelsItself);

            Tick(scheduler);

            Assert.StartsWith(
                "A delayed call of ",
                Assert.Single(ReportIntroductions()),
                StringComparison.Ordinal
            );
        });

    // Continuing forever is allowed, and must not log an error for every call.
    [Fact]
    [ErrorsExpected("threw an exception")]
    public void AFailedCallbackCanKeepACallbackGoingHoweverOftenItFails()
    {
        List<string> errors = [];
        var output = Logger.ErrorOutput;
        Logger.ErrorOutput = message =>
        {
            errors.Add(message);
            output(message);
        };
        WithScheduler(scheduler =>
        {
            List<string> messages = [];
            RunEvery(1, Throw, failedCallback: _ => FailureResponse.Stop);
            RunEvery(
                1,
                Throw,
                failedCallback: e =>
                {
                    messages.Add(e.Message);
                    return FailureResponse.Continue;
                }
            );

            Tick(scheduler, 10);

            Assert.Equal(Enumerable.Repeat("Expected", 10), messages);
            Assert.DoesNotContain(
                "no longer called",
                Assert.Single(errors),
                StringComparison.Ordinal
            );
            Assert.True(CoroutineScheduler.StopRunning(Throw));
        });
    }

    [Fact]
    [ErrorsExpected("no longer called, as its failed callback decided")]
    public void AFailedCallbackCanStopACallbackAtItsFirstFailure() =>
        WithScheduler(scheduler =>
        {
            var failures = 0;
            Recorder recorder = new(this);
            RunEvery(
                1,
                Throw,
                failedCallback: _ =>
                {
                    failures++;
                    return FailureResponse.Stop;
                }
            );
            RunEvery(1, recorder.Call);

            Tick(scheduler, 10);

            Assert.Equal(1, failures);
            Assert.False(CoroutineScheduler.StopRunning(Throw));
            Assert.Equal(10, recorder.Ticks.Count);
        });

    [Fact]
    [ErrorsExpected(
        "every 1 ticks, threw an exception",
        "failed callback of .* threw",
        "no longer called, since this happened 3 times in a row"
    )]
    public void AFailedCallbackThatThrowsIsReportedAndLeavesTheDecisionToTheDefault() =>
        WithScheduler(scheduler =>
        {
            Recorder recorder = new(this);
            RunEvery(1, Throw, failedCallback: _ => throw new InvalidOperationException("Again"));
            RunEvery(1, recorder.Call);

            Tick(scheduler, 10);

            Assert.Equal(10, recorder.Ticks.Count);
            const string Name = $"{nameof(TickCallbacksTests)}.{nameof(Throw)}";
            Assert.Equal(
                [
                    $"The failed callback of {Name} failed (3 times, this is the latest):",
                    $"The regular calls of {Name} were stopped, because it failed "
                        + "(3 times, this is the latest):",
                ],
                ReportIntroductions()
            );
            Assert.False(CoroutineScheduler.StopRunning(Throw));
        });

    [Fact]
    [ErrorsExpected("threw an exception")]
    public void ACallbackThatOnlyFailsSometimesKeepsBeingCalled() =>
        WithScheduler(scheduler =>
        {
            var calls = 0;
            RunEvery(
                1,
                () =>
                {
                    if (++calls % 3 != 0)
                    {
                        throw new InvalidOperationException("Expected");
                    }
                }
            );

            Tick(scheduler, 12);

            Assert.Equal(12, calls);
        });

    [Fact]
    public void LeavingTheGameEndsAllCallbacksAndNewOnesAreIgnored() =>
        WithScheduler(scheduler =>
        {
            Recorder recorder = new(this);
            RunEvery(1, recorder.Call);
            var delayed = RunAfter(3, recorder.Call);
            Tick(scheduler);
            scheduler.CancelAllAndRefuseNew();

            Assert.True(delayed.IsCancelled);
            Recorder late = new(this);
            RunEvery(1, late.Call);
            Assert.True(RunAfter(1, late.Call).IsCancelled);
            Tick(scheduler, 5);

            Assert.Equal([1001], recorder.Ticks);
            Assert.Empty(late.Ticks);
            Assert.False(CoroutineScheduler.StopRunning(recorder.Call));
        });

    [Fact]
    public void AnotherGameDoesNotGetTheCallbacks()
    {
        Recorder recorder = new(this);
        WithScheduler(_ => RunEvery(1, recorder.Call));
        WithScheduler(scheduler =>
        {
            Assert.False(CoroutineScheduler.StopRunning(recorder.Call));
            Tick(scheduler, 5);
            Assert.Empty(recorder.Ticks);

            RunEvery(1, recorder.Call);
            Tick(scheduler, 5);
            Assert.Equal(5, recorder.Ticks.Count);
        });
    }

    // The player can cancel the coroutine that makes the calls in the mod health window.
    [Fact]
    public void CallbacksWhoseCoroutineWasCancelledCanBeStartedAgain() =>
        WithScheduler(scheduler =>
        {
            Recorder cancelled = new(this);
            Recorder recorder = new(this);
            RunEvery(1, cancelled.Call);
            RunEvery(1, recorder.Call);
            foreach (
                var handle in CoroutineScheduler
                    .GetCoroutineSnapshots()
                    .Select(snapshot => snapshot.Handle)
            )
            {
                handle.CancelByPlayer();
            }
            Tick(scheduler, 2);
            Assert.Empty(recorder.Ticks);

            RunEvery(1, recorder.Call);
            Tick(scheduler, 2);
            Assert.Equal(2, recorder.Ticks.Count);
            Assert.Empty(cancelled.Ticks);
        });

    // The mod health window names them before the player pauses or cancels the coroutine.
    [Fact]
    public void ACoroutineTellsWhichCallbacksItCalls() =>
        WithScheduler(scheduler =>
        {
            const string RecorderName = $"{nameof(Recorder)}.{nameof(Recorder.Call)}";
            const string ThrowName = $"{nameof(TickCallbacksTests)}.{nameof(Throw)}";
            const string LambdaName =
                $"{nameof(TickCallbacksTests)}.{nameof(ACoroutineTellsWhichCallbacksItCalls)}";
            Recorder stopped = new(this);
            RunEvery(5, Throw);
            RunEvery(5, new Recorder(this).Call);
            RunEvery(5, new Recorder(this).Call);
            RunEvery(5, stopped.Call);
            RunEvery(5, () => _tick += 0);
            RunEvery(5, () => _tick -= 0);
            RunEvery(7, stopped.Call);
            var delayed = RunAfter(5, Throw);
            static CoroutineHandle HandleOf(string debugHandle)
            {
                return CoroutineScheduler
                    .GetCoroutineSnapshots()
                    .Single(snapshot => snapshot.DebugHandle == debugHandle)
                    .Handle;
            }
            var every5 = HandleOf("Every 5 ticks");
            var every7 = HandleOf("Every 7 ticks");

            Assert.Equal(
                [(RecorderName, 2), (LambdaName, 2), (ThrowName, 1)],
                CoroutineScheduler.GetCallbackNames(every5)
            );
            Assert.Equal([(RecorderName, 1)], CoroutineScheduler.GetCallbackNames(every7));
            Assert.Empty(CoroutineScheduler.GetCallbackNames(delayed));

            every7.CancelByPlayer();
            Assert.Empty(CoroutineScheduler.GetCallbackNames(every7));
        });

    [Fact]
    public void InvalidArgumentsAndAMissingGameAreRefused()
    {
        static void Nothing() { }

        _ = Assert.Throws<InvalidOperationException>(() => RunAfter(1, Nothing));
        _ = Assert.Throws<InvalidOperationException>(() => RunEvery(1, Nothing));
        Assert.False(CoroutineScheduler.StopRunning(Nothing));

        WithScheduler(scheduler =>
        {
            _ = Assert.Throws<ArgumentOutOfRangeException>(() => RunAfter(0, Nothing));
            _ = Assert.Throws<ArgumentOutOfRangeException>(() => RunEvery(0, Nothing));
            _ = Assert.Throws<ArgumentNullException>(() => RunAfter(1, null!));
            _ = Assert.Throws<ArgumentNullException>(() => RunEvery(1, null!));
            _ = Assert.Throws<ArgumentNullException>(() => CoroutineScheduler.StopRunning(null!));
        });
    }
}
