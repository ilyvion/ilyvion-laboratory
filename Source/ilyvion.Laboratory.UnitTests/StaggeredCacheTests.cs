// StaggeredCacheTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class StaggeredCacheTests : IDisposable
{
    private const int LoadTick = 12345;
    private const int Entries = 200;

    // A value is fresh for 100 ticks after the one it was updated on, so it is updated every 101.
    private const int Interval = 100;
    private const int Period = Interval + 1;

    private int _tick = LoadTick;
    private object _game = new();

    public StaggeredCacheTests()
    {
        CacheClock.CurrentTick = () => _tick;
        CacheClock.CurrentGame = () => _game;
    }

    public void Dispose()
    {
        CacheClock.ResetCurrentTick();
        CacheClock.ResetCurrentGame();
    }

    // Reads every entry of a cache at the current tick, and returns which ones were updated.
    private delegate List<int> ReadAll();

    private static ReadAll KeyedReader(CachedValues<int, int> cache)
    {
        List<int> updated = [];
        return () =>
        {
            updated.Clear();
            for (var i = 0; i < Entries; i++)
            {
                var key = i;
                _ = cache.GetOrAdd(
                    key,
                    () =>
                    {
                        updated.Add(key);
                        return key;
                    }
                );
            }
            return [.. updated];
        };
    }

    private static ReadAll OwnerReader(bool staggerUpdates)
    {
        List<int> updated = [];
        List<Boxed<int>> owners = [.. Enumerable.Range(0, Entries).Select(i => new Boxed<int>(i))];
        var cache = new OwnerCache<Boxed<int>, int>(
            owner =>
            {
                updated.Add(owner.Value);
                return owner.Value;
            },
            Interval,
            allowNull: false,
            staggerUpdates
        );
        return () =>
        {
            updated.Clear();
            foreach (var owner in owners)
            {
                _ = cache.GetValue(owner);
            }
            return [.. updated];
        };
    }

    private static ReadAll CreateReader(bool ownerCache, bool staggerUpdates) =>
        ownerCache
            ? OwnerReader(staggerUpdates)
            : KeyedReader(new CachedValues<int, int>(Interval, staggerUpdates));

    private List<List<int>> ReadEveryTick(ReadAll readAll, int ticks)
    {
        List<List<int>> updatesPerTick = [];
        for (var i = 0; i < ticks; i++)
        {
            _tick++;
            updatesPerTick.Add(readAll());
        }
        return updatesPerTick;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValuesFirstReadOnTheSameTickAreUpdatedOnDifferentTicks(bool ownerCache)
    {
        var readAll = CreateReader(ownerCache, staggerUpdates: true);
        Assert.Equal(Entries, readAll().Count);

        var updates = ReadEveryTick(readAll, 3 * Period);

        // 200 values over 101 ticks are 2 per tick when spread perfectly.
        Assert.InRange(updates.Max(updated => updated.Count), 1, 4);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryValueIsUpdatedOncePerInterval(bool ownerCache)
    {
        var readAll = CreateReader(ownerCache, staggerUpdates: true);
        _ = readAll();

        for (var period = 0; period < 3; period++)
        {
            var updated = ReadEveryTick(readAll, Period).SelectMany(updated => updated);

            Assert.Equal(Enumerable.Range(0, Entries), updated.OrderBy(entry => entry));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValuesUpdatedTogetherLaterAreSpreadAgain(bool ownerCache)
    {
        var readAll = CreateReader(ownerCache, staggerUpdates: true);
        _ = readAll();

        // Nothing reads the values for a while, such as while a window is closed.
        _tick += 10 * Period;
        Assert.Equal(Entries, readAll().Count);

        Assert.InRange(ReadEveryTick(readAll, Period).Max(updated => updated.Count), 1, 4);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValuesAreUpdatedTogetherWithoutStaggering(bool ownerCache)
    {
        var readAll = CreateReader(ownerCache, staggerUpdates: false);
        _ = readAll();

        var updates = ReadEveryTick(readAll, Period);

        Assert.All(updates.Take(Interval), Assert.Empty);
        Assert.Equal(Entries, updates[Interval].Count);
    }

    // A cache kept in a static field can have been used in an earlier game by only some of the
    // players of a multiplayer game, who must still update the same values on the same ticks.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateTicksDoNotDependOnEarlierGames(bool ownerCache)
    {
        var usedBefore = CreateReader(ownerCache, staggerUpdates: true);
        _ = usedBefore();
        _ = ReadEveryTick(usedBefore, 7);

        _game = new();
        _tick = LoadTick;
        _ = usedBefore();
        var updatesOfUsedBefore = ReadEveryTick(usedBefore, Period);

        _tick = LoadTick;
        var unused = CreateReader(ownerCache, staggerUpdates: true);
        _ = unused();
        Assert.Equal(ReadEveryTick(unused, Period), updatesOfUsedBefore);
    }

    [Fact]
    public void AddedAndStoredValuesAreStaggeredToo()
    {
        var added = new CachedValues<int, int>(Interval, staggerUpdates: true);
        var stored = new CachedValues<int, int>(Interval, staggerUpdates: true);
        var updates = 0;
        for (var i = 0; i < Entries; i++)
        {
            added.Add(i, () => ++updates);
            _ = added[i];
            stored.Update(i, i);
        }
        updates = 0;

        _tick += Period / 2;
        var stale = 0;
        for (var i = 0; i < Entries; i++)
        {
            _ = added[i];
            stale += stored.TryGetValue(i, out _) ? 0 : 1;
        }

        Assert.InRange(updates, 90, 110);
        Assert.InRange(stale, 90, 110);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void ValueIsFreshOnTheTickItWasUpdatedOnForAnyInterval(int updateInterval)
    {
        var cache = new CachedValues<int, int>(updateInterval, staggerUpdates: true);

        foreach (var tick in new[] { 0, 1, LoadTick, int.MaxValue })
        {
            _tick = tick;
            for (var i = 0; i < Entries; i++)
            {
                cache.Update(i, i);
                Assert.True(cache.TryGetValue(i, out _));
            }
        }
    }

    [Fact]
    public void NoValueIsFreshForLongerThanAShortInterval()
    {
        var cache = new CachedValues<int, int>(updateInterval: 1, staggerUpdates: true);
        for (var i = 0; i < Entries; i++)
        {
            cache.Update(i, i);
        }

        _tick += 2;

        Assert.All(Enumerable.Range(0, Entries), i => Assert.False(cache.TryGetValue(i, out _)));
    }

    [Fact]
    public void OwnerCacheRejectsANullUpdater() =>
        Assert.Throws<ArgumentNullException>(() =>
            new OwnerCache<Boxed<int>, int>(null!, Interval, allowNull: false, staggerUpdates: true)
        );
}
