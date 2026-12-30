// Debouncer.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;

namespace ilyvion.Laboratory;

/// <summary>
/// Runs an action once it hasn't been requested for a while, such as to filter a long list when the
/// player stops typing, or to write a file when changes to it stop.
/// </summary>
/// <remarks>
/// Keep it in a field and call <see cref="Request"/> each time something changes. However often that
/// is, the action runs once, when the delay has passed since the last request. The delay is in real
/// time, so it also passes while the game is paused and in the main menu. For something that may
/// never stop changing for that long, set <see cref="MaxWaitSeconds"/>.
/// <para>
/// The action runs on the main thread, outside of GUI events. It doesn't run during loading screens,
/// but waits until the loading is done. If it throws, that is logged as an error and shown in the mod
/// health window. A waiting action is lost when RimWorld is closed, unless
/// <see cref="RunsWhenQuitting"/> is set. Use <see cref="RunNow"/> to not wait any longer, such as when
/// a window closes.
/// </para>
/// <para>
/// All members except <see cref="RunNow"/> can be used from any thread. For a declared setting, use
/// <see cref="Setting{T}.OnChangeFinished"/> instead.
/// </para>
/// </remarks>
[SinceVersion(0, 38, 0)]
public sealed class Debouncer
{
    private static readonly DebounceQueue SharedQueue = new(
        Stopwatch.GetTimestamp,
        static () => Current.Game,
        static () => LongEventHandler.AnyEventNowOrWaiting
    );

    private readonly DebounceQueue _queue;

    internal Action Action { get; }

    internal float DelaySeconds { get; }

    internal bool RunsInAnyGame { get; }

    /// <summary>Creates a debouncer, which does nothing until the first request.</summary>
    /// <param name="action">The action to run.</param>
    /// <param name="delaySeconds">
    /// How many seconds must have passed since the last request. With 0 or less, the action runs in
    /// the next frame.
    /// </param>
    /// <param name="runsInAnyGame">
    /// What happens to a waiting action when the player leaves or loads a game. By default, it is
    /// dropped without running. With <see langword="true"/>, it still runs, such as to save a
    /// setting, and must not rely on anything from the game it was requested in.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
    [SinceVersion(0, 38, 0)]
    public Debouncer(Action action, float delaySeconds, bool runsInAnyGame = false)
        : this(action, delaySeconds, runsInAnyGame, SharedQueue) { }

    internal Debouncer(Action action, float delaySeconds, bool runsInAnyGame, DebounceQueue queue)
    {
        ArgumentNullException.ThrowIfNull(action);
        Action = action;
        DelaySeconds = delaySeconds;
        RunsInAnyGame = runsInAnyGame;
        _queue = queue;
    }

    /// <summary>
    /// Whether an action that is waiting when RimWorld closes runs then, without the rest of the
    /// delay, such as to save something. By default, it is lost.
    /// </summary>
    /// <remarks>
    /// It runs after the handlers of <see cref="GameLifecycle.Quitting"/>, which describes when that
    /// comes and what to do in an action that can take long. It is still lost if the player closes
    /// the window during a loading screen. An action that is requested by another one at this point
    /// doesn't run.
    /// </remarks>
    [SinceVersion(0, 39, 0)]
    public bool RunsWhenQuitting { get; set; }

    /// <summary>
    /// How many seconds after the first request the action runs at the latest, even if requests keep
    /// coming, such as to save something regularly that changes all the time. By default, this is
    /// <see cref="float.PositiveInfinity"/>, and the action waits for as long as they keep coming.
    /// </summary>
    /// <remarks>
    /// The first request is the first one since the action last ran or was dropped. Like the delay,
    /// this is in real time, and the action still waits for a loading screen to end. A value lower
    /// than the delay replaces it.
    /// </remarks>
    [SinceVersion(0, 39, 0)]
    public float MaxWaitSeconds { get; set; } = float.PositiveInfinity;

    /// <summary>Whether the action was requested and hasn't run yet.</summary>
    [SinceVersion(0, 38, 0)]
    public bool IsWaiting => _queue.IsWaiting(this);

    /// <summary>
    /// Has the action run after the delay. If it is already waiting, the delay starts again, but not
    /// <see cref="MaxWaitSeconds"/>.
    /// </summary>
    [SinceVersion(0, 38, 0)]
    public void Request() => _queue.Request(this);

    /// <summary>Drops the waiting action, if there is one, without running it.</summary>
    [SinceVersion(0, 38, 0)]
    public void Cancel() => _queue.Cancel(this);

    /// <summary>
    /// Runs the action immediately if it is waiting, and does nothing otherwise. An exception that
    /// it throws isn't logged or shown in the mod health window, but reaches the caller. Only call
    /// this on the main thread.
    /// </summary>
    [SinceVersion(0, 38, 0)]
    public void RunNow()
    {
        if (_queue.TryTake(this, evenIfNotDue: true))
        {
            Action();
        }
    }

