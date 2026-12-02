// CacheTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class CacheTests
{
    private static int _tick;

    [SetUp]
    public static void SetUp()
    {
        _tick = 0;
        CacheClock.CurrentTick = () => _tick;
    }

    [TearDown]
    public static void TearDown() => CacheClock.ResetCurrentTick();

    // Regression guard for commit b0a00fb: CachedValues<TKey, TValue>.Update() on a key that
    // hadn't been Add()-ed yet used to construct the new CachedValue via the "initial value"
    // constructor without also calling Update() on it, leaving _lastUpdateTick null. That made
    // TryGetValue() immediately consider the freshly-stored value stale (since there's no
    // updater to fall back on), so it returned false right after the value was stored.
    [Test]
    public static void UpdateOnUnregisteredKeyIsImmediatelyRetrievable()
    {
        var cache = new CachedValues<string, int>();

        cache.Update("key", 42);

        Expect.IsTrue(cache.TryGetValue("key", out var value));
        Expect.AreEqual(42, value);
    }

    [Test]
    public static void UpdateOnRegisteredKeyOverwritesValue()
    {
        var cache = new CachedValues<string, int>();
        cache.Add("key", () => -1);

        cache.Update("key", 42);

        Expect.IsTrue(cache.TryGetValue("key", out var value));
        Expect.AreEqual(42, value);
    }

    [Test]
    public static void UpdatedValueStaysFreshWithinUpdateInterval()
    {
        var cache = new CachedValues<string, int>(updateInterval: 10);
        cache.Update("key", 1);

        _tick = 10;

        Expect.IsTrue(cache.TryGetValue("key", out var value));
        Expect.AreEqual(1, value);
    }

    [Test]
    public static void UpdatedValueGoesStaleAfterUpdateInterval()
    {
        var cache = new CachedValues<string, int>(updateInterval: 10);
        cache.Update("key", 1);

        _tick = 11;

        Expect.IsFalse(cache.TryGetValue("key", out _));
    }

    [Test]
    public static void StaleValueWithUpdaterIsTransparentlyRefreshed()
    {
        var callCount = 0;
        var cached = new CachedValue<int>(
            () =>
            {
                callCount++;
                return callCount;
            },
            updateInterval: 10
        );

        Expect.IsTrue(cached.TryGetValue(out var first));
        Expect.AreEqual(1, first);

        _tick = 11;

        Expect.IsTrue(cached.TryGetValue(out var second));
        Expect.AreEqual(2, second);
    }

    [Test]
    public static void InvalidateForcesNextTryGetValueToBeStale()
    {
        var cache = new CachedValues<string, int>(updateInterval: 10);
        cache.Update("key", 1);

        cache.Invalidate("key");

        Expect.IsFalse(cache.TryGetValue("key", out _));
    }

    [Test]
    public static void InitialValueIsImmediatelyRetrievable()
    {
        var cached = new CachedValue<int>(42, updated: true, updateInterval: 10);

        Expect.IsTrue(cached.TryGetValue(out var value));
        Expect.AreEqual(42, value);
    }

    [Test]
    public static void InitialValueGoesStaleAfterUpdateInterval()
    {
        var cached = new CachedValue<int>(42, updated: true, updateInterval: 10);

        _tick = 11;

        Expect.IsFalse(cached.TryGetValue(out _));
    }

    [Test]
    public static void InitialValueWithoutATickManagerIsStaleUntilUpdated()
    {
#pragma warning disable CA2201 // Simulates the null Find.TickManager the real clock dereferences
        CacheClock.CurrentTick = () => throw new NullReferenceException();
#pragma warning restore CA2201
        var cached = new CachedValue<int>(42, updated: true, updateInterval: 10);
        CacheClock.CurrentTick = () => _tick;

        Expect.IsFalse(cached.TryGetValue(out _));
    }

    [Test]
    public static void InitialValueMarkedNotUpdatedIsStaleUntilUpdated()
    {
        var cached = new CachedValue<int>(0, updated: false, updateInterval: 10);

        Expect.IsFalse(cached.TryGetValue(out _));

        _ = cached.Update(5);

        Expect.IsTrue(cached.TryGetValue(out var value));
        Expect.AreEqual(5, value);
    }

    [Test]
    public static void ObsoleteInitialValueConstructorTreatsTheValueAsFresh()
    {
#pragma warning disable CS0618 // Verifies the behavior existing callers get
        var cached = new CachedValue<int>(42, updateInterval: 10);
#pragma warning restore CS0618

        Expect.IsTrue(cached.TryGetValue(out var value));
        Expect.AreEqual(42, value);
    }

    private const string CoroutineFailedLog = "MoveNext caused exception on coroutine";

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

    // Regression guard for BO-8: a failed updater leaves its box at default, which used to be
    // stored as the new value.
    [Test]
    [WarningsAllowed(CoroutineFailedLog)]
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
    }

    [Test]
    [WarningsAllowed(CoroutineFailedLog)]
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
    [WarningsAllowed(CoroutineFailedLog)]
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
    [WarningsAllowed(CoroutineFailedLog)]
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
    [WarningsAllowed(CoroutineFailedLog)]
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

    // Regression guard for BO-11: an update cancelled before its first tick used to block every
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
