// CacheTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class CacheTests : IDisposable
{
    private int _tick;
    private object _game = new();

    public CacheTests()
    {
        _tick = 0;
        _game = new();
        CacheClock.CurrentTick = () => _tick;
        CacheClock.CurrentGame = () => _game;
    }

    public void Dispose()
    {
        CacheClock.ResetCurrentTick();
        CacheClock.ResetCurrentGame();
    }

    private void SwitchToNewGame(int tick)
    {
        _game = new();
        _tick = tick;
    }

    [Fact]
    public void GameIdChangesOnlyWithTheGame()
    {
        var first = CacheClock.GetCurrentGameId();
        Assert.Equal(first, CacheClock.GetCurrentGameId());

        SwitchToNewGame(0);
        var second = CacheClock.GetCurrentGameId();
        Assert.NotEqual(first, second);
        Assert.Equal(second, CacheClock.GetCurrentGameId());

        CacheClock.CurrentGame = () => null;
        Assert.Equal(0, CacheClock.GetCurrentGameId());
    }

    // A game with a lower tick makes the value's age negative, which must not count as fresh.
    [Fact]
    public void ValueFromAnotherGameIsStale()
    {
        _tick = 1000;
        var initial = new CachedValue<int>(1, updated: true, updateInterval: 10);
        var cache = new CachedValues<string, int>(updateInterval: 10);
        cache.Update("key", 1);
        var runs = 0;
        var withUpdater = new CachedValue<int>(() => ++runs, updateInterval: 10);
        Assert.Equal(1, withUpdater.Value);

        SwitchToNewGame(5);

        Assert.False(initial.TryGetValue(out _));
        Assert.False(cache.TryGetValue("key", out _));
        Assert.Equal(2, withUpdater.Value);

        // Once updated, the value is fresh in the new game.
        cache.Update("key", 3);
        Assert.True(cache.TryGetValue("key", out var value));
        Assert.Equal(3, value);
        Assert.Equal(2, withUpdater.Value);
    }

    // Regression guard for commit b0a00fb: CachedValues<TKey, TValue>.Update() on a key that
    // hadn't been Add()-ed yet used to construct the new CachedValue via the "initial value"
    // constructor without also calling Update() on it, leaving _lastUpdateTick null. That made
    // TryGetValue() immediately consider the freshly-stored value stale (since there's no
    // updater to fall back on), so it returned false right after the value was stored.
    [Fact]
    public void UpdateOnUnregisteredKeyIsImmediatelyRetrievable()
    {
        var cache = new CachedValues<string, int>();

        cache.Update("key", 42);

        Assert.True(cache.TryGetValue("key", out var value));
        Assert.Equal(42, value);
    }

    [Fact]
    public void UpdateOnRegisteredKeyOverwritesValue()
    {
        var cache = new CachedValues<string, int>();
        cache.Add("key", () => -1);

        cache.Update("key", 42);

        Assert.True(cache.TryGetValue("key", out var value));
        Assert.Equal(42, value);
    }

    [Fact]
    public void UpdatedValueStaysFreshWithinUpdateInterval()
    {
        var cache = new CachedValues<string, int>(updateInterval: 10);
        cache.Update("key", 1);

        _tick = 10;

        Assert.True(cache.TryGetValue("key", out var value));
        Assert.Equal(1, value);
    }

    [Fact]
    public void UpdatedValueGoesStaleAfterUpdateInterval()
    {
        var cache = new CachedValues<string, int>(updateInterval: 10);
        cache.Update("key", 1);

        _tick = 11;

        Assert.False(cache.TryGetValue("key", out _));
    }

    [Fact]
    public void StaleValueWithUpdaterIsTransparentlyRefreshed()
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

        Assert.True(cached.TryGetValue(out var first));
        Assert.Equal(1, first);

        _tick = 11;

        Assert.True(cached.TryGetValue(out var second));
        Assert.Equal(2, second);
    }

    [Fact]
    public void InvalidateForcesNextTryGetValueToBeStale()
    {
        var cache = new CachedValues<string, int>(updateInterval: 10);
        cache.Update("key", 1);

        cache.Invalidate("key");

        Assert.False(cache.TryGetValue("key", out _));
    }

    [Fact]
    public void RemoveDropsOnlyTheGivenEntry()
    {
        var cache = new CachedValues<string, int>();
        cache.Add("removed", () => 1);
        cache.Update("kept", 2);

        Assert.True(cache.Remove("removed"));
        Assert.False(cache.Remove("removed"));

        Assert.Equal(1, cache.Count);
        Assert.False(cache.ContainsKey("removed"));
        Assert.False(cache.TryGetValue("removed", out _));
        Assert.True(cache.TryGetValue("kept", out var kept));
        Assert.Equal(2, kept);

        cache.Add("removed", () => 3);
        Assert.Equal(3, cache["removed"]);
    }

    [Fact]
    public void RemoveWhereDropsMatchingFreshAndStaleEntriesWithoutUpdatingThem()
    {
        var runs = 0;
        var cache = new CachedValues<string, int>(updateInterval: 10);
        cache.Add("removed updater", () => ++runs);
        cache.Add("kept updater", () => ++runs);
        cache.Update("removed stale", 1);
        cache.Update("kept stale", 2);
        _tick = 11;
        cache.Update("removed fresh", 3);
        cache.Update("kept fresh", 4);

        Assert.Equal(
            3,
            cache.RemoveWhere(key => key.StartsWith("removed", StringComparison.Ordinal))
        );

        Assert.Equal(0, runs);
        Assert.Equal(3, cache.Count);
        Assert.True(cache.ContainsKey("kept updater"));
        Assert.True(cache.ContainsKey("kept stale"));
        Assert.False(cache.TryGetValue("kept stale", out _));
        Assert.True(cache.TryGetValue("kept fresh", out var kept));
        Assert.Equal(4, kept);
    }

    [Fact]
    public void RemoveWhereWithoutMatchesKeepsEverything()
    {
        var cache = new CachedValues<string, int>();
        Assert.Equal(0, cache.RemoveWhere(_ => true));

        cache.Update("key", 1);

        Assert.Equal(0, cache.RemoveWhere(_ => false));
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void RemoveWhereRejectsANullPredicate() =>
        Assert.Throws<ArgumentNullException>(() =>
            new CachedValues<string, int>().RemoveWhere(null!)
        );

    [Fact]
    public void ClearDropsAllEntries()
    {
        var cache = new CachedValues<string, int>();
        cache.Add("first", () => 1);
        cache.Update("second", 2);

        cache.Clear();

        Assert.Equal(0, cache.Count);
        Assert.False(cache.TryGetValue("first", out _));
        Assert.False(cache.TryGetValue("second", out _));
    }

    [Fact]
    public void CountAndContainsKeyIncludeStaleEntriesWithoutUpdatingThem()
    {
        var runs = 0;
        var cache = new CachedValues<string, int>(updateInterval: 10);
        Assert.Equal(0, cache.Count);
        Assert.False(cache.ContainsKey("updater"));

        cache.Add("updater", () => ++runs);
        cache.Update("value", 1);
        _tick = 11;

        Assert.Equal(2, cache.Count);
        Assert.True(cache.ContainsKey("updater"));
        Assert.True(cache.ContainsKey("value"));
        Assert.Equal(0, runs);
    }

    [Fact]
    public void GetOrAddStoresTheUpdaterAndRefreshesOnlyWhenStale()
    {
        var runs = 0;
        var cache = new CachedValues<string, int>(updateInterval: 10);

        Assert.Equal(1, cache.GetOrAdd("key", () => ++runs));
        _tick = 10;
        Assert.Equal(1, cache.GetOrAdd("key", () => -1));
        Assert.Equal(1, cache.Count);

        _tick = 11;
        Assert.Equal(2, cache.GetOrAdd("key", () => -1));
        _tick = 22;
        Assert.Equal(3, cache["key"]);
    }

    [Fact]
    public void GetOrAddGivesAStaleEntryWithoutUpdaterTheUpdater()
    {
        var runs = 0;
        var cache = new CachedValues<string, int>(updateInterval: 10);
        cache.Update("key", 42);

        Assert.Equal(42, cache.GetOrAdd("key", () => ++runs));
        Assert.Equal(0, runs);

        _tick = 11;
        Assert.Equal(1, cache.GetOrAdd("key", () => ++runs));
        _tick = 22;
        Assert.Equal(2, cache["key"]);
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void GetOrAddStoresNothingWhenTheUpdaterThrows()
    {
        var cache = new CachedValues<string, int>();

        _ = Assert.ThrowsAny<NotSupportedException>(() =>
            _ = cache.GetOrAdd("key", () => throw new NotSupportedException())
        );

        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public void InitialValueIsImmediatelyRetrievable()
    {
        var cached = new CachedValue<int>(42, updated: true, updateInterval: 10);

        Assert.True(cached.TryGetValue(out var value));
        Assert.Equal(42, value);
    }

    [Fact]
    public void InitialValueGoesStaleAfterUpdateInterval()
    {
        var cached = new CachedValue<int>(42, updated: true, updateInterval: 10);

        _tick = 11;

        Assert.False(cached.TryGetValue(out _));
    }

    [Fact]
    public void InitialValueWithoutATickManagerIsStaleUntilUpdated()
    {
#pragma warning disable CA2201 // Simulates the null Find.TickManager the real clock dereferences
        CacheClock.CurrentTick = () => throw new NullReferenceException();
#pragma warning restore CA2201
        var cached = new CachedValue<int>(42, updated: true, updateInterval: 10);
        CacheClock.CurrentTick = () => _tick;

        Assert.False(cached.TryGetValue(out _));
    }

    [Fact]
    public void InitialValueMarkedNotUpdatedIsStaleUntilUpdated()
    {
        var cached = new CachedValue<int>(0, updated: false, updateInterval: 10);

        Assert.False(cached.TryGetValue(out _));

        _ = cached.Update(5);

        Assert.True(cached.TryGetValue(out var value));
        Assert.Equal(5, value);
    }

    [Fact]
    public void NullFromAnUpdaterIsCachedWhenAllowed()
    {
        var runs = 0;
        var cached = new CachedValue<string?>(
            () =>
            {
                runs++;
                return null;
            },
            updateInterval: 10,
            allowNull: true
        );

        Assert.True(cached.TryGetValue(out var value));
        Assert.Null(value);
        _tick = 10;
        Assert.True(cached.TryGetValue(out _));
        Assert.Null(cached.Value);
        Assert.Equal(1, runs);

        _tick = 11;
        Assert.Null(cached.Value);
        Assert.Equal(2, runs);
    }

    [Fact]
    public void StoredNullIsFreshOnlyWithinTheUpdateIntervalWhenAllowed()
    {
        var cached = new CachedValue<string?>(
            null,
            updated: true,
            updateInterval: 10,
            allowNull: true
        );
        Assert.True(cached.TryGetValue(out var initial));
        Assert.Null(initial);

        _tick = 11;
        Assert.False(cached.TryGetValue(out _));
        _ = Assert.Throws<InvalidOperationException>(() => cached.Value);

        _ = cached.Update("value");
        Assert.Equal("value", cached.Value);
        _ = cached.Update(null);
        Assert.True(cached.TryGetValue(out var updated));
        Assert.Null(updated);
    }

    [Fact]
    public void ReadingANullThrowsByDefault()
    {
        var withUpdater = new CachedValue<string?>(() => null, updateInterval: 10);
        _ = Assert.Throws<InvalidOperationException>(() => withUpdater.TryGetValue(out _));
        _ = Assert.Throws<InvalidOperationException>(() => withUpdater.Value);

        var stored = new CachedValue<string?>(null, updated: true, updateInterval: 10);
        _ = Assert.Throws<InvalidOperationException>(() => stored.TryGetValue(out _));
        _ = Assert.Throws<InvalidOperationException>(() => stored.Value);

        var keyed = new CachedValues<string, string?>(updateInterval: 10);
        keyed.Add("key", () => null);
        _ = Assert.Throws<InvalidOperationException>(() => keyed.TryGetValue("key", out _));
    }

    [Fact]
    public void RaisedSignalMakesEveryValueThatFollowsItStale()
    {
        var runs = 0;
        var signal = new CacheSignal();
        var withUpdater = new CachedValue<int>(() => ++runs) { InvalidatedBy = signal };
        var stored = new CachedValue<int>(42, updated: true) { InvalidatedBy = signal };
        var unrelated = new CachedValue<int>(43, updated: true)
        {
            InvalidatedBy = new CacheSignal(),
        };
        Assert.Equal(1, withUpdater.Value);
        Assert.Equal(1, withUpdater.Value);
        Assert.True(stored.TryGetValue(out _));

        signal.Raise();
        signal.Raise();

        Assert.Equal(1, runs);
        Assert.Equal(2, withUpdater.Value);
        Assert.Equal(2, withUpdater.Value);
        Assert.False(stored.TryGetValue(out _));
        Assert.Equal(43, unrelated.Value);

        _ = stored.Update(44);
        Assert.Equal(44, stored.Value);
    }

    [Fact]
    public void ValueWithASignalStillGoesStaleAfterTheUpdateInterval()
    {
        var runs = 0;
        var cached = new CachedValue<int>(() => ++runs, updateInterval: 10)
        {
            InvalidatedBy = new CacheSignal(),
        };
        Assert.Equal(1, cached.Value);

        _tick = 10;
        Assert.Equal(1, cached.Value);

        _tick = 11;
        Assert.Equal(2, cached.Value);
    }

    [Fact]
    public void SignalRaisedWhileTheUpdaterRunsMakesItsValueStale()
    {
        var runs = 0;
        var signal = new CacheSignal();
        var cached = new CachedValue<int>(() =>
        {
            if (++runs == 1)
            {
                signal.Raise();
            }
            return runs;
        })
        {
            InvalidatedBy = signal,
        };

        Assert.Equal(1, cached.Value);
        Assert.Equal(2, cached.Value);
        Assert.Equal(2, cached.Value);
    }

    [Fact]
    public void ValueStaysStaleWhenTheUpdaterFailsAfterASignal()
    {
        var runs = 0;
        var signal = new CacheSignal();
        var cached = new CachedValue<int>(() =>
            ++runs == 2 ? throw new NotSupportedException() : runs
        )
        {
            InvalidatedBy = signal,
        };
        Assert.Equal(1, cached.Value);

        signal.Raise();

        _ = Assert.Throws<NotSupportedException>(() => cached.Value);
        Assert.Equal(3, cached.Value);
    }

    [Fact]
    public void OnlyRaisesAfterTheSignalIsSetCount()
    {
        var signal = new CacheSignal();
        signal.Raise();
        var cached = new CachedValue<int>(42, updated: true) { InvalidatedBy = signal };

        Assert.True(cached.TryGetValue(out _));
    }

    [Fact]
    public void ReplacingOrRemovingTheSignalKeepsAFreshValueFreshAndAStaleOneStale()
    {
        var signal = new CacheSignal();
        var fresh = new CachedValue<int>(1, updated: true) { InvalidatedBy = signal };
        fresh.InvalidatedBy = null;
        var replaced = new CachedValue<int>(2, updated: true) { InvalidatedBy = signal };
        var removed = new CachedValue<int>(3, updated: true) { InvalidatedBy = signal };

        signal.Raise();
        replaced.InvalidatedBy = new CacheSignal();
        removed.InvalidatedBy = null;

        Assert.Equal(1, fresh.Value);
        Assert.False(replaced.TryGetValue(out _));
        Assert.False(removed.TryGetValue(out _));
    }

    [Fact]
    public void ObsoleteInitialValueConstructorTreatsTheValueAsFresh()
    {
#pragma warning disable CS0618 // Verifies the behavior existing callers get
        var cached = new CachedValue<int>(42, updateInterval: 10);
#pragma warning restore CS0618

        Assert.True(cached.TryGetValue(out var value));
        Assert.Equal(42, value);
    }
}
