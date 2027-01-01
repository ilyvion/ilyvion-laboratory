// CacheMeterTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Runtime.CompilerServices;
using ilyvion.Laboratory.Collections;

namespace ilyvion.Laboratory.UnitTests;

public sealed class CacheMeterTests : CoroutineTestBase
{
    private static readonly Assembly Own = typeof(CacheMeterTests).Assembly;

    private int _tick;
    private int _milliseconds;
    private readonly object _game = new();
    private readonly CacheMeter _meter;

    public CacheMeterTests()
    {
        CacheClock.CurrentTick = () => _tick;
        CacheClock.CurrentGame = () => _game;
        _meter = new CacheMeter(() => _milliseconds);
    }

    /// <summary>Counts while <paramref name="action"/> runs.</summary>
    private void Measure(Action action)
    {
        _meter.KeepCurrent();
        try
        {
            action();
        }
        finally
        {
            _meter.Stop();
        }
    }

    private void AssertCounted(string name, int hits, int updates) =>
        Assert.Equal([new CacheUse(Own, name, hits, updates)], _meter.GetUses());

    private static int WorkOut() => 1;

    [Fact]
    public void AValueWithAnUpdaterIsNamedAfterIt()
    {
        var cached = new CachedValue<int>(WorkOut, updateInterval: 10);

        Measure(() =>
        {
            _ = cached.Value;
            _ = cached.Value;
            _ = cached.Value;
            _tick = 11;
            _ = cached.Value;
        });

        AssertCounted("CacheMeterTests.WorkOut", hits: 2, updates: 2);
    }

    [Fact]
    public void NothingIsCountedWithoutAMeter()
    {
        var cached = new CachedValue<int>(WorkOut);
        _ = cached.Value;
        Measure(() => { });
        _ = cached.Value;

        Assert.Empty(_meter.GetUses());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool TryRead(CachedValue<int> cached) => cached.TryGetValue(out _);

    [Fact]
    public void AValueWithoutAnUpdaterIsNamedAfterItsFirstUser()
    {
        var cached = new CachedValue<int>(0, updated: true, updateInterval: 10);

        Measure(() =>
        {
            Assert.True(TryRead(cached));
            _tick = 11;
            Assert.False(TryRead(cached));
            _ = cached.Update(2);
        });

        AssertCounted("CacheMeterTests.TryRead", hits: 1, updates: 1);
    }

    private static class Generic<T>
    {
        internal static int WorkOut() => typeof(T).Name.Length;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int Read(CachedValue<int> cached) => cached.Value + typeof(T).Name.Length;
    }

    [Fact]
    public void ValuesOfAGenericClassAreCountedTogetherForAllItsTypes()
    {
        CachedValue<int>[] updated = [new(Generic<int>.WorkOut), new(Generic<string>.WorkOut)];
        CachedValue<int>[] read = [new(0, updated: true), new(0, updated: true)];

        Measure(() =>
        {
            _ = updated.Sum(cached => cached.Value);
            _ = Generic<int>.Read(read[0]);
            _ = Generic<string>.Read(read[1]);
        });

        Assert.Equal(
            [
                new CacheUse(Own, "Generic<>.WorkOut", Hits: 0, Updates: 2),
                new CacheUse(Own, "Generic<>.Read", Hits: 2, Updates: 0),
            ],
            _meter.GetUses()
        );
    }

    [Fact]
    public void ACacheThatNoMethodIsKnownForIsNamedAfterItsTypeAsInCode() =>
        Assert.Equal(
            "LruCache<string, int?>",
            CacheMeter.NameFor(new LruCache<string, int?>(1), method: null)
        );

    [Fact]
    public void AValueFirstUsedInACoroutineIsNamedAfterTheCoroutine()
    {
        var cached = new CachedValue<int>(0, updated: true);

        Coroutine Reads()
        {
            _ = cached.Value;
            yield return ResumeImmediately.Singleton;
        }
        Measure(() => Reads().RunImmediatelyToCompletion(out _));

        AssertCounted("CacheMeterTests.Reads", hits: 1, updates: 0);
    }

    private sealed class ReadsInConstructor
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal ReadsInConstructor(CachedValue<int> cached)
        {
            _ = cached.Value;
        }
    }

    // On 1.5 and 1.6, Harmony doesn't find a constructor that isn't patched, so the value used to
    // be named after what called the constructor.
    [Fact]
    public void AValueFirstUsedInAConstructorIsNamedAfterTheConstructor()
    {
        var cached = new CachedValue<int>(0, updated: true);

        Measure(() => _ = new ReadsInConstructor(cached));

        AssertCounted("ReadsInConstructor constructor", hits: 1, updates: 0);
    }

    private static class ReadsInStaticConstructor
    {
        static ReadsInStaticConstructor()
        {
            _ = new CachedValue<int>(0, updated: true).Value;
        }
    }

