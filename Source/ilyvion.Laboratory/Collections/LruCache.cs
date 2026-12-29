// LruCache.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.Collections;

/// <summary>
/// A bounded cache keyed by <typeparamref name="TKey"/> that evicts the least-recently-used
/// entry once <see cref="Capacity"/> is reached.
/// </summary>
/// <remarks>Not thread-safe.</remarks>
[SinceVersion(0, 23, 0)]
public sealed class LruCache<TKey, TValue> : IMeteredCache
    where TKey : notnull
{
    private readonly Dictionary<TKey, LinkedListNode<(TKey Key, TValue Value)>> _map;
    private readonly LinkedList<(TKey Key, TValue Value)> _order = new();

    /// <summary>
    /// The name of this cache in the mod health window, where caches of a mod with the same name are
    /// counted together. Without one, it is named after the method that uses it first while that
    /// window is open. Set it before the cache is used.
    /// </summary>
    [SinceVersion(0, 36, 0)]
    public string? DebugName { get; set; }

    MethodInfo? IMeteredCache.Updater => null;

    /// <summary>
    /// Initializes a new instance of the <see cref="LruCache{TKey, TValue}"/> class.
    /// </summary>
    /// <param name="capacity">Maximum number of entries the cache holds. Must be positive.</param>
    [SinceVersion(0, 23, 0)]
    public LruCache(int capacity)
        : this(capacity, EqualityComparer<TKey>.Default) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="LruCache{TKey, TValue}"/> class.
    /// </summary>
    /// <param name="capacity">Maximum number of entries the cache holds. Must be positive.</param>
    /// <param name="comparer">The equality comparer used to compare keys.</param>
    [SinceVersion(0, 23, 0)]
    public LruCache(int capacity, IEqualityComparer<TKey> comparer)
    {
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capacity),
                capacity,
                "Capacity must be positive."
            );
        }

        Capacity = capacity;
        _map = new Dictionary<TKey, LinkedListNode<(TKey Key, TValue Value)>>(comparer);
    }

    /// <summary>
    /// Maximum number of entries the cache holds before it starts evicting the
    /// least-recently-used entry.
    /// </summary>
    [SinceVersion(0, 23, 0)]
    public int Capacity { get; }

    /// <summary>
    /// Current number of entries in the cache.
    /// </summary>
    [SinceVersion(0, 23, 0)]
    public int Count => _map.Count;

    /// <summary>
    /// Attempts to get the value associated with <paramref name="key"/>, marking it as the
    /// most-recently-used entry if found.
    /// </summary>
    /// <param name="key">The key to look up.</param>
    /// <param name="value">The associated value, if found.</param>
    /// <returns><see langword="true"/> if <paramref name="key"/> was found; otherwise <see langword="false"/>.</returns>
    [SinceVersion(0, 23, 0)]
    public bool TryGetValue(TKey key, out TValue value)
    {
        if (_map.TryGetValue(key, out var node))
        {
            _order.Remove(node);
            _order.AddFirst(node);
            value = node.Value.Value;
            CacheMeter.Current?.AddHit(this);
            return true;
        }

        value = default!;
        return false;
    }

    /// <summary>
    /// Determines whether the cache contains <paramref name="key"/>, without affecting its
    /// recency.
    /// </summary>
    /// <param name="key">The key to look up.</param>
    [SinceVersion(0, 23, 0)]
    public bool ContainsKey(TKey key) => _map.ContainsKey(key);

    /// <summary>
    /// Adds or updates the value associated with <paramref name="key"/>, marking it as the
    /// most-recently-used entry. If the cache is at <see cref="Capacity"/> and <paramref name="key"/>
    /// is not already present, the least-recently-used entry is evicted first.
    /// </summary>
    /// <param name="key">The key to add or update.</param>
    /// <param name="value">The value to associate with <paramref name="key"/>.</param>
    [SinceVersion(0, 23, 0)]
    public void Set(TKey key, TValue value)
    {
        if (_map.TryGetValue(key, out var existing))
        {
            _order.Remove(existing);
            _ = _map.Remove(key);
        }
        else if (_map.Count >= Capacity)
        {
            var leastRecentlyUsed = _order.Last;
            if (leastRecentlyUsed != null)
            {
                _order.RemoveLast();
                _ = _map.Remove(leastRecentlyUsed.Value.Key);
            }
        }

        var node = new LinkedListNode<(TKey Key, TValue Value)>((key, value));
        _order.AddFirst(node);
        _map[key] = node;
        CacheMeter.Current?.AddUpdate(this);
    }

    /// <summary>
    /// Gets the value associated with <paramref name="key"/>, adding it via <paramref name="valueFactory"/>
    /// first if it isn't already present. Either way, the entry is marked as the most-recently-used one.
    /// </summary>
    /// <param name="key">The key to look up.</param>
    /// <param name="valueFactory">Produces the value to store when <paramref name="key"/> isn't already present.</param>
    [SinceVersion(0, 23, 0)]
    public TValue GetOrAdd(TKey key, Func<TKey, TValue> valueFactory)
    {
        ArgumentNullException.ThrowIfNull(valueFactory);

        if (TryGetValue(key, out var value))
        {
            return value;
        }

        value = valueFactory(key);
        Set(key, value);
        return value;
    }

    /// <summary>
    /// Removes <paramref name="key"/> from the cache, if present.
    /// </summary>
    /// <param name="key">The key to remove.</param>
    /// <returns><see langword="true"/> if <paramref name="key"/> was present and removed; otherwise <see langword="false"/>.</returns>
    [SinceVersion(0, 23, 0)]
    public bool Remove(TKey key)
    {
        if (_map.TryGetValue(key, out var node))
        {
            _order.Remove(node);
            _ = _map.Remove(key);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Removes all entries from the cache.
    /// </summary>
    [SinceVersion(0, 23, 0)]
    public void Clear()
    {
        _map.Clear();
        _order.Clear();
    }
}
