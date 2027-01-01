// CacheMeter.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Diagnostics;
using ilyvion.Laboratory.Collections;
using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory;

/// <summary>A cache that a <see cref="CacheMeter"/> can count the use of.</summary>
internal interface IMeteredCache
{
    /// <summary>The name that the mod has given the cache, if any.</summary>
    string? DebugName { get; }

    /// <summary>The mod's method that works out the values, if the cache knows one.</summary>
    MethodInfo? Updater { get; }
}

/// <summary>How much the caches with one name have been used.</summary>
/// <param name="Owner">The assembly of the mod that the caches belong to.</param>
/// <param name="Name">The name of the caches.</param>
/// <param name="Hits">How many times a cached value was used without updating it.</param>
/// <param name="Updates">How many times a value was updated.</param>
internal sealed record CacheUse(Assembly Owner, string Name, int Hits, int Updates);

/// <summary>
/// Counts how often caches answer from a cached value, and how often they are updated, from when it
/// is created. Caches of the same assembly with the same name are counted together. It works from
/// any thread, and doesn't keep the caches alive.
/// </summary>
/// <param name="getMilliseconds">
/// Gives the current time, in the unit of <see cref="Environment.TickCount"/>.
/// </param>
internal sealed class CacheMeter(Func<int> getMilliseconds)
{
    /// <summary>
    /// How long the meter counts after the last <see cref="KeepCurrent"/>, in milliseconds.
    /// </summary>
    internal const int Timeout = 10_000;

    private sealed class Counts(Assembly owner, string name)
    {
        internal readonly Assembly Owner = owner;
        internal readonly string Name = name;
        internal int Hits;
        internal int Updates;
    }

    // In a class of its own, because a static initializer in this one makes checking Current slower.
    private static class CacheTypes
    {
        internal static readonly HashSet<Type> All =
        [
            typeof(CacheMeter),
            typeof(CachedValue<>),
            typeof(CachedValues<,>),
            typeof(OwnerCache<,>),
            typeof(LruCache<,>),
        ];
    }

    /// <summary>
    /// The meter that caches report to, or <see langword="null"/> while nothing is counted, which
    /// has to stay cheap to check.
    /// </summary>
    internal static CacheMeter? Current { get; private set; }

    private readonly Lock _gate = new();
#if v1_6_OR_GREATER
    private readonly ConditionalWeakTable<IMeteredCache, Counts> _countsByCache = [];
#else
    private readonly ConditionalWeakTable<IMeteredCache, Counts> _countsByCache = new();
#endif
    private readonly Dictionary<(Assembly Owner, string Name), Counts> _countsBySource = [];
    private int _keptAt;

    /// <summary>
    /// Makes this the <see cref="Current"/> meter. It has to be called regularly for as long as the
    /// counts are wanted: a window isn't told when the game throws it away on leaving a save.
    /// </summary>
    internal void KeepCurrent()
    {
        _keptAt = getMilliseconds();
        Current = this;
    }

    /// <summary>Stops the counting, unless another meter has taken over.</summary>
    internal void Stop()
    {
        if (Current == this)
        {
            Current = null;
        }
    }

    internal void AddHit(IMeteredCache cache) => Add(cache, hits: 1, updates: 0);

    internal void AddUpdate(IMeteredCache cache) => Add(cache, hits: 0, updates: 1);

    /// <summary>The counts so far, for each name.</summary>
    internal List<CacheUse> GetUses()
    {
        lock (_gate)
        {
            return
            [
                .. _countsBySource.Values.Select(counts => new CacheUse(
                    counts.Owner,
                    counts.Name,
                    counts.Hits,
                    counts.Updates
                )),
            ];
        }
    }

    private void Add(IMeteredCache cache, int hits, int updates)
    {
        if (unchecked(getMilliseconds() - _keptAt) > Timeout)
        {
            Stop();
            return;
        }

        lock (_gate)
        {
            if (!_countsByCache.TryGetValue(cache, out var counts))
            {
                counts = GetCountsForSourceOf(cache);
                _countsByCache.Add(cache, counts);
            }
            counts.Hits += hits;
            counts.Updates += updates;
        }
    }

    private Counts GetCountsForSourceOf(IMeteredCache cache)
    {
        var method = cache.Updater ?? FindCallingMethod();
        var owner = (method?.Module ?? typeof(CacheMeter).Module).Assembly;
        var name = cache.DebugName ?? NameFor(cache, method);
        if (!_countsBySource.TryGetValue((owner, name), out var counts))
        {
            counts = new Counts(owner, name);
            _countsBySource.Add((owner, name), counts);
        }
        return counts;
    }

    /// <summary>Makes a name for a cache that the mod hasn't given one.</summary>
    /// <param name="cache">The cache.</param>
    /// <param name="method">
    /// The method that updates it or first used it. Without one, the cache is named after its type.
    /// </param>
    internal static string NameFor(IMeteredCache cache, MethodBase? method) =>
        method != null
            ? ReadableNameExtensions.GetNameForAllTypes(method)
            : ReadableNameExtensions.GetReadableTypeName(cache.GetType());

    /// <summary>Finds the method that is using a cache.</summary>
    private static MethodBase? FindCallingMethod()
    {
        var trace = new StackTrace(fNeedFileInfo: false);
        for (var i = 0; i < trace.FrameCount; i++)
        {
            // A method that is patched runs as a generated one, which has no type. On
            // 1.5 and 1.6, Harmony doesn't find a constructor that isn't patched.
            if (
                trace.GetFrame(i) is { } frame
                && (Harmony.GetOriginalMethodFromStackframe(frame) ?? frame.GetMethod())
                    is { DeclaringType: { } type } method
                && !CacheTypes.All.Contains(
                    type.IsGenericType ? type.GetGenericTypeDefinition() : type
                )
            )
            {
                return method;
            }
        }
        return null;
    }
}
