// Cache.cs
// Copyright (c) 2024, 2026–2027 Alexander Krivács Schrøder

// Parts of the code:
// Copyright Karel Kroeze, 2018-2020

using System.Diagnostics.CodeAnalysis;
using ilyvion.Laboratory.Coroutines;

namespace ilyvion.Laboratory;

/// <summary>
/// Indirection point for the current game and its tick, used by <see cref="CachedValue{T}"/> and
/// <see cref="MultiTickCachedValue{T}"/> instead of <see cref="Current.Game"/> and
/// <see cref="TickManager.TicksGame"/> so tests can substitute a controllable clock.
/// </summary>
internal static class CacheClock
{
    internal static Func<int> CurrentTick { get; set; } = () => Find.TickManager.TicksGame;

    internal static Func<object?> CurrentGame { get; set; } = () => Current.Game;

    // Weak, so that a game that has been left can be garbage collected.
    private static System.WeakReference<object>? lastSeenGame;
    private static int lastGameId;

    /// <summary>
    /// A number identifying the current game. Ticks are only comparable when they were read under
    /// the same id.
    /// </summary>
    /// <returns>the id of the current game, or 0 if there is none</returns>
    internal static int GetCurrentGameId()
    {
        var game = CurrentGame();
        if (game == null)
        {
            return 0;
        }

        if (
            lastSeenGame == null
            || !lastSeenGame.TryGetTarget(out var lastGame)
            || !ReferenceEquals(lastGame, game)
        )
        {
            lastGameId++;
            lastSeenGame = new(game);
        }
        return lastGameId;
    }

    // Null when there is no tick manager yet (e.g. a value constructed at the main menu).
    internal static int? TryGetCurrentTick()
    {
        try
        {
            return CurrentTick();
        }
        catch (NullReferenceException)
        {
            return null;
        }
    }

    internal static void ResetCurrentTick() => CurrentTick = () => Find.TickManager.TicksGame;

    internal static void ResetCurrentGame() => CurrentGame = () => Current.Game;
}

internal static class CacheDefaults
{
    /// <summary>How many ticks a cached value stays fresh by default.</summary>
    internal const int UpdateInterval = 250;
}

