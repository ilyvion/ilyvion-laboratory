// OwnerCache.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// A cache with one value per owner object, each of which stays fresh for a number of ticks after it
/// was last updated. Owners are held weakly; an owner's value goes away when the owner is garbage
/// collected, so there is nothing to clean up.
/// </summary>
/// <typeparam name="TOwner">The owner type, compared by reference.</typeparam>
/// <typeparam name="TValue">The value type.</typeparam>
/// <param name="updater">
/// Produces the value for an owner whenever it is read while stale. It is kept for as long as the
/// cache, so it should use the owner it is given and not capture one.
/// </param>
/// <param name="updateInterval">How many ticks a value stays fresh.</param>
/// <param name="allowNull">
/// Whether <paramref name="updater"/> can return <see langword="null"/>. If not, reading a value for
/// which it does throws. Use a nullable <typeparamref name="TValue"/> with this option.
/// </param>
[SinceVersion(0, 35, 0)]
[method: SinceVersion(0, 35, 0)]
public sealed class OwnerCache<TOwner, TValue>(
    Func<TOwner, TValue> updater,
    int updateInterval = CacheDefaults.UpdateInterval,
    bool allowNull = false
) : IMeteredCache
    where TOwner : class
{
    private readonly Func<TOwner, TValue> _updater =
        updater ?? throw new ArgumentNullException(nameof(updater));
    private readonly int _updateInterval = updateInterval;
    private readonly bool _allowNull = allowNull;

    // The values have no updater of their own, since it would hold a reference to the owner.
    private readonly WeakTable<TOwner, CachedValue<TValue>> _values = [];
    private readonly UpdateStagger? _stagger;

    /// <summary>
    /// Creates a cache that can spread the updates of its values over the ticks.
    /// </summary>
    /// <param name="updater">
    /// Produces the value for an owner whenever it is read while stale. It is kept for as long as
    /// the cache, so it should use the owner it is given and not capture one.
    /// </param>
    /// <param name="updateInterval">How many ticks a value stays fresh.</param>
    /// <param name="allowNull">
    /// Whether <paramref name="updater"/> can return <see langword="null"/>. If not, reading a value
    /// for which it does throws. Use a nullable <typeparamref name="TValue"/> with this option.
    /// </param>
    /// <param name="staggerUpdates">
    /// Whether values go stale at different ticks, even if they were updated on the same one, such
    /// as right after loading a save. A value then goes stale at a tick of its own in every
    /// interval, so it can be updated earlier than <paramref name="updateInterval"/> says, but
    /// never later.
    /// </param>
    [SinceVersion(0, 38, 0)]
    public OwnerCache(
        Func<TOwner, TValue> updater,
        int updateInterval,
        bool allowNull,
        bool staggerUpdates
    )
        : this(updater, updateInterval, allowNull)
    {
        _stagger = staggerUpdates ? new(updateInterval) : null;
    }

    /// <summary>
    /// The name of this cache in the mod health window, where caches of a mod with the same name are
    /// counted together. Without one, it is named after its updater. Set it before the cache is used.
    /// </summary>
    [SinceVersion(0, 36, 0)]
    public string? DebugName { get; set; }

    MethodInfo? IMeteredCache.Updater => _updater.Method;

    /// <summary>Gets the value for <paramref name="owner"/>, updating it first if it is stale.</summary>
    /// <param name="owner">The object the value belongs to.</param>
    /// <returns>the existing value if it is fresh, otherwise an updated one</returns>
    /// <exception cref="InvalidOperationException">
    /// The updater returned <see langword="null"/>, and the cache doesn't allow it.
    /// </exception>
    [SinceVersion(0, 35, 0)]
    public TValue GetValue(TOwner owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        if (!_values.TryGetValue(owner, out var cachedValue))
        {
            cachedValue = new(default!, updated: false, _updateInterval, _allowNull)
            {
                Container = this,
                Stagger = _stagger,
            };
            _values.Add(owner, cachedValue);
        }

        if (cachedValue.TryGetValue(out var value))
        {
            return value;
        }

        value = _updater(owner);
        return value == null && !_allowNull
            ? throw new InvalidOperationException("updater produced null value")
            : cachedValue.Update(value);
    }

    /// <summary>
    /// Makes the value for <paramref name="owner"/> stale, so that it is updated the next time it is
    /// read.
    /// </summary>
    /// <param name="owner">The object the value belongs to.</param>
    [SinceVersion(0, 35, 0)]
    public void Invalidate(TOwner owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        if (_values.TryGetValue(owner, out var cachedValue))
        {
            cachedValue.Invalidate();
        }
    }

    /// <summary>Removes the values of all owners.</summary>
    [SinceVersion(0, 35, 0)]
    public void Clear() => _values.Clear();
}
