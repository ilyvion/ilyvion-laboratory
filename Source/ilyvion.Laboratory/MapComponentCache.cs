// MapComponentCache.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Remembers the map component of type <typeparamref name="T"/> that was looked up last. That is
/// enough because lookups tend to come in runs for the same map.
/// </summary>
/// <typeparam name="T">The type of the component.</typeparam>
internal sealed class MapComponentCache<T> : IMapComponentCache
    where T : MapComponent
{
    internal static readonly MapComponentCache<T> Instance = new();

    // The component knows its map, so this one field is all there is to read and write, which makes
    // lookups from several threads safe.
    private T? _last;

    private MapComponentCache()
    {
        MapComponentCaches.Register(this);
    }

    internal T? Get(Map map)
    {
        var last = _last;
        if (last != null && last.map == map)
        {
            return last;
        }

        var component = map.GetComponent<T>();
        // While a save is being loaded, the game replaces the components that a map was created with.
        if (component != null && Scribe.mode == LoadSaveMode.Inactive)
        {
            _last = component;
        }
        return component;
    }

    void IMapComponentCache.Clear() => _last = null;
}

/// <summary>A cache that <see cref="MapComponentCaches"/> clears.</summary>
internal interface IMapComponentCache
{
    void Clear();
}

/// <summary>
/// All <see cref="MapComponentCache{T}"/>s. They are cleared when a map is removed or a game ends, so
/// that they don't keep the map in memory.
/// </summary>
internal static class MapComponentCaches
{
    private static readonly Lock gate = new();
    private static readonly List<IMapComponentCache> caches = [];

    internal static void Register(IMapComponentCache cache)
    {
        lock (gate)
        {
            caches.Add(cache);
        }
    }

    internal static void Clear()
    {
        lock (gate)
        {
            foreach (var cache in caches)
            {
                cache.Clear();
            }
        }
    }
}