/// <summary>
/// A keyed collection of <see cref="CachedValue{T}"/>s. A stale entry stays in the collection until
/// it is removed with <see cref="Remove"/>, <see cref="RemoveWhere"/> or <see cref="Clear"/>.
/// </summary>
[SinceVersion(0, 5, 0)]
[method: SinceVersion(0, 5, 0)]
public class CachedValues<TKey, TValue>(int updateInterval = CacheDefaults.UpdateInterval)
    : IMeteredCache
    where TKey : notnull
{
    private readonly Dictionary<TKey, CachedValue<TValue>> _cacheEntries = [];
    private readonly int updateInterval = updateInterval;
    private readonly UpdateStagger? _stagger;

    /// <summary>
    /// Creates a cache that can spread the updates of its entries over the ticks.
    /// </summary>
    /// <param name="updateInterval">How many ticks an entry stays fresh.</param>
    /// <param name="staggerUpdates">
    /// Whether entries go stale at different ticks, even if they were updated on the same one, such
    /// as right after loading a save. An entry then goes stale at a tick of its own in every
    /// interval, so it can be updated earlier than <paramref name="updateInterval"/> says, but
    /// never later.
    /// </param>
    [SinceVersion(0, 38, 0)]
    public CachedValues(int updateInterval, bool staggerUpdates)
        : this(updateInterval)
    {
        _stagger = staggerUpdates ? new(updateInterval) : null;
    }

    /// <summary>
    /// The name of this cache in the mod health window, where caches of a mod with the same name are
    /// counted together. Without one, it is named after the method that uses it first while that
    /// window is open. Set it before the cache is used.
    /// </summary>
    [SinceVersion(0, 36, 0)]
    public string? DebugName { get; set; }

    MethodInfo? IMeteredCache.Updater => null;

    /// <summary>The number of entries, including stale ones.</summary>
    [SinceVersion(0, 33, 0)]
    public int Count => _cacheEntries.Count;

    [SinceVersion(0, 5, 0)]
    public TValue? this[TKey index]
    {
        get
        {
            _ = TryGetValue(index, out var value);
            return value;
        }
        set
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            Update(index, value);
        }
    }

    [SinceVersion(0, 5, 0)]
    public void Add(TKey key, Func<TValue> updater)
    {
        ArgumentNullException.ThrowIfNull(updater);

        _cacheEntries.Add(key, CreateEntry(updater));
    }

    [SinceVersion(0, 5, 0)]
    public bool TryGetValue(TKey key, [NotNullWhen(true)] out TValue? value)
    {
        if (
            _cacheEntries.TryGetValue(key, out var cacheEntry)
            && cacheEntry.TryGetValue(out var cached)
        )
        {
            // The entries don't allow null, so reading one throws instead of returning null.
            value = cached!;
            return true;
        }

        value = default;
        return false;
    }

    [SinceVersion(0, 5, 0)]
    public void Update(TKey key, TValue value)
    {
        if (_cacheEntries.TryGetValue(key, out var cachedValue))
        {
            _ = cachedValue.Update(value);
        }
        else
        {
            var cacheEntry = new CachedValue<TValue>(value, updated: false, updateInterval)
            {
                Container = this,
                Stagger = _stagger,
            };
            _ = cacheEntry.Update(value);
            _cacheEntries.Add(key, cacheEntry);
        }
    }

    [SinceVersion(0, 5, 0)]
    public void Invalidate(TKey key)
    {
        if (_cacheEntries.TryGetValue(key, out var cachedValue))
        {
            cachedValue.Invalidate();
        }
    }

    /// <summary>
    /// Whether there is an entry for <paramref name="key"/>, fresh or stale. Never runs its updater.
    /// </summary>
    /// <param name="key">The key to look up.</param>
    [SinceVersion(0, 33, 0)]
    public bool ContainsKey(TKey key) => _cacheEntries.ContainsKey(key);

    /// <summary>
    /// Gets the value for <paramref name="key"/>. If there is no entry for it, or only a stale one
    /// without an updater, an entry using <paramref name="updater"/> is stored first.
    /// </summary>
    /// <param name="key">The key to look up.</param>
    /// <param name="updater">
    /// Produces the value, now and whenever the entry is stale. Ignored if the existing entry is
    /// fresh or has an updater of its own.
    /// </param>
    /// <returns>the existing value if it is fresh, otherwise an updated one</returns>
    [SinceVersion(0, 33, 0)]
    public TValue GetOrAdd(TKey key, Func<TValue> updater)
    {
        ArgumentNullException.ThrowIfNull(updater);

        if (TryGetValue(key, out var existing))
        {
            return existing;
        }

        var cacheEntry = CreateEntry(updater);
        var value = cacheEntry.Value;
        _cacheEntries[key] = cacheEntry;
        return value;
    }

    private CachedValue<TValue> CreateEntry(Func<TValue> updater) =>
        new(updater, updateInterval) { Container = this, Stagger = _stagger };

    /// <summary>Removes the entry for <paramref name="key"/>, if there is one.</summary>
    /// <param name="key">The key to remove.</param>
    /// <returns>whether there was an entry to remove</returns>
    [SinceVersion(0, 33, 0)]
    public bool Remove(TKey key) => _cacheEntries.Remove(key);

    /// <summary>
    /// Removes the entries whose key matches <paramref name="match"/>, fresh or stale. Never runs
    /// their updaters.
    /// </summary>
    /// <param name="match">Whether to remove the entry for a key.</param>
    /// <returns>how many entries were removed</returns>
    [SinceVersion(0, 34, 0)]
    public int RemoveWhere(Predicate<TKey> match)
    {
        ArgumentNullException.ThrowIfNull(match);

        // .NET Framework doesn't allow removing from a dictionary while enumerating it.
        List<TKey>? matchingKeys = null;
        foreach (var key in _cacheEntries.Keys)
        {
            if (match(key))
            {
                (matchingKeys ??= []).Add(key);
            }
        }

        if (matchingKeys == null)
        {
            return 0;
        }

        foreach (var key in matchingKeys)
        {
            _ = _cacheEntries.Remove(key);
        }
        return matchingKeys.Count;
    }

    /// <summary>Removes all entries.</summary>
    [SinceVersion(0, 33, 0)]
    public void Clear() => _cacheEntries.Clear();
}