    /// <summary>
    /// Runs the actions whose delay or <see cref="MaxWaitSeconds"/> has passed. Must be called on the
    /// main thread, once per frame.
    /// </summary>
    internal static void UpdateAll() => SharedQueue.Update();

    /// <summary>
    /// Runs the waiting actions that have <see cref="RunsWhenQuitting"/> set. Must be called on the
    /// main thread, when RimWorld is closing.
    /// </summary>
    internal static void RunAllWhenQuitting() => SharedQueue.RunWhenQuitting();
}

/// <summary>
/// The waiting requests behind <see cref="Debouncer"/>. Gets the game's state from functions, so
/// that it can be tested without the game.
/// </summary>
/// <param name="getNow">
/// Gives the current time, in the unit of <see cref="Stopwatch.GetTimestamp"/>.
/// </param>
/// <param name="getCurrentGame">Gives the current game, or null if there is none.</param>
/// <param name="isLoading">Whether the game is loading, so that no action may run.</param>
internal sealed class DebounceQueue(
    Func<long> getNow,
    Func<object?> getCurrentGame,
    Func<bool> isLoading
)
{
    private readonly record struct Entry(long FirstRequestedAt, long LastRequestedAt, object? Game);

    private readonly Lock _gate = new();
    private readonly Dictionary<Debouncer, Entry> _waiting = [];

    // Only used by Update, which reuses it.
    private readonly List<Debouncer> _toCheck = [];

    internal void Request(Debouncer debouncer)
    {
        var now = getNow();
        var game = debouncer.RunsInAnyGame ? null : getCurrentGame();
        lock (_gate)
        {
            var isWaiting =
                _waiting.TryGetValue(debouncer, out var entry) && ReferenceEquals(entry.Game, game);
            _waiting[debouncer] = new(isWaiting ? entry.FirstRequestedAt : now, now, game);
        }
    }

    internal void Cancel(Debouncer debouncer)
    {
        lock (_gate)
        {
            _ = _waiting.Remove(debouncer);
        }
    }

    internal bool IsWaiting(Debouncer debouncer)
    {
        lock (_gate)
        {
            return _waiting.TryGetValue(debouncer, out var entry) && CanRun(debouncer, entry);
        }
    }

    /// <summary>
    /// Removes a debouncer's request if its action has to run now, or if it belongs to another game
    /// than the current.
    /// </summary>
    /// <returns>Whether to run the action.</returns>
    internal bool TryTake(Debouncer debouncer, bool evenIfNotDue)
    {
        lock (_gate)
        {
            if (!_waiting.TryGetValue(debouncer, out var entry))
            {
                return false;
            }

            var canRun = CanRun(debouncer, entry);
            if (canRun && !evenIfNotDue && !IsDue(debouncer, entry, getNow()))
            {
                return false;
            }

            _ = _waiting.Remove(debouncer);
            return canRun;
        }
    }

    /// <summary>
    /// Runs the actions whose delay or longest wait has passed, until the game is loading, and drops
    /// those of another game than the current.
    /// </summary>
    internal void Update()
    {
        // Actions requested while this runs have to wait, so that one that requests itself again
        // doesn't hang the game.
        lock (_gate)
        {
            if (_waiting.Count == 0)
            {
                return;
            }
            _toCheck.AddRange(_waiting.Keys);
        }

        Run(_toCheck, evenIfNotDue: false);
        _toCheck.Clear();
    }

    /// <summary>
    /// Runs the waiting actions that have <see cref="Debouncer.RunsWhenQuitting"/> set, whether their
    /// delay has passed or not, except for those of another game than the current. Does nothing while
    /// the game is loading.
    /// </summary>
    internal void RunWhenQuitting()
    {
        // Not the list that Update uses, since an action that it runs can close the game.
        List<Debouncer> toRun;
        lock (_gate)
        {
            toRun = [.. _waiting.Keys.Where(d => d.RunsWhenQuitting)];
        }
        Run(toRun, evenIfNotDue: true);
    }

    private void Run(List<Debouncer> debouncers, bool evenIfNotDue)
    {
        foreach (var debouncer in debouncers)
        {
            // An action can start loading, so this is checked for each.
            if (isLoading())
            {
                break;
            }
            if (TryTake(debouncer, evenIfNotDue))
            {
                MainThreadQueue.RunAndLogFailure(debouncer.Action, "run by a Debouncer");
            }
        }
    }

    private static bool IsDue(Debouncer debouncer, Entry entry, long now) =>
        RealTimeThrottle.HasPassed(entry.LastRequestedAt, now, debouncer.DelaySeconds)
        || RealTimeThrottle.HasPassed(entry.FirstRequestedAt, now, debouncer.MaxWaitSeconds);

    private bool CanRun(Debouncer debouncer, Entry entry) =>
        debouncer.RunsInAnyGame || ReferenceEquals(entry.Game, getCurrentGame());
}
