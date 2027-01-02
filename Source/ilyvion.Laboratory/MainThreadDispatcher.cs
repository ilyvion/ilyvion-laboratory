// MainThreadDispatcher.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Collections.Concurrent;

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
/// All methods that queue an action can be called from any thread. In a coroutine, use
/// <see cref="Coroutines.ResumeWhenTaskCompleted"/> to wait for work on another thread.
/// </para>
/// <para>
/// Work on another thread that needs something from the game before it can go on can get it with
/// <see cref="RunAndWait{T}(Func{T}, CancellationToken)"/>, which blocks that thread until the main
/// thread has run a function.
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
    /// Runs a function that belongs to the current game, or to the main menu if there is no game, on
    /// the main thread and returns its result. The calling thread is blocked until then.
    /// </summary>
    /// <remarks>
    /// The function runs together with the actions queued with <see cref="Enqueue(Action)"/>, so
    /// getting the result can take a frame, and a loading screen makes it take until the loading is
    /// done. An exception that the function throws is thrown on the calling thread, and neither
    /// logged nor shown in the mod health window.
    /// <para>
    /// The main thread must never wait for the calling thread, such as with
    /// <see cref="Task.Wait()"/> or <see cref="Thread.Join()"/>, since the game then hangs. The same
    /// goes for the action of an asynchronous long event. When RimWorld closes, the wait doesn't end
    /// either, and the waiting thread is ended together with the game, which it doesn't keep open.
    /// Don't rely on code after the wait to save something; use <see cref="GameLifecycle.Quitting"/>.
    /// </para>
    /// <para>
    /// This only looks at which game is the current one when it is called. If the player may leave
    /// the game before that, use the overload that takes a game.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="function">The function to run on the main thread.</param>
    /// <param name="cancellationToken">
    /// Ends the wait, and keeps the function from running. If it has already started, the wait goes
    /// on until it is done, and its result is returned.
    /// </param>
    /// <returns>What <paramref name="function"/> returned.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="function"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// This was called on the main thread, or on the thread of an asynchronous long event, where the
    /// wait would never end.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was cancelled, or the player has left or loaded a game
    /// before the function's turn. The function hasn't run then.
    /// </exception>
    [SinceVersion(0, 39, 0)]
    public static T RunAndWait<T>(
        Func<T> function,
        CancellationToken cancellationToken = default
    ) => RunAndWait(function, Current.Game, cancellationToken);

    /// <summary>
    /// Runs a function that belongs to the given game on the main thread and returns its result. The
    /// calling thread is blocked until then.
    /// </summary>
    /// <remarks>
    /// <inheritdoc cref="RunAndWait{T}(Func{T}, CancellationToken)" path="/remarks/node()[not(self::para[2])]"/>
    /// </remarks>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="function">The function to run on the main thread.</param>
    /// <param name="game">
    /// <inheritdoc cref="Enqueue(Action, Game)" path="/param[@name='game']"/>
    /// </param>
    /// <param name="cancellationToken">
    /// <inheritdoc cref="RunAndWait{T}(Func{T}, CancellationToken)" path="/param[@name='cancellationToken']"/>
    /// </param>
    /// <returns>What <paramref name="function"/> returned.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="function"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// This was called on the main thread, or on the thread of an asynchronous long event, where the
    /// wait would never end.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was cancelled, or <paramref name="game"/> wasn't the
    /// current game when the function's turn came. The function hasn't run then.
    /// </exception>
    [SinceVersion(0, 39, 0)]
    public static T RunAndWait<T>(
        Func<T> function,
        Game? game,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(function);
        ThrowIfWaitWouldNeverEnd();
        return Queue.RunAndWaitForGame(function, game, cancellationToken);
    }

    /// <summary>
    /// Runs a function on the main thread, even if the player leaves or loads a game before its
    /// turn, and returns its result. The calling thread is blocked until then. The function must not
    /// rely on anything from the game it was queued in.
    /// </summary>
    /// <remarks>
    /// <inheritdoc cref="RunAndWait{T}(Func{T}, CancellationToken)" path="/remarks/node()[not(self::para[2])]"/>
    /// </remarks>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="function">The function to run on the main thread.</param>
    /// <param name="cancellationToken">
    /// <inheritdoc cref="RunAndWait{T}(Func{T}, CancellationToken)" path="/param[@name='cancellationToken']"/>
    /// </param>
    /// <returns>What <paramref name="function"/> returned.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="function"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// This was called on the main thread, or on the thread of an asynchronous long event, where the
    /// wait would never end.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was cancelled. The function hasn't run then.
    /// </exception>
    [SinceVersion(0, 39, 0)]
    public static T RunAndWaitAlways<T>(
        Func<T> function,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(function);
        ThrowIfWaitWouldNeverEnd();
        return Queue.RunAndWaitAlways(function, cancellationToken);
    }

    /// <summary>
    /// Runs an action that belongs to the current game, or to the main menu if there is no game, on
    /// the main thread. The calling thread is blocked until it is done.
    /// </summary>
    /// <remarks>
    /// This works like <see cref="RunAndWait{T}(Func{T}, CancellationToken)"/>, whose remarks say
    /// when the wait would never end.
    /// </remarks>
    /// <param name="action">The action to run on the main thread.</param>
    /// <param name="cancellationToken">
    /// Ends the wait, and keeps the action from running. If it has already started, the wait goes on
    /// until it is done.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
    /// <inheritdoc cref="RunAndWait{T}(Func{T}, CancellationToken)" path="/exception[position() > 1]"/>
    [SinceVersion(0, 39, 0)]
    public static void RunAndWait(Action action, CancellationToken cancellationToken = default) =>
        RunAndWait(action, Current.Game, cancellationToken);

    /// <summary>
    /// Runs an action that belongs to the given game on the main thread. The calling thread is
    /// blocked until it is done.
    /// </summary>
    /// <inheritdoc cref="RunAndWait(Action, CancellationToken)" path="/remarks"/>
    /// <param name="action">The action to run on the main thread.</param>
    /// <param name="game">
    /// <inheritdoc cref="Enqueue(Action, Game)" path="/param[@name='game']"/>
    /// </param>
    /// <param name="cancellationToken">
    /// <inheritdoc cref="RunAndWait(Action, CancellationToken)" path="/param[@name='cancellationToken']"/>
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
    /// <inheritdoc cref="RunAndWait{T}(Func{T}, Game, CancellationToken)" path="/exception[position() > 1]"/>
    [SinceVersion(0, 39, 0)]
    public static void RunAndWait(
        Action action,
        Game? game,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(action);
        _ = RunAndWait(WithResult(action), game, cancellationToken);
    }

    /// <summary>
    /// Runs an action on the main thread, even if the player leaves or loads a game before its turn.
    /// The calling thread is blocked until it is done. The action must not rely on anything from the
    /// game it was queued in.
    /// </summary>
    /// <inheritdoc cref="RunAndWait(Action, CancellationToken)" path="/remarks"/>
    /// <param name="action">The action to run on the main thread.</param>
    /// <param name="cancellationToken">
    /// <inheritdoc cref="RunAndWait(Action, CancellationToken)" path="/param[@name='cancellationToken']"/>
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
    /// <inheritdoc cref="RunAndWaitAlways{T}(Func{T}, CancellationToken)" path="/exception[position() > 1]"/>
    [SinceVersion(0, 39, 0)]
    public static void RunAndWaitAlways(
        Action action,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(action);
        _ = RunAndWaitAlways(WithResult(action), cancellationToken);
    }

    private static Func<bool> WithResult(Action action) =>
        () =>
        {
            action();
            return true;
        };

    // Queued actions neither run while the main thread is blocked nor before a long event is done.
    private static void ThrowIfWaitWouldNeverEnd()
    {
        if (UnityData.IsInMainThread)
        {
            throw new InvalidOperationException(
                "Can't wait for the main thread on the main thread itself. Call the function directly."
            );
        }
        if (LongEventHandler.eventThread == Thread.CurrentThread)
        {
            throw new InvalidOperationException(
                "Can't wait for the main thread in a long event, since nothing is run there until "
                    + "the event is done."
            );
        }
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
    private readonly record struct Entry(
        Action Action,
        object? Game,
        bool RunsInAnyGame,
        Action? Dropped = null
    );

    private readonly ConcurrentQueue<Entry> _entries = new();

    internal void EnqueueForGame(Action action, object? game) =>
        _entries.Enqueue(new(action, game, RunsInAnyGame: false));

    internal void EnqueueAlways(Action action) =>
        _entries.Enqueue(new(action, Game: null, RunsInAnyGame: true));

    /// <summary>
    /// Queues a function and blocks until <see cref="Drain"/>, called on another thread, has run or
    /// dropped it.
    /// </summary>
    internal T RunAndWaitForGame<T>(
        Func<T> function,
        object? game,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        WaitingCall<T> call = new(function);
        _entries.Enqueue(new(call.Run, game, RunsInAnyGame: false, call.Drop));
        return call.Wait(cancellationToken);
    }

    /// <inheritdoc cref="RunAndWaitForGame"/>
    internal T RunAndWaitAlways<T>(Func<T> function, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        WaitingCall<T> call = new(function);
        _entries.Enqueue(new(call.Run, Game: null, RunsInAnyGame: true));
        return call.Wait(cancellationToken);
    }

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
                entry.Dropped?.Invoke();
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
            var name = CodeName.Of(action);
            FeatureFailedEvent failure = new(
                name.Append($" ({origin})"),
                e,
                isTurnedOff: false,
                DiagnosticEvent.SourcesOf(action),
                code: action.Method
            );
            DiagnosticsRegistry.Current.Record(failure);
            Logger.LogError(
                $"The action {failure.Numbered(name.WithTypes)}, {origin}, failed:\n{ExceptionText.ForLog(e)}"
            );
        }
    }

    /// <summary>
    /// A queued function that a thread waits for. It is run, dropped or cancelled, whichever comes
    /// first, and the other two then do nothing.
    /// </summary>
    private sealed class WaitingCall<T>(Func<T> function)
    {
        private readonly TaskCompletionSource<T> _completion = new();
        private int _isSettled;

        private bool TrySettle() => Interlocked.Exchange(ref _isSettled, 1) == 0;

        internal void Run()
        {
            if (!TrySettle())
            {
                return;
            }
            try
            {
                _completion.SetResult(function());
            }
#pragma warning disable CA1031 // Do not catch general exception types - it is thrown again on the waiting thread
            catch (Exception e)
#pragma warning restore CA1031
            {
                _completion.SetException(e);
            }
        }

        internal void Drop()
        {
            if (TrySettle())
            {
                _completion.SetException(
                    new OperationCanceledException(
                        "The game that this was queued for is no longer the current one."
                    )
                );
            }
        }

        internal T Wait(CancellationToken cancellationToken)
        {
            try
            {
                // Unlike Task.Wait, this doesn't throw the function's exception.
                _ = Task.WaitAny([_completion.Task], cancellationToken);
            }
            catch (OperationCanceledException) when (!TrySettle())
            {
                // The function has already started, so the caller gets its result.
            }
            return _completion.Task.GetAwaiter().GetResult();
        }
    }
}