/// <summary>
/// A value that stays fresh for a number of ticks after it was last updated, or until its
/// <see cref="InvalidatedBy"/> signal is raised. A value from another game is always stale, so an
/// instance can be kept across games.
/// </summary>
/// <remarks>
/// Reading a fresh value that is <see langword="null"/> throws an
/// <see cref="InvalidOperationException"/>, unless the instance was created with
/// <c>allowNull: true</c>. Use a nullable <typeparamref name="T"/> with that option.
/// </remarks>
[SinceVersion(0, 5, 0)]
public class CachedValue<T> : IMeteredCache
{
    private readonly int _updateInterval;
    private readonly bool _allowNull;
    private readonly Func<T>? _updater;
    private T? _cached;
    private int? _lastUpdateTick;

    // The game _lastUpdateTick belongs to.
    private int _gameId;

    // The signal's raise count that _cached is up to date with.
    private int _signalCount;

    // Whether a CacheMeter still has to count the initial value as an update. It can't be counted
    // in the constructor, where the name and container aren't set yet.
    private bool _hasUncountedInitial;

    /// <summary>The cache that this value is a part of, which its use is counted for.</summary>
    internal IMeteredCache? Container { get; init; }

    /// <summary>
    /// Makes this value go stale at other ticks than the rest of its <see cref="Container"/>.
    /// </summary>
    internal UpdateStagger? Stagger { get; init; }

    // This value's offset from Stagger, and the game it belongs to.
    private int _staggerOffset;
    private int _staggerGameId;

    /// <summary>
    /// The name of this cache in the mod health window, where caches of a mod with the same name are
    /// counted together. Without one, it is named after its updater, or if it has none, the
    /// method that uses it first while that window is open. Set it before the cache is used.
    /// </summary>
    [SinceVersion(0, 36, 0)]
    public string? DebugName { get; set; }

    MethodInfo? IMeteredCache.Updater => _updater?.Method;

    /// <summary>
    /// A signal that makes the value stale when it is raised, even within the update interval. The
    /// value still goes stale after the update interval when the signal isn't raised.
    /// </summary>
    /// <remarks>
    /// Only raises after this is set count. A raise while the updater runs makes the value it
    /// produces stale, but <see cref="Update(T)"/> makes the value fresh regardless of any raise
    /// before the call.
    /// </remarks>
    [SinceVersion(0, 35, 0)]
    public CacheSignal? InvalidatedBy
    {
        get;
        set
        {
            // Replacing a signal that was raised must not make the value fresh again.
            if (IsSignalRaised)
            {
                Invalidate();
            }
            field = value;
            _signalCount = CurrentSignalCount;
        }
    }

    private int CurrentSignalCount => InvalidatedBy?.RaiseCount ?? 0;

    private bool IsSignalRaised => _signalCount != CurrentSignalCount;

    /// <summary>
    /// Creates a cached value holding <paramref name="initial"/>.
    /// </summary>
    /// <param name="initial">The value held until the first update.</param>
    /// <param name="updated">
    /// Whether <paramref name="initial"/> is fresh (a real value, valid for
    /// <paramref name="updateInterval"/> ticks) or stale (a placeholder; the first
    /// <see cref="TryGetValue"/> reports a miss so the caller computes and stores the real value).
    /// </param>
    /// <param name="updateInterval">How many ticks a value stays fresh.</param>
    [SinceVersion(0, 25, 0)]
    public CachedValue(T initial, bool updated, int updateInterval = CacheDefaults.UpdateInterval)
        : this(initial, updated, updateInterval, allowNull: false) { }

