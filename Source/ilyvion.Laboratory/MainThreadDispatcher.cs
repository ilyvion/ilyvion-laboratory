using System.Collections.Concurrent;
using ilyvion.Laboratory.Coroutines;

namespace ilyvion.Laboratory;

/// <summary>
/// Runs actions on the main thread. Use it to hand over the results of work on another thread, which
/// must not touch the game's state itself.
/// </summary>
/// <remarks>
/// Actions run once per frame, in the order they were queued, in the main menu as well as in a game
/// and also while the game is paused. None run during loading screens, since the game may then be
/// changing its state on another thread; they wait until the loading is done. An action that throws
/// is logged as an error, shown in the mod health window, and doesn't stop the others. One that is
/// queued by another action runs in a later frame.
/// <para>
/// All methods can be called from any thread. In a coroutine, use
/// <see cref="Coroutines.ResumeWhenTaskCompleted"/> to wait for work on another thread.
/// </para>
/// <para>
/// Unity only allows most GUI functions, such as <see cref="GUI.FocusControl"/>, while it handles a
/// GUI event. Queue actions that use them with <see cref="EnqueueOnGUI(Action)"/> or
/// <see cref="EnqueueOnGUIAlways"/>, also when already on the main thread. These run at the start of
/// the next GUI event, before the game draws its windows. There are several GUI events per frame, so
/// one that is queued by another action runs in a later event, which can be in the same frame.
/// </para>
/// </remarks>
[SinceVersion(0, 35, 0)]
public static class MainThreadDispatcher
{
    private static readonly MainThreadQueue Queue = new();
    private static readonly MainThreadQueue GUIQueue = new();

    /// <summary>
    /// Queues an action that belongs to the current game, or to the main menu if there is no game.
    /// It is dropped without running if the player has left or loaded a game before its turn.
    /// </summary>
    /// <remarks>
    /// This only looks at which game is the current one when it is called. If the player may leave
    /// the game while the work on the other thread is still going on, use
    /// <see cref="Enqueue(Action, Game)"/>.
    /// </remarks>
    /// <param name="action">The action to run on the main thread.</param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
    [SinceVersion(0, 35, 0)]
    public static void Enqueue(Action action) => Enqueue(action, Current.Game);

    /// <summary>
    /// Queues an action that belongs to the given game. It is dropped without running if that isn't
    /// the current game when its turn comes.
    /// </summary>
    /// <param name="action">The action to run on the main thread.</param>
    /// <param name="game">
    /// The game that the action belongs to: the value that <see cref="Current.Game"/> had when the
    /// work on the other thread was started. With <see langword="null"/>, the action only runs while
    /// there is no game.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
    [SinceVersion(0, 35, 0)]
    public static void Enqueue(Action action, Game? game)
    {
        ArgumentNullException.ThrowIfNull(action);
        Queue.EnqueueForGame(action, game);
    }

    /// <summary>
    /// Queues an action that runs even if the player leaves or loads a game before its turn, such as
    /// one that saves a setting. It must not rely on anything from the game it was queued in.
    /// </summary>
    /// <param name="action">The action to run on the main thread.</param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
    [SinceVersion(0, 35, 0)]
    public static void EnqueueAlways(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Queue.EnqueueAlways(action);
    }

    /// <summary>
    /// Queues an action that belongs to the current game, or to the main menu if there is no game, to
    /// run in the next GUI event. It is dropped without running if the player has left or loaded a
    /// game before its turn.
    /// </summary>
    /// <remarks><inheritdoc cref="Enqueue(Action)" path="/remarks/node()"/></remarks>
    /// <param name="action">
    /// The action to run in the next GUI event, which can be of any type, such as
    /// <see cref="EventType.Layout"/>.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
    [SinceVersion(0, 37, 0)]
    public static void EnqueueOnGUI(Action action) => EnqueueOnGUI(action, Current.Game);

