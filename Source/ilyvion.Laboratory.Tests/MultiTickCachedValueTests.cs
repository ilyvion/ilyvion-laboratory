// MultiTickCachedValueTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class MultiTickCachedValueTests
{
    private static int _tick;
    private static object _game = new();

    [SetUp]
    public static void SetUp()
    {
        _tick = 0;
        _game = new();
        CacheClock.CurrentTick = () => _tick;
        CacheClock.CurrentGame = () => _game;
    }

    [TearDown]
    public static void TearDown()
    {
        CacheClock.ResetCurrentTick();
        CacheClock.ResetCurrentGame();
    }

    private static void SwitchToNewGame(int tick)
    {
        _game = new();
        _tick = tick;
    }

    private const string CoroutineFailedLog = "MoveNext caused exception on coroutine";
    private const string UpdateFailedLog = "MultiTickCachedValue's updater";

    // Runs action and returns the warnings it logged.
    private static List<string> CaptureWarnings(Action action)
    {
        List<string> warnings = [];
        void Handler(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Warning)
            {
                warnings.Add(message);
            }
        }

        Application.logMessageReceived += Handler;
        try
        {
            action();
        }
        finally
        {
            Application.logMessageReceived -= Handler;
        }
        return warnings;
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

    [Test]
    public static void MultiTickUpdateStoresTheUpdatersValueUntilTheIntervalHasPassed()
    {
        var runs = 0;

        Coroutine Updater(AnyBoxed<int> box)
        {
            yield return ResumeImmediately.Singleton;
            box.Value = ++runs;
        }

        MultiTickCachedValue<int> cached = new(42, Updater, updateInterval: 10);
        Expect.AreEqual(42, cached.Value);

        var handle = RunUpdate(cached);
        Expect.IsTrue(handle is { IsCompleted: true, HasException: false });
        Expect.AreEqual(1, cached.Value);

        _tick = 10;
        Expect.IsNull(RunUpdate(cached));

        _tick = 11;
        Expect.IsNotNull(RunUpdate(cached));
        Expect.AreEqual(2, cached.Value);
    }

    // Regression guard: a failed updater leaves its box at default, which used to be
    // stored as the new value.
    [Test]
    [WarningsAllowed(UpdateFailedLog)]
    public static void FailedMultiTickUpdateKeepsTheValueAndReportsTheFailure()
    {
        InvalidOperationException failure = new("expected");

        Coroutine Updater(AnyBoxed<int> box)
        {
            yield return ResumeImmediately.Singleton;
            throw failure;
        }

        MultiTickCachedValue<int> cached = new(42, Updater);

        var handle = RunUpdate(cached);

        Expect.AreEqual(42, cached.Value);
        Expect.ReferencesAreEqual(failure, handle?.Exception?.InnerException);
        Expect.IsTrue(cached.IsFailed);
        Expect.ReferencesAreEqual(handle?.Exception, cached.LastFailure);
    }

    [Test]
    [WarningsAllowed(UpdateFailedLog, CoroutineFailedLog)]
    public static void FailedMultiTickUpdatesAreLoggedOnceUntilAnUpdateSucceeds()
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
        Expect.AreEqual(1, warnings.Count, string.Join("\n", warnings));
        Expect.IsTrue(warnings[0].Contains(UpdateFailedLog, StringComparison.Ordinal));
        Expect.IsTrue(cached.IsFailed);

        fail = false;
        _ = RunUpdate(cached, force: true);
        Expect.AreEqual(7, cached.Value);
        Expect.IsFalse(cached.IsFailed);
        Expect.IsNull(cached.LastFailure);

        fail = true;
        warnings = CaptureWarnings(() => RunUpdate(cached, force: true));
        Expect.AreEqual(1, warnings.Count, string.Join("\n", warnings));

        // Coroutines outside a cached value's update still log their failures.
        warnings = CaptureWarnings(() => FailingChild().RunImmediatelyToCompletion(out _));
        Expect.IsTrue(warnings.Any(w => w.Contains(CoroutineFailedLog, StringComparison.Ordinal)));
    }

    [Test]
    [WarningsAllowed(UpdateFailedLog)]
    public static void FailedMultiTickUpdateKeepsTheValueWhenNullIsAllowed()
    {
        static Coroutine Updater(AnyBoxed<string?> box)
        {
            yield return ResumeImmediately.Singleton;
            throw new InvalidOperationException("expected");
        }

        MultiTickCachedValue<string?> cached = new("initial", Updater, allowNull: true);

        var handle = RunUpdate(cached);

        Expect.AreEqual("initial", cached.Value);
        Expect.IsTrue(handle is { HasException: true });
    }

    [Test]
    [WarningsAllowed(UpdateFailedLog)]
    public static void FailedMultiTickUpdateDiscardsAValueSetBeforeTheFailure()
    {
        static Coroutine Updater(AnyBoxed<int> box)
        {
            box.Value = 7;
            yield return ResumeImmediately.Singleton;
            throw new InvalidOperationException("expected");
        }

        MultiTickCachedValue<int> cached = new(42, Updater);

        _ = RunUpdate(cached);

        Expect.AreEqual(42, cached.Value);
    }

    [Test]
    [WarningsAllowed(UpdateFailedLog)]
    public static void FailedMultiTickUpdateIsRetriedAfterTheIntervalOrWhenForced()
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
        Expect.IsNull(RunUpdate(cached));
        Expect.AreEqual(1, runs);

        _tick = 11;
        _ = RunUpdate(cached);
        Expect.AreEqual(2, runs);
        Expect.AreEqual(42, cached.Value);

        _ = RunUpdate(cached, force: true);
        Expect.AreEqual(3, cached.Value);
    }

    [Test]
    [WarningsAllowed(UpdateFailedLog)]
    public static void MultiTickUpdateProducingADisallowedNullKeepsTheValue()
    {
        static Coroutine Updater(AnyBoxed<string?> box)
        {
            yield return ResumeImmediately.Singleton;
            box.Value = null;
        }

        MultiTickCachedValue<string> cached = new("initial", Updater);

        var handle = RunUpdate(cached);

        Expect.AreEqual("initial", cached.Value);
        Expect.AreEqual(
            "MultiTickCachedValue's updater must return a non-null value",
            handle?.Exception?.Message
        );
    }

    // Regression guard: an update cancelled before its first tick used to block every
    // later update.
    [Test]
    public static void MultiTickUpdateCancelledBeforeItStartsCanBeStartedAgain()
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
        Expect.AreEqual(42, cached.Value);

        _ = RunUpdate(cached, force: true);
        Expect.AreEqual(1, cached.Value);

        CancelUpdate().RunImmediatelyToCompletion(out _);
        // The value is still fresh, so there is no update to return a handle for.
        Expect.IsNull(RunUpdate(cached));

        _tick = 11;
        Expect.IsNotNull(RunUpdate(cached));
        Expect.AreEqual(2, cached.Value);
    }

    [Test]
    public static void MultiTickUpdateCancelledWhileRunningCanBeStartedAgain()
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
            Expect.IsTrue(handle is { IsStarted: true, IsCompleted: false });
            handle.Cancel();
        }

        CancelRunningUpdate().RunImmediatelyToCompletion(out _);
        Expect.AreEqual(1, starts);
        Expect.AreEqual(42, cached.Value);

        _ = RunUpdate(cached, force: true);
        Expect.AreEqual(2, cached.Value);
    }

    // Regression guard: the update used to be cancelled along with the coroutine that
    // requested it, so others waiting on it resumed with the old value.
    [Test]
    public static void MultiTickUpdateOutlivesTheCancelledCoroutineThatRequestedIt()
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
            var requester = MultiTickCoroutineManager.StartCoroutine(Requester());
            _ = MultiTickCoroutineManager.StartCoroutine(Waiter());
            yield return new ResumeAfterTicks(1);
            Expect.IsTrue(requestedUpdate is { IsStarted: true, IsCompleted: false });
            requester.Cancel();
            Expect.IsTrue(requester.IsCancelled);
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Expect.IsNull(exceptions);
        Expect.IsNotNull(awaitedUpdate);
        Expect.ReferencesAreEqual(requestedUpdate, awaitedUpdate);
        Expect.IsTrue(awaitedUpdate is { IsCompleted: true, IsCancelled: false });
        Expect.AreEqual(1, valueSeenByWaiter);
    }

    [Test]
    public static void CancellingAMultiTickUpdatesHandleCancelsItsUpdaterAndIsVisibleToWaiters()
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
            _ = MultiTickCoroutineManager.StartCoroutine(Waiter());
            yield return new ResumeAfterTicks(1);
            cached.ForceUpdate().Cancel();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Expect.IsNull(exceptions);
        Expect.IsTrue(cancellationSeenByWaiter == true);
        Expect.IsFalse(updaterFinished);
        Expect.AreEqual(42, cached.Value);
    }

    // Regression guard: the age of the value is negative in a game with a lower tick,
    // which used to count as fresh.
    [Test]
    public static void MultiTickValueFromAnotherGameIsUpdated()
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
        Expect.AreEqual(1, cached.Value);

        SwitchToNewGame(5);

        Expect.IsNotNull(RunUpdate(cached));
        Expect.AreEqual(2, cached.Value);
        // The value is fresh in the new game.
        Expect.IsNull(RunUpdate(cached));
    }

    // Regression guard: an update left unfinished in another game never completes, and
    // used to block every later update.
    [Test]
    public static void MultiTickUpdateLeftUnfinishedInAnotherGameIsStartedAgain()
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

        Expect.IsNotNull(restarted);
        Expect.IsFalse(ReferenceEquals(abandoned, restarted));
        Expect.AreEqual(2, starts);
        Expect.AreEqual(2, cached.Value);
    }

    // Regression guard: an update started outside any coroutine is on the game's list, which an
    // immediate run waiting for it didn't step.
    [Test]
    public static void ImmediateRunCompletesAnUpdateStartedOutsideIt() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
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

            Expect.IsNull(exceptions);
            Expect.AreEqual(1, valueAfterWaiting);
            Expect.IsTrue(startedOutside is { IsCompleted: true, IsCancelled: false });

            manager.GameComponentTick();
            Expect.AreEqual(1, starts);
        });

    [Test]
    public static void MultiTickUpdateInProgressIsNotStartedTwice()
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
            Expect.ReferencesAreEqual(handle, cached.ForceUpdate());
            yield return ResumeImmediately.Singleton;
            Expect.ReferencesAreEqual(handle, cached.ForceUpdate());
            Expect.ReferencesAreEqual(handle, cached.DoUpdateIfNeeded());
        }

        Root().RunImmediatelyToCompletion(out _);
        Expect.AreEqual(1, starts);
        Expect.AreEqual(1, cached.Value);
    }
}