    /// <summary>
    /// Creates a cached value holding <paramref name="initial"/>, which can allow
    /// <see langword="null"/> as a value.
    /// </summary>
    /// <param name="initial">The value held until the first update.</param>
    /// <param name="updated">
    /// Whether <paramref name="initial"/> is fresh (a real value, valid for
    /// <paramref name="updateInterval"/> ticks) or stale (a placeholder; the first
    /// <see cref="TryGetValue"/> reports a miss so the caller computes and stores the real value).
    /// </param>
    /// <param name="updateInterval">How many ticks a value stays fresh.</param>
    /// <param name="allowNull">
    /// Whether <see langword="null"/> can be read as a fresh value. If not, reading it throws.
    /// </param>
    [SinceVersion(0, 35, 0)]
    public CachedValue(T initial, bool updated, int updateInterval, bool allowNull)
    {
        _updateInterval = updateInterval;
        _allowNull = allowNull;
        _cached = initial;
        _lastUpdateTick = updated ? CacheClock.TryGetCurrentTick() : null;
        _gameId = CacheClock.GetCurrentGameId();
        _hasUncountedInitial = updated && CacheMeter.Current != null;
    }

    [SinceVersion(0, 5, 0)]
    public CachedValue(Func<T>? updater, int updateInterval = CacheDefaults.UpdateInterval)
        : this(updater, updateInterval, allowNull: false) { }

    /// <summary>
    /// Creates a stale cached value that <paramref name="updater"/> updates when it is read, which
    /// can allow <see langword="null"/> as a value.
    /// </summary>
    /// <param name="updater">Produces the value whenever it is read while stale.</param>
    /// <param name="updateInterval">How many ticks a value stays fresh.</param>
    /// <param name="allowNull">
    /// Whether <see langword="null"/> can be read as a fresh value. If not, reading it throws.
    /// </param>
    [SinceVersion(0, 35, 0)]
    public CachedValue(Func<T>? updater, int updateInterval, bool allowNull)
    {
        _updateInterval = updateInterval;
        _allowNull = allowNull;
        _updater = updater;
        _lastUpdateTick = null;
    }

    [SinceVersion(0, 5, 0)]
    public T Value =>
        TryGetValue(out var value)
            ? value
            : throw new InvalidOperationException(
                "get_Value() on a CachedValue that is out of date, and has no updater."
            );

    /// <summary>
    /// Gets the value if it is fresh, or an updated one if there is an updater.
    /// </summary>
    /// <param name="value">
    /// The value. It can only be <see langword="null"/> on success if the instance allows null.
    /// </param>
    /// <returns>whether there is a fresh value</returns>
    [SinceVersion(0, 5, 0)]
    public bool TryGetValue([MaybeNullWhen(false)] out T value)
    {
        if (
            _lastUpdateTick.HasValue
            && !IsSignalRaised
            && _gameId == CacheClock.GetCurrentGameId()
            && IsWithinInterval(_lastUpdateTick.Value, CacheClock.CurrentTick())
        )
        {
            if (_cached == null && !_allowNull)
            {
                throw new InvalidOperationException("_cached was null");
            }
            value = _cached!;
            if (CacheMeter.Current is { } meter)
            {
                CountInitial(meter);
                meter.AddHit(Container ?? this);
            }
            return true;
        }

        if (_updater != null)
        {
            value = Update();
            return value != null || _allowNull
                ? true
                : throw new InvalidOperationException("updater produced null value");
        }

        if (CacheMeter.Current is { } currentMeter)
        {
            CountInitial(currentMeter);
        }
        _cached = default;
        value = default;
        return false;
    }

    private bool IsWithinInterval(int updateTick, int tick) =>
        tick - updateTick <= _updateInterval
        && Stagger?.IsStale(_staggerOffset, updateTick, tick) != true;

    [SinceVersion(0, 5, 0)]
    public T Update(T value)
    {
        _cached = value;
        _lastUpdateTick = CacheClock.CurrentTick();
        _gameId = CacheClock.GetCurrentGameId();
        _signalCount = CurrentSignalCount;
        if (Stagger != null && _staggerGameId != _gameId)
        {
            _staggerOffset = Stagger.NextOffset(_gameId);
            _staggerGameId = _gameId;
        }
        if (CacheMeter.Current is { } meter)
        {
            CountInitial(meter);
            meter.AddUpdate(Container ?? this);
        }
        return _cached;
    }

