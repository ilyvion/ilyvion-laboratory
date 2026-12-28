// TickCallbacks.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.Coroutines;

/// <summary>
/// Calls methods at later game ticks: once with <see cref="RunAfter"/>, or again and again with
/// <see cref="RunEvery"/>, which spreads the calls for many things over the ticks.
/// </summary>
/// <remarks>
/// The calls are made by coroutines of the <see cref="MultiTickCoroutineManager"/>, after the things
/// on the maps have ticked. They aren't saved, and end when the player leaves the game, so start them
/// again when a game is loaded, such as in <see cref="ThingComp.PostSpawnSetup"/> or
/// <see cref="GameLifecycle.MapReady"/>.
/// <para>
/// All methods must be called on the main thread, while there is a game.
/// </para>
/// </remarks>
[SinceVersion(0, 38, 0)]
public static class TickCallbacks
{
    /// <summary>
    /// Calls <paramref name="callback"/> once, <paramref name="ticks"/> ticks from now. With 1, that
    /// is the next tick, also when this is called during a tick.
    /// </summary>
    /// <remarks>
    /// Each callback that is waiting costs a little time every tick. For many things that need
    /// regular work, use <see cref="RunEvery"/>.
    /// <para>
    /// If <paramref name="callback"/> throws an exception, it is logged, and is the
    /// <see cref="CoroutineHandle.Exception"/> of the returned handle.
    /// </para>
    /// </remarks>
    /// <param name="ticks">How many ticks to wait, at least 1.</param>
    /// <param name="callback">What to call.</param>
    /// <param name="owner">
    /// The thing that the call is for, if any. If it isn't spawned when the time comes, the call is
    /// left out.
    /// </param>
    /// <param name="failedCallback">
    /// Called with the exception if <paramref name="callback"/> throws one.
    /// </param>
    /// <param name="runWhileGamePaused">
    /// Whether to also count down while the game is paused, at about 60 ticks a second. Otherwise,
    /// the call waits until the game continues.
    /// </param>
    /// <returns>
    /// A handle whose <see cref="CoroutineHandle.Cancel()"/> prevents the call. Cancelling the
    /// coroutine that called this method, if there is one, doesn't.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="callback"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="ticks"/> is less than 1.</exception>
    /// <exception cref="InvalidOperationException">There is no game.</exception>
    [SinceVersion(0, 38, 0)]
    public static CoroutineHandle RunAfter(
        int ticks,
        Action callback,
        Thing? owner = null,
        Action<Exception>? failedCallback = null,
        bool runWhileGamePaused = false
    ) =>
        CoroutineScheduler.RunAfter(
            ticks,
            callback,
            MakeIsOwnerGone(owner),
            failedCallback,
            runWhileGamePaused
        );

    /// <summary>
    /// Calls <paramref name="callback"/> every <paramref name="interval"/> ticks, until
    /// <see cref="Stop"/> is called. The callbacks with the same interval are divided evenly over the
    /// ticks, so 600 of them with an interval of 60 cost 10 calls every tick.
    /// </summary>
    /// <remarks>
    /// The first call comes within the next <paramref name="interval"/> ticks, possibly in the
    /// current one. The time between two calls is always the same, but which ticks they are on
    /// changes when the game is loaded. Nothing is called while the game is paused.
    /// <para>
    /// Calling this again with the same method of the same object changes its interval, owner and
    /// <paramref name="failedCallback"/>, and
    /// doesn't make it be called twice. A new lambda or local function that captures something is
    /// another method each time.
    /// </para>
    /// <para>
    /// An exception thrown by <paramref name="callback"/> is logged and shown in the mod health window,
    /// and doesn't affect the other callbacks. After 3 exceptions in a row, it is no longer called,
    /// unless <paramref name="failedCallback"/> decides otherwise. Of several exceptions in a row, only
    /// the first one and the one that ends the calls are logged.
    /// </para>
    /// <para>
    /// For example, a comp that does something once a second, without a tick method:
    /// <code>
    /// public override void PostSpawnSetup(bool respawningAfterLoad) =>
    ///     TickCallbacks.RunEvery(60, UpdateNeighbors, parent);
    /// </code>
    /// </para>
    /// </remarks>
    /// <param name="interval">How many ticks there are from one call to the next, at least 1.</param>
    /// <param name="callback">What to call.</param>
    /// <param name="owner">
    /// The thing that the calls are for, if any. The calls end when it isn't spawned at the time of
    /// one. If it is spawned again later, call this again.
    /// </param>
    /// <param name="failedCallback">
    /// Called with the exception each time <paramref name="callback"/> throws one, to decide whether
    /// the calls go on, however many exceptions there were. If it throws an exception itself, the
    /// calls end after 3 exceptions in a row, as without it.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="callback"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="interval"/> is less than 1.
    /// </exception>
    /// <exception cref="InvalidOperationException">There is no game.</exception>
    [SinceVersion(0, 38, 0)]
    public static void RunEvery(
        int interval,
        Action callback,
        Thing? owner = null,
        Func<Exception, FailureResponse>? failedCallback = null
    ) => CoroutineScheduler.RunEvery(interval, callback, MakeIsOwnerGone(owner), failedCallback);

    /// <summary>
    /// Ends the calls started with <see cref="RunEvery"/> for the same method of the same object. Can
    /// also be called by the callback itself.
    /// </summary>
    /// <param name="callback">What was given to <see cref="RunEvery"/>.</param>
    /// <returns>
    /// whether it was being called; <see langword="false"/> if there is no game
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="callback"/> is <see langword="null"/>.
    /// </exception>
    [SinceVersion(0, 38, 0)]
    public static bool Stop(Action callback) => CoroutineScheduler.StopRunning(callback);

    private static Func<bool>? MakeIsOwnerGone(Thing? owner) =>
        owner == null ? null : () => !owner.Spawned;
}
