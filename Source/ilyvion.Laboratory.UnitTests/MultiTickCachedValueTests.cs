// MultiTickCachedValueTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class MultiTickCachedValueTests : CoroutineTestBase
{
    private int _tick;
    private object _game = new();

    public MultiTickCachedValueTests()
    {
        CacheClock.CurrentTick = () => _tick;
        CacheClock.CurrentGame = () => _game;
    }

    private void SwitchToNewGame(int tick)
    {
        _game = new();
        _tick = tick;
    }

    private const string CoroutineFailedLog = "MoveNext caused exception on coroutine";
    private const string UpdateFailedLog = "MultiTickCachedValue's updater";

    // Runs action and returns the warnings it logged.
    private List<string> CaptureWarnings(Action action)
    {
        var previousCount = LoggedWarnings.Count;
        action();
        return LoggedWarnings.GetRange(previousCount, LoggedWarnings.Count - previousCount);
    }

    // Runs an update to completion and returns its handle, or null if no update was needed.
    private static CoroutineHandle? RunUpdate<T>(MultiTickCachedValue<T> cached, bool force = false)
    {
        AnyBoxed<CoroutineHandle?> handle = new(null);

        Coroutine Root()
        {
            handle.Value = force ? cached.ForceUpdate() : cached.DoUpdateIfNeeded();
            if (handle.Value != null)
            {
                yield return handle.Value.ResumeWhenOtherCoroutineIsCompleted();
            }
        }

        Root().RunImmediatelyToCompletion(out _);
        return handle.Value;
    }

    [Fact]
    public void MultiTickUpdateStoresTheUpdatersValueUntilTheIntervalHasPassed()
    {
        var runs = 0;

        Coroutine Updater(AnyBoxed<int> box)
        {
            yield return ResumeImmediately.Singleton;
            box.Value = ++runs;
        }

        MultiTickCachedValue<int> cached = new(42, Updater, updateInterval: 10);
        Assert.Equal(42, cached.Value);

        var handle = RunUpdate(cached);
        Assert.True(handle is { IsCompleted: true, HasException: false });
        Assert.Equal(1, cached.Value);

        _tick = 10;
        Assert.Null(RunUpdate(cached));

        _tick = 11;
        Assert.NotNull(RunUpdate(cached));
        Assert.Equal(2, cached.Value);
    }

    // Regression guard: a failed updater leaves its box at default, which used to be
    // stored as the new value.
    [Fact]
    [WarningsExpected(UpdateFailedLog)]
    public void FailedMultiTickUpdateKeepsTheValueAndReportsTheFailure()
    {
        InvalidOperationException failure = new("expected");

        Coroutine Updater(AnyBoxed<int> box)
        {
            yield return ResumeImmediately.Singleton;
            throw failure;
        }

        MultiTickCachedValue<int> cached = new(42, Updater);

        var handle = RunUpdate(cached);

        Assert.Equal(42, cached.Value);
        Assert.Same(failure, handle?.Exception?.InnerException);
        Assert.True(cached.IsFailed);
        Assert.Same(handle?.Exception, cached.LastFailure);
    }

    // Regression guard: an updater that isn't an iterator throws when it is called, which failed the
    // update without a log message or LastFailure.
    [Fact]
    [WarningsExpected(UpdateFailedLog)]
    public void AnUpdaterThatThrowsWhenCalledIsReportedLikeOneThatFailsLater()
    {
        InvalidOperationException failure = new("expected");
        MultiTickCachedValue<int> cached = new(42, _ => throw failure);

        CoroutineHandle? handle = null;
        var warnings = CaptureWarnings(() =>
        {
            handle = RunUpdate(cached);
            _ = RunUpdate(cached, force: true);
        });

        Assert.Equal(42, cached.Value);
        Assert.True(cached.IsFailed);
        Assert.Same(failure, cached.LastFailure?.InnerException);
        Assert.Same(failure, handle?.Exception?.InnerException);
        _ = Assert.Single(warnings);
    }

    // The mod health window can cancel the updater's own coroutine, which has no value then.
    [Fact]
    public void CancellingTheUpdatersCoroutineKeepsTheValue() =>
        WithScheduler(scheduler =>
        {
            static Coroutine Updater(AnyBoxed<int> box)
            {
                yield return new ResumeAfterTicks(5);
                box.Value = 1;
            }

            MultiTickCachedValue<int> cached = new(42, Updater);
            var update = cached.ForceUpdate();
            scheduler.Tick();
            scheduler.Tick();

            Assert.Single(update.UnfinishedDescendants).Cancel();
            scheduler.Tick();

            Assert.True(update.IsCompleted);
            Assert.Equal(42, cached.Value);
            Assert.Null(cached.LastFailure);
        });

    [Fact]
    [WarningsExpected(UpdateFailedLog, CoroutineFailedLog)]
    public void FailedMultiTickUpdatesAreLoggedOnceUntilAnUpdateSucceeds()
    {
        var fail = true;
        InvalidOperationException failure = new("expected");

        Coroutine FailingChild()
        {
            yield return ResumeImmediately.Singleton;
            throw failure;
        }

        // The failure comes from a child, so the warnings of the coroutines the update starts are
        // covered too.
        Coroutine Updater(AnyBoxed<int> box)
        {
            if (fail)
            {
                yield return FailingChild().ResumeWhenOtherCoroutineSucceeds();
            }
            box.Value = 7;
        }

        MultiTickCachedValue<int> cached = new(42, Updater);

        var warnings = CaptureWarnings(() =>
        {
            _ = RunUpdate(cached, force: true);
            _ = RunUpdate(cached, force: true);
            _ = RunUpdate(cached, force: true);
        });
        Assert.Contains(UpdateFailedLog, Assert.Single(warnings), StringComparison.Ordinal);
        Assert.True(cached.IsFailed);

        fail = false;
        _ = RunUpdate(cached, force: true);
        Assert.Equal(7, cached.Value);
        Assert.False(cached.IsFailed);
        Assert.Null(cached.LastFailure);

        fail = true;
        warnings = CaptureWarnings(() => RunUpdate(cached, force: true));
        _ = Assert.Single(warnings);

        // Coroutines outside a cached value's update still log their failures.
        warnings = CaptureWarnings(() => FailingChild().RunImmediatelyToCompletion(out _));
        Assert.Contains(warnings, w => w.Contains(CoroutineFailedLog, StringComparison.Ordinal));
    }

    [Fact]
    [WarningsExpected(UpdateFailedLog)]
    public void FailedMultiTickUpdateKeepsTheValueWhenNullIsAllowed()
    {
        static Coroutine Updater(AnyBoxed<string?> box)
        {
            yield return ResumeImmediately.Singleton;
            throw new InvalidOperationException("expected");
        }

        MultiTickCachedValue<string?> cached = new("initial", Updater, allowNull: true);

        var handle = RunUpdate(cached);

        Assert.Equal("initial", cached.Value);
        Assert.True(handle is { HasException: true });
    }

    [Fact]
    [WarningsExpected(UpdateFailedLog)]
    public void FailedMultiTickUpdateDiscardsAValueSetBeforeTheFailure()
    {
        static Coroutine Updater(AnyBoxed<int> box)
        {
            box.Value = 7;
            yield return ResumeImmediately.Singleton;
            throw new InvalidOperationException("expected");
        }

        MultiTickCachedValue<int> cached = new(42, Updater);

        _ = RunUpdate(cached);

        Assert.Equal(42, cached.Value);
    }

    [Fact]
    [WarningsExpected(UpdateFailedLog)]
    public void FailedMultiTickUpdateIsRetriedAfterTheIntervalOrWhenForced()
    {
        var runs = 0;

        Coroutine Updater(AnyBoxed<int> box)
        {
            yield return ResumeImmediately.Singleton;
            if (++runs < 3)
            {
                throw new InvalidOperationException("expected");
            }
            box.Value = runs;
        }

        MultiTickCachedValue<int> cached = new(42, Updater, updateInterval: 10);

        _ = RunUpdate(cached);
        _tick = 10;
        Assert.Null(RunUpdate(cached));
        Assert.Equal(1, runs);

        _tick = 11;
        _ = RunUpdate(cached);
        Assert.Equal(2, runs);
        Assert.Equal(42, cached.Value);

        _ = RunUpdate(cached, force: true);
        Assert.Equal(3, cached.Value);
    }

    [Fact]
    [WarningsExpected(UpdateFailedLog)]
    public void MultiTickUpdateProducingADisallowedNullKeepsTheValue()
    {
        static Coroutine Updater(AnyBoxed<string?> box)
        {
            yield return ResumeImmediately.Singleton;
            box.Value = null;
        }

        MultiTickCachedValue<string> cached = new("initial", Updater);

        var handle = RunUpdate(cached);

        Assert.Equal("initial", cached.Value);
        Assert.Equal(
            "MultiTickCachedValue's updater must return a non-null value",
            handle?.Exception?.Message
        );
    }

    // Regression guard: an update cancelled before its first tick used to block every
    // later update.
    [Fact]
    public void MultiTickUpdateCancelledBeforeItStartsCanBeStartedAgain()
    {
        var runs = 0;

        Coroutine Updater(AnyBoxed<int> box)
        {
            yield return ResumeImmediately.Singleton;
            box.Value = ++runs;
        }

        MultiTickCachedValue<int> cached = new(42, Updater, updateInterval: 10);

        Coroutine CancelUpdate()
        {
            cached.ForceUpdate().Cancel();
            yield break;
        }

        CancelUpdate().RunImmediatelyToCompletion(out _);
        Assert.Equal(42, cached.Value);

        _ = RunUpdate(cached, force: true);
        Assert.Equal(1, cached.Value);

        CancelUpdate().RunImmediatelyToCompletion(out _);
        // The value is still fresh, so there is no update to return a handle for.
        Assert.Null(RunUpdate(cached));

        _tick = 11;
        Assert.NotNull(RunUpdate(cached));
        Assert.Equal(2, cached.Value);
    }

    [Fact]
    public void MultiTickUpdateCancelledWhileRunningCanBeStartedAgain()
    {
        var starts = 0;

        Coroutine Updater(AnyBoxed<int> box)
        {
            var start = ++starts;
            yield return new ResumeAfterTicks(5);
            box.Value = start;
        }

        MultiTickCachedValue<int> cached = new(42, Updater);

        Coroutine CancelRunningUpdate()
        {
            var handle = cached.ForceUpdate();
            yield return ResumeImmediately.Singleton;
            Assert.True(handle is { IsStarted: true, IsCompleted: false });
            handle.Cancel();
        }

        CancelRunningUpdate().RunImmediatelyToCompletion(out _);
        Assert.Equal(1, starts);
        Assert.Equal(42, cached.Value);

        _ = RunUpdate(cached, force: true);
        Assert.Equal(2, cached.Value);
    }

    // Regression guard: the update used to be cancelled along with the coroutine that
    // requested it, so others waiting on it resumed with the old value.
    [Fact]
    public void MultiTickUpdateOutlivesTheCancelledCoroutineThatRequestedIt()
    {
        static Coroutine Updater(AnyBoxed<int> box)
        {
            yield return new ResumeAfterTicks(5);
            box.Value = 1;
        }

        MultiTickCachedValue<int> cached = new(42, Updater);
        CoroutineHandle? requestedUpdate = null;
        CoroutineHandle? awaitedUpdate = null;
        int? valueSeenByWaiter = null;

        Coroutine Requester()
        {
            requestedUpdate = cached.ForceUpdate();
            yield return requestedUpdate.ResumeWhenOtherCoroutineIsCompleted();
        }

        Coroutine Waiter()
        {
            awaitedUpdate = cached.ForceUpdate();
            yield return awaitedUpdate.ResumeWhenOtherCoroutineIsCompleted();
            valueSeenByWaiter = cached.Value;
        }

        Coroutine Root()
        {
            var requester = CoroutineScheduler.StartCoroutine(Requester());
            _ = CoroutineScheduler.StartCoroutine(Waiter());
            yield return new ResumeAfterTicks(1);
            Assert.True(requestedUpdate is { IsStarted: true, IsCompleted: false });
            requester.Cancel();
            Assert.True(requester.IsCancelled);
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Assert.Null(exceptions);
        Assert.NotNull(awaitedUpdate);
        Assert.Same(requestedUpdate, awaitedUpdate);
        Assert.True(awaitedUpdate is { IsCompleted: true, IsCancelled: false });
        Assert.Equal(1, valueSeenByWaiter);
    }

    [Fact]
    public void CancellingAMultiTickUpdatesHandleCancelsItsUpdaterAndIsVisibleToWaiters()
    {
        var updaterFinished = false;

        Coroutine Updater(AnyBoxed<int> box)
        {
            yield return new ResumeAfterTicks(5);
            updaterFinished = true;
            box.Value = 1;
        }

        MultiTickCachedValue<int> cached = new(42, Updater);
        bool? cancellationSeenByWaiter = null;

        Coroutine Waiter()
        {
            var update = cached.ForceUpdate();
            yield return update.ResumeWhenOtherCoroutineIsCompleted();
            cancellationSeenByWaiter = update.IsCancelled;
        }

        Coroutine Root()
        {
            _ = CoroutineScheduler.StartCoroutine(Waiter());
            yield return new ResumeAfterTicks(1);
            cached.ForceUpdate().Cancel();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Assert.Null(exceptions);
        Assert.True(cancellationSeenByWaiter == true);
        Assert.False(updaterFinished);
        Assert.Equal(42, cached.Value);
    }

    // Regression guard: the age of the value is negative in a game with a lower tick,
    // which used to count as fresh.
    [Fact]
    public void MultiTickValueFromAnotherGameIsUpdated()
    {
        var runs = 0;

        Coroutine Updater(AnyBoxed<int> box)
        {
            yield return ResumeImmediately.Singleton;
            box.Value = ++runs;
        }

        MultiTickCachedValue<int> cached = new(42, Updater, updateInterval: 10);
        _tick = 1000;
        _ = RunUpdate(cached);
        Assert.Equal(1, cached.Value);

        SwitchToNewGame(5);

        Assert.NotNull(RunUpdate(cached));
        Assert.Equal(2, cached.Value);
        // The value is fresh in the new game.
        Assert.Null(RunUpdate(cached));
    }

    // Regression guard: an update left unfinished in another game never completes, and
    // used to block every later update.
    [Fact]
    public void MultiTickUpdateLeftUnfinishedInAnotherGameIsStartedAgain()
    {
        var starts = 0;

        Coroutine Updater(AnyBoxed<int> box)
        {
            var start = ++starts;
            if (start == 1)
            {
                yield return new ResumeWhenTrue(() => false);
            }
            box.Value = start;
        }

        MultiTickCachedValue<int> cached = new(42, Updater);
        CoroutineHandle? abandoned = null;
        CoroutineHandle? restarted = null;

        Coroutine Root()
        {
            abandoned = cached.ForceUpdate();
            yield return ResumeImmediately.Singleton;

            SwitchToNewGame(0);
            restarted = cached.DoUpdateIfNeeded();
            yield return new ResumeAfterTicks(5);

            // Lets the run end; the coroutines of a game that has been left just stop running.
            abandoned.Cancel();
        }

        Root().RunImmediatelyToCompletion(out _);

        Assert.NotNull(restarted);
        Assert.False(ReferenceEquals(abandoned, restarted));
        Assert.Equal(2, starts);
        Assert.Equal(2, cached.Value);
    }

    // Regression guard: an update started outside any coroutine is on the game's list, which an
    // immediate run waiting for it didn't step.
    [Fact]
    public void ImmediateRunCompletesAnUpdateStartedOutsideIt() =>
        WithScheduler(scheduler =>
        {
            var starts = 0;

            Coroutine Updater(AnyBoxed<int> box)
            {
                yield return ResumeImmediately.Singleton;
                box.Value = ++starts;
            }

            MultiTickCachedValue<int> cached = new(42, Updater);
            var startedOutside = cached.DoUpdateIfNeeded();
            var valueAfterWaiting = 0;

            Coroutine Root()
            {
                yield return cached.ForceUpdate().ResumeWhenOtherCoroutineSucceeds();
                valueAfterWaiting = cached.Value;
            }

            Root().RunImmediatelyToCompletion(out var exceptions);

            Assert.Null(exceptions);
            Assert.Equal(1, valueAfterWaiting);
            Assert.True(startedOutside is { IsCompleted: true, IsCancelled: false });

            scheduler.Tick();
            Assert.Equal(1, starts);
        });

    [Fact]
    public void MultiTickUpdateInProgressIsNotStartedTwice()
    {
        var starts = 0;

        Coroutine Updater(AnyBoxed<int> box)
        {
            box.Value = ++starts;
            yield return new ResumeAfterTicks(5);
        }

        MultiTickCachedValue<int> cached = new(42, Updater);

        Coroutine Root()
        {
            var handle = cached.ForceUpdate();
            Assert.Same(handle, cached.ForceUpdate());
            yield return ResumeImmediately.Singleton;
            Assert.Same(handle, cached.ForceUpdate());
            Assert.Same(handle, cached.DoUpdateIfNeeded());
        }

        Root().RunImmediatelyToCompletion(out _);
        Assert.Equal(1, starts);
        Assert.Equal(1, cached.Value);
    }
}