    private void CountInitial(CacheMeter meter)
    {
        if (_hasUncountedInitial)
        {
            _hasUncountedInitial = false;
            meter.AddUpdate(Container ?? this);
        }
    }

    [SinceVersion(0, 5, 0)]
    public T Update()
    {
        if (_updater == null)
        {
            throw new InvalidOperationException(
                $"Calling {nameof(Update)}() on a {nameof(CachedValue<>)} without an updater"
            );
        }

        // Read before the updater runs, which can miss a change signalled while it does.
        var signalCount = CurrentSignalCount;
        var value = Update(_updater());
        _signalCount = signalCount;
        return value;
    }

    [SinceVersion(0, 5, 0)]
    public void Invalidate() => _lastUpdateTick = null;
}

/// <summary>
/// A value that is updated by a coroutine, at most once per update interval unless forced. An
/// instance can be kept across games: the first update requested in another game is always started,
/// and <see cref="Value"/> keeps the previous game's value until that update has finished.
/// </summary>
/// <remarks>
/// Everyone requesting an update while one is in progress gets the same handle. The update keeps
/// running if the coroutine that requested it is cancelled, but cancelling the handle itself cancels
/// the update for everyone. <see cref="Coroutines.CoroutineHandle.IsCancelled"/> tells whether that
/// happened.
/// <para>
/// Updates make no progress while the game is paused, unless <see cref="UpdateWhileGamePaused"/> is
/// set.
/// </para>
/// </remarks>
[SinceVersion(0, 13, 0)]
[method: SinceVersion(0, 13, 0)]
public class MultiTickCachedValue<T>(
    T initial,
    Func<AnyBoxed<T?>, IEnumerable<IResumeCondition>> updaterCoroutine,
    int updateInterval = CacheDefaults.UpdateInterval,
    bool allowNull = false
) : IFailableCache, IMeteredCache
{
    private readonly Func<AnyBoxed<T?>, IEnumerable<IResumeCondition>> _updaterCoroutine =
        updaterCoroutine;
    private readonly int _updateInterval = updateInterval;
    private readonly bool _allowNull = allowNull;
    private int _lastUpdateTick = -1;
    private CoroutineHandle? _updaterCoroutineHandle;

    // The game _lastUpdateTick and _updaterCoroutineHandle belong to.
    private int _gameId;

    /// <summary>
    /// The name of this cache in the mod health window, where caches of a mod with the same name are
    /// counted together. Without one, it is named after its updater. Set it before the cache is used.
    /// </summary>
    [SinceVersion(0, 36, 0)]
    public string? DebugName { get; set; }

    MethodInfo? IMeteredCache.Updater => _updaterCoroutine.Method;

    /// <summary>
    /// Whether updates also make progress while the game is paused, for a value shown in a window.
    /// Only affects updates started after it is set. A value doesn't get older while the game is
    /// paused, so one that is still fresh isn't updated until the game continues, unless forced.
    /// </summary>
    [SinceVersion(0, 33, 0)]
    public bool UpdateWhileGamePaused { get; set; }

    [SinceVersion(0, 23, 0)]
    public CoroutineHandle? DoUpdateIfNeeded() => RequestUpdate(force: false);

    [SinceVersion(0, 23, 0)]
    public CoroutineHandle ForceUpdate() => RequestUpdate(force: true)!;

    private CoroutineHandle? RequestUpdate(bool force)
    {
        var gameId = CacheClock.GetCurrentGameId();
        if (_gameId != gameId)
        {
            // An update left unfinished in another game never completes, since that game's
            // coroutines no longer run.
            _gameId = gameId;
            _updaterCoroutineHandle = null;
            _lastUpdateTick = -1;
            LastFailure = null;
        }

        // A cancelled update is completed too, even when it never got to run.
        if (_updaterCoroutineHandle is null or { IsCompleted: true })
        {
            _updaterCoroutineHandle = null;
            if (
                force
                || _lastUpdateTick == -1
                || CacheClock.CurrentTick() - _lastUpdateTick > _updateInterval
            )
            {
                // The handle is shared, so the update can't belong to the coroutine requesting it.
                _updaterCoroutineHandle = CoroutineScheduler.StartCoroutineWithoutParent(
                    UpdateValueCoroutine(),
                    // Also called after a failure, so a failed update is retried after the interval.
                    () => _lastUpdateTick = CacheClock.CurrentTick(),
                    debugHandle: $"{nameof(MultiTickCachedValue<>)}.{nameof(UpdateValueCoroutine)}",
                    // UpdateValueCoroutine logs the first of a run of failures itself.
                    suppressFailureWarnings: true,
                    runWhileGamePaused: UpdateWhileGamePaused,
                    owner: _updaterCoroutine.Method.Module.Assembly
                );
                CacheMeter.Current?.AddUpdate(this);
            }
            else
            {
                CacheMeter.Current?.AddHit(this);
            }
        }
        return _updaterCoroutineHandle;
    }

    private IEnumerable<IResumeCondition> UpdateValueCoroutine()
    {
        AnyBoxed<T?> newCount = new(default);
        CoroutineHandle updaterHandle;
#pragma warning disable CA1031
        try
        {
            updaterHandle = CoroutineScheduler.StartCoroutine(_updaterCoroutine(newCount));
        }
        catch (Exception e)
        {
            // An updater that isn't an iterator throws when it is called.
            throw RecordFailure(CreateUpdaterFailure(e));
        }
#pragma warning restore CA1031
        yield return updaterHandle.ResumeWhenOtherCoroutineIsCompleted();

        if (updaterHandle.Exception is { } exception)
        {
            throw RecordFailure(CreateUpdaterFailure(exception));
        }
        // A cancelled updater has no value, which isn't a failure of the updater.
        updaterHandle.ThrowIfFailedOrCancelled();

        if (newCount.Value == null && !_allowNull)
        {
            throw RecordFailure(
                new InvalidOperationException(
                    $"{nameof(MultiTickCachedValue<>)}'s updater must return a non-null value"
                )
            );
        }

        Value = newCount.Value!;
        LastFailure = null;
    }

    private static InvalidOperationException CreateUpdaterFailure(Exception exception) =>
        new($"{nameof(MultiTickCachedValue<>)}'s updater failed", exception);

    // Only the first failure in a row is logged, since a failed update is retried every update
    // interval.
    private InvalidOperationException RecordFailure(InvalidOperationException failure)
    {
        var isFirstInARow = LastFailure == null;
        // The event's status depends on it, so it has to be set before the event is recorded.
        LastFailure = failure;
        var updater = _updaterCoroutine.Method;
        var updaterName = CodeName.Of(updater);
        var name = updaterName.WithTypes;
        if (failure.InnerException is not CoroutineCancelledByPlayerException)
        {
            CacheUpdateFailedEvent failedEvent = new(
                this,
                updaterName,
                failure,
                [updater.Module.Assembly],
                updater
            );
            DiagnosticsRegistry.Current.Record(failedEvent);
            name = failedEvent.Numbered(name);
        }
        if (isFirstInARow)
        {
            Logger.LogWarning(
                $"Updating the value from {name} failed; keeping its previous value, and not "
                    + $"logging further failures until an update succeeds:\n{failure}"
            );
        }
        return failure;
    }

    /// <summary>
    /// The value from the latest update that succeeded, or the initial value if none has.
    /// </summary>
    [SinceVersion(0, 13, 0)]
    public T Value { get; private set; } = initial;

    /// <summary>
    /// Why the latest finished update failed, or <see langword="null"/> if it succeeded or there
    /// hasn't been one. A cancelled update leaves this unchanged. While this is set,
    /// <see cref="Value"/> is the value from before the failure.
    /// </summary>
    [SinceVersion(0, 31, 0)]
    public Exception? LastFailure { get; private set; }

    /// <summary>Whether the latest update failed. See <see cref="LastFailure"/>.</summary>
    [SinceVersion(0, 31, 0)]
    public bool IsFailed => LastFailure != null;
}
