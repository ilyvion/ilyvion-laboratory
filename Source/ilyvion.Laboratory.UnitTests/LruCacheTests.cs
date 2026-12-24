// LruCacheTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.Collections;

namespace ilyvion.Laboratory.UnitTests;

public sealed class LruCacheTests
{
    [Fact]
    public static void SetThenTryGetValueReturnsStoredValue()
    {
        var cache = new LruCache<string, int>(2);
        cache.Set("a", 1);

        var found = cache.TryGetValue("a", out var value);

        Assert.True(found);
        Assert.Equal(1, value);
    }

    [Fact]
    public static void TryGetValueOnMissingKeyReturnsFalse()
    {
        var cache = new LruCache<string, int>(2);

        var found = cache.TryGetValue("missing", out _);

        Assert.False(found);
    }

    [Fact]
    public static void SettingBeyondCapacityEvictsLeastRecentlyUsedEntry()
    {
        // The whole point of LruCache over a full-clear cache: only the least-recently-used
        // entry is dropped, everything else survives.
        var cache = new LruCache<string, int>(2);
        cache.Set("a", 1);
        cache.Set("b", 2);

        cache.Set("c", 3);

        Assert.Equal(2, cache.Count);
        Assert.False(cache.ContainsKey("a"));
        Assert.True(cache.ContainsKey("b"));
        Assert.True(cache.ContainsKey("c"));
    }

    [Fact]
    public static void ReadingAnEntryProtectsItFromEviction()
    {
        var cache = new LruCache<string, int>(2);
        cache.Set("a", 1);
        cache.Set("b", 2);
        // Touch "a" so "b" becomes the least-recently-used entry instead.
        _ = cache.TryGetValue("a", out _);

        cache.Set("c", 3);

        Assert.True(cache.ContainsKey("a"));
        Assert.False(cache.ContainsKey("b"));
        Assert.True(cache.ContainsKey("c"));
    }

    [Fact]
    public static void SettingAnExistingKeyUpdatesItsValueAndRecency()
    {
        var cache = new LruCache<string, int>(2);
        cache.Set("a", 1);
        cache.Set("b", 2);

        cache.Set("a", 100);
        cache.Set("c", 3);

        Assert.Equal(2, cache.Count);
        _ = cache.TryGetValue("a", out var value);
        Assert.Equal(100, value);
        Assert.False(cache.ContainsKey("b"));
    }

    [Fact]
    public static void GetOrAddCallsFactoryOnlyOnFirstAccess()
    {
        var cache = new LruCache<string, int>(2);
        var calls = 0;

        var first = cache.GetOrAdd(
            "a",
            _ =>
            {
                calls++;
                return 1;
            }
        );
        var second = cache.GetOrAdd(
            "a",
            _ =>
            {
                calls++;
                return 2;
            }
        );

        Assert.Equal(1, first);
        Assert.Equal(1, second);
        Assert.Equal(1, calls);
    }

    [Fact]
    public static void RemoveDeletesEntryAndReturnsWhetherItExisted()
    {
        var cache = new LruCache<string, int>(2);
        cache.Set("a", 1);

        var removedExisting = cache.Remove("a");
        var removedMissing = cache.Remove("a");

        Assert.True(removedExisting);
        Assert.False(removedMissing);
        Assert.False(cache.ContainsKey("a"));
    }

    [Fact]
    public static void ClearRemovesAllEntries()
    {
        var cache = new LruCache<string, int>(2);
        cache.Set("a", 1);
        cache.Set("b", 2);

        cache.Clear();

        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public static void NonPositiveCapacityThrows() =>
        Assert.ThrowsAny<Exception>(() => _ = new LruCache<string, int>(0));
}
