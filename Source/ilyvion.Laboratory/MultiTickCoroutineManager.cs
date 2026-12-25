namespace ilyvion.Laboratory.Coroutines;

/// <summary>
/// GameComponent responsible for orchestrating the execution of multi-tick coroutines. The main
/// purpose of these coroutines is to spread a heavy task across multiple ticks to reduce the
/// performance cost of the task.
/// </summary>
/// <remarks>
/// It's important to keep in mind that coroutine state is not saved across games, so if the
/// task cannot be interrupted safely, you must either have your own mechanism for safe resumption
/// upon a game load, or find another mechanism for executing your task.
/// <para>
/// When the player leaves the game, its coroutines are cancelled, which runs the
/// <see langword="finally"/> blocks of suspended ones, including paused ones. Coroutines started after that, while the game
/// is being left, never run, and their handles are already cancelled when they are returned.
/// </para>
/// <para>
/// Coroutines make no progress while the game is paused, unless they are started with
/// <see cref="StartCoroutine(IEnumerable{IResumeCondition}, bool, Action, Action{Exception}, string)"/>.
/// </para>
/// </remarks>
#pragma warning disable CS9113 // Parameter is unread.
[SinceVersion(0, 6, 0)]
[method: SinceVersion(0, 6, 0)]
public class MultiTickCoroutineManager(Game _) : GameComponent
#pragma warning restore CS9113 // Parameter is unread.
{
    internal CoroutineScheduler Scheduler { get; } = new();

    public override void GameComponentTick() => Scheduler.Tick();

    public override void GameComponentUpdate() =>
        Scheduler.Update(Find.TickManager is { Paused: true }, Time.unscaledDeltaTime);

    /// <summary>
    /// Cancels every coroutine of the current game, if there is one, and keeps new ones from being
    /// started in it. Must be called while the game's maps and world are still intact. Does nothing
    /// outside the main thread, since <see langword="finally"/> blocks must not run there.
    /// </summary>
    internal static void Notify_LeavingCurrentGame()
    {
        if (UnityData.IsInMainThread)
        {
            CoroutineScheduler.GetCurrentScheduler()?.CancelAllAndRefuseNew();
        }
    }

    /// <summary>
    /// Gets the state of each unfinished coroutine of the current game, in the order they were
    /// started. Empty when there is no game.
    /// </summary>
    /// <remarks>
    /// Coroutines run by
    /// <see cref="RunCoroutineImmediatelyToCompletion(IEnumerable{IResumeCondition}, out List{Exception})"/>,
    /// and the ones they start, aren't included.
    /// </remarks>
    [SinceVersion(0, 34, 0)]
    public static IReadOnlyList<CoroutineSnapshot> GetCoroutineSnapshots() =>
        CoroutineScheduler.GetCoroutineSnapshots();

    /// <summary>
    /// Starts a coroutine that is resumed on game ticks, and so makes no progress while the game is
    /// paused.
    /// </summary>
    /// <remarks>
    /// A coroutine started by one that also runs while the game is paused does so too. For work
    /// that a window waits for, which players often open while the game is paused, use
    /// <see cref="StartCoroutine(IEnumerable{IResumeCondition}, bool, Action, Action{Exception}, string)"/>.
    /// </remarks>
    [SinceVersion(0, 6, 0)]
    public static CoroutineHandle StartCoroutine(
        IEnumerable<IResumeCondition> coroutine,
        Action? coroutineFinishedCallback = null,
        Action<Exception>? coroutineFailedCallback = null,
        string? debugHandle = null
    ) =>
        CoroutineScheduler.StartCoroutine(
            coroutine,
            coroutineFinishedCallback,
            coroutineFailedCallback,
            debugHandle
        );

    /// <summary>
    /// Starts a coroutine that, if <paramref name="runWhileGamePaused"/> is
    /// <see langword="true"/>, also makes progress while the game is paused.
    /// </summary>
    /// <remarks>
    /// While the game is paused, such a coroutine is resumed at most once per frame and about 60
    /// times a second, and each of these times counts as a tick for <see cref="ResumeAfterTicks"/>,
    /// although <see cref="TickManager.TicksGame"/> stays the same. The coroutines it starts also
    /// run while the game is paused, but one it waits for that was started elsewhere does so only
    /// if it was started that way itself.
    /// <para>
    /// Use this for work that only reads the game's state, such as counting things for a window.
    /// Players don't expect anything in the game to change while it is paused.
    /// </para>
    /// </remarks>
    [SinceVersion(0, 33, 0)]
    public static CoroutineHandle StartCoroutine(
        IEnumerable<IResumeCondition> coroutine,
        bool runWhileGamePaused,
        Action? coroutineFinishedCallback = null,
        Action<Exception>? coroutineFailedCallback = null,
        string? debugHandle = null
    ) =>
        CoroutineScheduler.StartCoroutine(
            coroutine,
            coroutineFinishedCallback,
            coroutineFailedCallback,
            debugHandle,
            runWhileGamePaused
        );

    /// <summary>
    /// Starts a coroutine that gives a result, which the returned handle has as
    /// <see cref="CoroutineHandle{T}.Result"/> once the coroutine has finished. It is resumed on game
    /// ticks, and so makes no progress while the game is paused.
    /// </summary>
    /// <remarks>
    /// The type of the result has to be given, since the compiler can't infer it:
    /// <code>
    /// var count = MultiTickCoroutineManager.StartCoroutine&lt;int&gt;(result => CountItems(map, result));
    /// yield return count.ResumeWhenOtherCoroutineSucceeds();
    /// Use(count.Result);
    /// </code>
    /// </remarks>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="coroutine">
    /// Makes the coroutine, which sets the value of the given box to its result. Called once, before
    /// this returns.
    /// </param>
    /// <param name="coroutineFinishedCallback">
    /// Called when the coroutine has finished, and also after it has failed.
    /// </param>
    /// <param name="coroutineFailedCallback">Called when the coroutine has failed.</param>
    /// <param name="debugHandle">See <see cref="CoroutineHandle.DebugHandle"/>.</param>
    [SinceVersion(0, 35, 0)]
    public static CoroutineHandle<T> StartCoroutine<T>(
        Func<AnyBoxed<T?>, IEnumerable<IResumeCondition>> coroutine,
        Action? coroutineFinishedCallback = null,
        Action<Exception>? coroutineFailedCallback = null,
        string? debugHandle = null
    ) =>
        CoroutineScheduler.StartCoroutine(
            coroutine,
            coroutineFinishedCallback,
            coroutineFailedCallback,
            debugHandle
        );

    /// <summary>
    /// Starts a coroutine that gives a result and, if <paramref name="runWhileGamePaused"/> is
    /// <see langword="true"/>, also makes progress while the game is paused, as described for
    /// <see cref="StartCoroutine(IEnumerable{IResumeCondition}, bool, Action, Action{Exception}, string)"/>.
    /// Otherwise the same as
    /// <see cref="StartCoroutine{T}(Func{AnyBoxed{T}, IEnumerable{IResumeCondition}}, Action, Action{Exception}, string)"/>.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    public static CoroutineHandle<T> StartCoroutine<T>(
        Func<AnyBoxed<T?>, IEnumerable<IResumeCondition>> coroutine,
        bool runWhileGamePaused,
        Action? coroutineFinishedCallback = null,
        Action<Exception>? coroutineFailedCallback = null,
        string? debugHandle = null
    ) =>
        CoroutineScheduler.StartCoroutine(
            coroutine,
            coroutineFinishedCallback,
            coroutineFailedCallback,
            debugHandle,
            runWhileGamePaused
        );

    [SinceVersion(0, 6, 0)]
    [Obsolete(
        "This overload gives no way to tell whether the coroutine failed. Use the overload that "
            + "takes an 'out List<Exception>? exceptions' argument. Will be removed in 0.38.0."
    )]
    public static void RunCoroutineImmediatelyToCompletion(
        IEnumerable<IResumeCondition> coroutine
    ) => CoroutineScheduler.RunCoroutineImmediatelyToCompletion(coroutine, out var _);

    /// <summary>
    /// Runs a coroutine, and every coroutine it and they start, to completion before returning.
    /// </summary>
    /// <remarks>
    /// Coroutines that were started elsewhere, such as ones that run on game ticks, are also run
    /// while a coroutine in this run waits for them with
    /// <see cref="ResumeWhenOtherCoroutineIsCompleted"/>,
    /// <see cref="ResumeWhenOtherCoroutineSucceeds"/>, <see cref="ResumeWhenAll"/> or
    /// <see cref="ResumeWhenAny"/>, with or without a timeout. Other resume conditions that depend on
    /// such a coroutine don't cause it to run. The coroutines it starts are only run here if they are
    /// waited for too, and none of them are cancelled when this gives up.
    /// <para>
    /// Paused coroutines stay paused. If one keeps this run from completing, and everything else in
    /// the run waits for other coroutines without a timeout, so that nothing in it could call
    /// <see cref="CoroutineHandle.Unpause"/>, this gives up at once.
    /// </para>
    /// <para>
    /// Ticks pass here as fast as the coroutines can be run, and this gives up after 100,000 of them.
    /// A task that a coroutine waits for with <see cref="ResumeWhenTaskCompleted"/> may need longer
    /// than that, or than a timeout, so it should have ended before this is called.
    /// </para>
    /// </remarks>
    /// <param name="coroutine">The coroutine to run.</param>
    /// <param name="exceptions">
    /// The exceptions thrown by <paramref name="coroutine"/>, the other coroutines run by this call,
    /// and their resume conditions and finished and failed callbacks, in the order they were
    /// thrown, or <see langword="null"/> if none threw. This includes exceptions the coroutines
    /// handled among themselves. Giving up on coroutines that never complete is logged as an error
    /// and only adds the exceptions thrown by their <see langword="finally"/> blocks.
    /// </param>
    [SinceVersion(0, 30, 0)]
    public static void RunCoroutineImmediatelyToCompletion(
        IEnumerable<IResumeCondition> coroutine,
        out List<Exception>? exceptions
    ) => CoroutineScheduler.RunCoroutineImmediatelyToCompletion(coroutine, out exceptions);
}