    /// <summary>
    /// Queues an action that belongs to the given game, to run in the next GUI event. It is dropped
    /// without running if that isn't the current game when its turn comes.
    /// </summary>
    /// <param name="action">
    /// <inheritdoc cref="EnqueueOnGUI(Action)" path="/param[@name='action']"/>
    /// </param>
    /// <param name="game">
    /// <inheritdoc cref="Enqueue(Action, Game)" path="/param[@name='game']"/>
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
    [SinceVersion(0, 37, 0)]
    public static void EnqueueOnGUI(Action action, Game? game)
    {
        ArgumentNullException.ThrowIfNull(action);
        GUIQueue.EnqueueForGame(action, game);
    }

    /// <summary>
    /// Queues an action to run in the next GUI event, even if the player leaves or loads a game
    /// before its turn. It must not rely on anything from the game it was queued in.
    /// </summary>
    /// <param name="action">
    /// <inheritdoc cref="EnqueueOnGUI(Action)" path="/param[@name='action']"/>
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
    [SinceVersion(0, 37, 0)]
    public static void EnqueueOnGUIAlways(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        GUIQueue.EnqueueAlways(action);
    }

    /// <summary>
    /// Runs the queued actions. Must be called on the main thread, once per frame.
    /// </summary>
    internal static void Drain() => Drain(Queue);

    /// <summary>
    /// Runs the actions queued for a GUI event. Must be called on the main thread, once per GUI
    /// event.
    /// </summary>
    internal static void DrainOnGUI() => Drain(GUIQueue);

    private static void Drain(MainThreadQueue queue) =>
        queue.Drain(static () => LongEventHandler.AnyEventNowOrWaiting, static () => Current.Game);
}

/// <summary>
/// The queue behind <see cref="MainThreadDispatcher"/>. Uses no game types, so that it can be tested
/// without the game.
/// </summary>
internal sealed class MainThreadQueue
{
    private readonly record struct Entry(Action Action, object? Game, bool RunsInAnyGame);

    private readonly ConcurrentQueue<Entry> _entries = new();

    internal void EnqueueForGame(Action action, object? game) =>
        _entries.Enqueue(new(action, game, RunsInAnyGame: false));

    internal void EnqueueAlways(Action action) =>
        _entries.Enqueue(new(action, Game: null, RunsInAnyGame: true));

    /// <summary>
    /// Runs the actions that were queued before this call, until there are none left or
    /// <paramref name="isLoading"/> returns true, and drops those of another game than the current.
    /// </summary>
    internal void Drain(Func<bool> isLoading, Func<object?> getCurrentGame)
    {
        // Actions queued while this runs have to wait, so that one that queues itself again doesn't
        // hang the game.
        for (var remaining = _entries.Count; remaining > 0; remaining--)
        {
            // An action can start loading or leave the game, so both are checked for each.
            if (isLoading() || !_entries.TryDequeue(out var entry))
            {
                return;
            }
            if (!entry.RunsInAnyGame && !ReferenceEquals(entry.Game, getCurrentGame()))
            {
                continue;
            }

            RunAndLogFailure(entry.Action, "queued to run on the main thread");
        }
    }

    /// <summary>
    /// Runs an action of a mod. If it throws, that is logged as an error and shown in the mod health
    /// window.
    /// </summary>
    /// <param name="action">The action to run.</param>
    /// <param name="origin">What the error says about why the action was run.</param>
    internal static void RunAndLogFailure(Action action, string origin)
    {
        try
        {
            action();
        }
#pragma warning disable CA1031 // Do not catch general exception types - one mod's action must not stop the others
        catch (Exception e)
#pragma warning restore CA1031
        {
            var name = CoroutineScheduler.GetSourceName(action.Method);
            DiagnosticsRegistry.Current.Record(
                new FeatureFailedEvent(
                    $"{name} ({origin})",
                    e,
                    isTurnedOff: false,
                    DiagnosticEvent.SourcesOf(action)
                )
            );
            Logger.LogError($"The action {name}, {origin}, failed:\n{e}");
        }
    }
}
