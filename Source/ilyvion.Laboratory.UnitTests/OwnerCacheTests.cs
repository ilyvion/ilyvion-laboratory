// OwnerCacheTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class OwnerCacheTests : IDisposable
{
    private sealed class Owner(string name)
    {
        public string Name { get; } = name;

        public int Updates { get; set; }

        // Equal to every other owner, so that a cache comparing by equality mixes them up.
        public override bool Equals(object? obj) => obj is Owner;

        public override int GetHashCode() => 0;
    }

    private int _tick;
    private object _game = new();

    public OwnerCacheTests()
    {
        CacheClock.CurrentTick = () => _tick;
        CacheClock.CurrentGame = () => _game;
    }

    public void Dispose()
    {
        CacheClock.ResetCurrentTick();
        CacheClock.ResetCurrentGame();
    }

    private static OwnerCache<Owner, string> CountingCache() =>
        new(owner => $"{owner.Name} {++owner.Updates}", updateInterval: 10);

    [Fact]
    public void EachOwnerHasItsOwnValue()
    {
        var cache = CountingCache();
        var first = new Owner("first");
        var second = new Owner("second");

        Assert.Equal("first 1", cache.GetValue(first));
        Assert.Equal("second 1", cache.GetValue(second));
        Assert.Equal("first 1", cache.GetValue(first));
    }

    [Fact]
    public void ValueIsUpdatedOnlyWhenStale()
    {
        var cache = CountingCache();
        var owner = new Owner("owner");
        Assert.Equal("owner 1", cache.GetValue(owner));

        _tick = 10;
        Assert.Equal("owner 1", cache.GetValue(owner));

        _tick = 11;
        Assert.Equal("owner 2", cache.GetValue(owner));
        Assert.Equal("owner 2", cache.GetValue(owner));

        _game = new();
        _tick = 0;
        Assert.Equal("owner 3", cache.GetValue(owner));
    }

    [Fact]
    public void InvalidateMakesOnlyTheGivenOwnersValueStale()
    {
        var cache = CountingCache();
        var invalidated = new Owner("invalidated");
        var kept = new Owner("kept");
        cache.Invalidate(invalidated);
        _ = cache.GetValue(invalidated);
        _ = cache.GetValue(kept);

        cache.Invalidate(invalidated);

        Assert.Equal("invalidated 2", cache.GetValue(invalidated));
        Assert.Equal("kept 1", cache.GetValue(kept));
    }

    [Fact]
    public void ClearDropsEveryValue()
    {
        var cache = CountingCache();
        var first = new Owner("first");
        var second = new Owner("second");
        _ = cache.GetValue(first);
        _ = cache.GetValue(second);

        cache.Clear();

        Assert.Equal("first 2", cache.GetValue(first));
        Assert.Equal("second 2", cache.GetValue(second));
    }

    [Fact]
    public void NullIsCachedWhenAllowed()
    {
        var cache = new OwnerCache<Owner, string?>(
            owner =>
            {
                owner.Updates++;
                return null;
            },
            updateInterval: 10,
            allowNull: true
        );
        var owner = new Owner("owner");

        Assert.Null(cache.GetValue(owner));
        Assert.Null(cache.GetValue(owner));

        Assert.Equal(1, owner.Updates);
    }

    [Fact]
    public void ValueIsUpdatedAgainAfterTheUpdaterFailed()
    {
        var cache = new OwnerCache<Owner, string?>(owner =>
            ++owner.Updates switch
            {
                1 => null,
                2 => throw new NotSupportedException(),
                _ => "value",
            }
        );
        var owner = new Owner("owner");

        _ = Assert.Throws<InvalidOperationException>(() => cache.GetValue(owner));
        _ = Assert.Throws<NotSupportedException>(() => cache.GetValue(owner));
        Assert.Equal("value", cache.GetValue(owner));
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        var cache = CountingCache();

        _ = Assert.Throws<ArgumentNullException>(() => new OwnerCache<Owner, string>(null!));
        _ = Assert.Throws<ArgumentNullException>(() => cache.GetValue(null!));
        _ = Assert.Throws<ArgumentNullException>(() => cache.Invalidate(null!));
    }

    // Many owners, since the garbage collector can keep a few alive for reasons of its own.
    [Fact]
    public void OwnersAndTheirValuesCanBeGarbageCollected()
    {
        var cache = new OwnerCache<Owner, object>(_ => new object());
        List<System.WeakReference<object>> references = [];
        AddAndDropOwners(cache, references, 100);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.InRange(references.Count(reference => reference.TryGetTarget(out _)), 0, 20);
        GC.KeepAlive(cache);
    }

    [System.Runtime.CompilerServices.MethodImpl(
        System.Runtime.CompilerServices.MethodImplOptions.NoInlining
    )]
    private static void AddAndDropOwners(
        OwnerCache<Owner, object> cache,
        List<System.WeakReference<object>> references,
        int count
    )
    {
        for (var i = 0; i < count; i++)
        {
            var owner = new Owner("dropped");
            references.Add(new(owner));
            references.Add(new(cache.GetValue(owner)));
        }
    }
}