    [Fact]
    public void AValueFirstUsedInAStaticConstructorIsNamedAfterTheConstructor()
    {
        Measure(() =>
            RuntimeHelpers.RunClassConstructor(typeof(ReadsInStaticConstructor).TypeHandle)
        );

        AssertCounted("ReadsInStaticConstructor static constructor", hits: 1, updates: 1);
    }

    // The value had to be worked out to create it, so replacing a stale one is an update too.
    [Fact]
    public void CreatingAValueThatIsFreshIsAnUpdate()
    {
        Measure(() =>
        {
            for (var i = 0; i < 3; i++)
            {
                var cached = new CachedValue<int>(i, updated: true) { DebugName = "replaced" };
                _ = cached.Value;
            }
            _ = new CachedValue<int>(0, updated: false) { DebugName = "replaced" }.Update(1);
        });

        AssertCounted("replaced", hits: 3, updates: 4);
    }

    // Each entry would otherwise be named after its own updater or user.
    [Fact]
    public void TheEntriesOfAKeyedCacheAreCountedTogether()
    {
        var cache = new CachedValues<string, int>() { DebugName = "keyed" };

        Measure(() =>
        {
            cache.Add("added", WorkOut);
            _ = cache["added"];
            _ = cache["added"];
            cache.Update("updated", 1);
            _ = cache["updated"];
            _ = cache["missing"];
            _ = cache.GetOrAdd("got", () => 2);
            _ = cache.GetOrAdd("got", () => 2);
        });

        AssertCounted("keyed", hits: 3, updates: 3);
    }

    [Fact]
    public void TheValuesOfAllOwnersAreCountedTogether()
    {
        var cache = new OwnerCache<object, int>(_ => WorkOut());
        object[] owners = [new(), new()];

        Measure(() =>
        {
            foreach (var owner in owners.Concat(owners))
            {
                _ = cache.GetValue(owner);
            }
        });

        AssertCounted(
            $"CacheMeterTests.{nameof(TheValuesOfAllOwnersAreCountedTogether)}",
            hits: 2,
            updates: 2
        );
    }

    [Fact]
    public void AnLruCacheIsUpdatedWhenAValueIsStored()
    {
        var cache = new LruCache<string, int>(1) { DebugName = "lru" };

        Measure(() =>
        {
            _ = cache.GetOrAdd("a", _ => 1);
            _ = cache.GetOrAdd("a", _ => 1);
            _ = cache.GetOrAdd("b", _ => 1);
            _ = cache.TryGetValue("a", out _);
        });

        AssertCounted("lru", hits: 1, updates: 2);
    }

    private static Coroutine WorkOutSlowly(AnyBoxed<int> result)
    {
        yield return ResumeImmediately.Singleton;
        result.Value = 1;
    }

    // While the update is in progress, asking for one is neither.
    [Fact]
    public void AMultiTickValueCountsTheRequestsThatNeedNoUpdate() =>
        WithScheduler(scheduler =>
        {
            var cached = new MultiTickCachedValue<int>(0, WorkOutSlowly, updateInterval: 10);

            Measure(() =>
            {
                var handle = cached.DoUpdateIfNeeded()!;
                _ = cached.DoUpdateIfNeeded();
                for (var i = 0; i < 10 && !handle.IsCompleted; i++)
                {
                    scheduler.Tick();
                }
                Assert.Equal(1, cached.Value);
                Assert.Null(cached.DoUpdateIfNeeded());
                Assert.Null(cached.DoUpdateIfNeeded());
            });

            AssertCounted("CacheMeterTests.WorkOutSlowly", hits: 2, updates: 1);
        });

    // The game can throw the window away without closing it.
    [Fact]
    public void TheCountingEndsWhenTheMeterIsNoLongerKept()
    {
        var cached = new CachedValue<int>(0, updated: true) { DebugName = "kept" };

        Measure(() =>
        {
            _milliseconds = CacheMeter.Timeout;
            _ = cached.Value;
            Assert.Same(_meter, CacheMeter.Current);

            _milliseconds++;
            _ = cached.Value;
            Assert.Null(CacheMeter.Current);

            _meter.KeepCurrent();
            _ = cached.Value;
        });

        AssertCounted("kept", hits: 2, updates: 0);
    }

    [Fact]
    public void StoppingAMeterLeavesTheOneThatTookOverRunning()
    {
        var other = new CacheMeter(() => 0);
        Measure(() =>
        {
            other.Stop();
            Assert.Same(_meter, CacheMeter.Current);
        });
        Assert.Null(CacheMeter.Current);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference UseNewCache()
    {
        var cached = new CachedValue<int>(0, updated: true) { DebugName = "collected" };
        _ = cached.Value;
        return new WeakReference(cached);
    }

    // Mono's garbage collector is conservative, so there a reference left on the stack can keep it.
    [Fact]
    public void ACacheIsNotKeptAliveButItsCountsAre() =>
        Measure(() =>
        {
            var references = Enumerable.Range(0, 100).Select(_ => UseNewCache()).ToList();

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.Contains(references, reference => !reference.IsAlive);
            AssertCounted("collected", hits: 100, updates: 100);
        });
}
