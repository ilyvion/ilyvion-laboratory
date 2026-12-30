// GameLifecycle.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Events for when a game starts, is loaded or ends, when the main menu opens, when a map can be used
/// or is gone, and when RimWorld closes, so that mods need no patches or components of their own for
/// them.
/// </summary>
/// <remarks>
/// A mod class that derives from <see cref="IlyvionMod"/> can override the method for an event, such
/// as <see cref="IlyvionMod.OnGameLoaded"/>. These run before the event's handlers.
/// <para>
/// Subscribe once, such as in the static constructor of a class with
/// <see cref="StaticConstructorOnStartup"/>. Don't do so in the constructor of a mod class: the game
/// makes a new instance of it when the player changes the language, so the handler would run twice.
/// </para>
/// <para>
/// An exception in a handler is logged and shown in the mod health window. It doesn't stop the other
/// handlers, or the game from calling this one the next time.
/// </para>
/// <para>
/// The game starts and loads games, and generates some maps, on another thread than the main one.
/// Handlers of <see cref="NewGameStarted"/>, <see cref="GameLoaded"/> and <see cref="MapReady"/> that
/// use Unity objects, such as textures or meshes, have to do so in
/// <see cref="LongEventHandler.ExecuteWhenFinished"/>.
/// </para>
/// </remarks>
#pragma warning disable CA1003 // Use generic event handler instances - the sender would always be null
[SinceVersion(0, 37, 0)]
public static class GameLifecycle
{
    private static readonly LifecycleTracker<Game, Map> Tracker = new(
        game => game.Maps,
        game => Run(nameof(NewGameStarted), m => m.OnNewGameStarted, NewGameStarted, game),
        game => Run(nameof(GameLoaded), m => m.OnGameLoaded, GameLoaded, game),
        game => Run(nameof(GameEnding), m => m.OnGameEnding, GameEnding, game),
        map =>
            Run(
                nameof(MapReady),
                m => m.OnMapReady,
                MapReady + Interlocked.Exchange(ref NextMapReady, null),
                map
            ),
        map => Run(nameof(MapRemoved), m => m.OnMapRemoved, MapRemoved, map)
    );

    /// <summary>
    /// A new game has started. Its maps have been generated, and its <see cref="GameComponent"/>s
    /// have been told that it has started, but no tick has run.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public static event Action<Game>? NewGameStarted;

    /// <summary>
    /// A save has been loaded. Everything on its maps has been spawned, and its
    /// <see cref="GameComponent"/>s have been told that it is loaded, but no tick has run.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public static event Action<Game>? GameLoaded;

    /// <summary>
    /// The player leaves a game, by going to the main menu or loading a save. The game and its maps
    /// can still be used. Comes once for each game that <see cref="NewGameStarted"/> or
    /// <see cref="GameLoaded"/> came for, but not when the player quits to the desktop; use
    /// <see cref="Quitting"/> for that.
    /// </summary>
    /// <remarks>
    /// To only clear static fields, mark them with <see cref="ClearOnGameEndAttribute"/> or use
    /// <see cref="GameScoped{T}"/>.
    /// </remarks>
    [SinceVersion(0, 37, 0)]
    public static event Action<Game>? GameEnding;

    /// <summary>
    /// The main menu has opened, after RimWorld was started or the player left a game. Doesn't come
    /// when the player returns to it from one of its own pages, such as the scenario selection.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public static event Action? MainMenuReached;

    /// <summary>
    /// A map can be used. Comes once for each map in a game: for those the game starts or is loaded
    /// with, after <see cref="NewGameStarted"/> or <see cref="GameLoaded"/>, and for others when they
    /// have been generated.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public static event Action<Map>? MapReady;

    /// <summary>
    /// A map has been removed from the game, such as after a caravan left it. Its things are gone,
    /// but its components are still there. Doesn't come for the maps of a game that ends; use
    /// <see cref="GameEnding"/> for those.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public static event Action<Map>? MapRemoved;

    /// <summary>
    /// RimWorld is closing, because the player quits to the desktop, closes the window or restarts
    /// the game. This is the last chance to save something. Doesn't come if the game is killed, and
    /// usually not if it crashes, so don't rely on it alone for something important.
    /// </summary>
    /// <remarks>
    /// Runs on the main thread. If the player was in a game, it is still the current one, and
    /// <see cref="GameEnding"/> doesn't come for it. The player can also close the window during a
    /// loading screen, when a game, its maps or the defs can be incomplete.
    /// <para>
    /// The game only closes once all handlers have returned, so be quick. If something can take long
    /// or hang and doesn't have to run on the main thread, run it on another one and only wait for it
    /// for a limited time, as in the example. When the handler returns, the game goes on closing,
    /// which ends the other thread if it is still running. That thread must not wait for the main
    /// thread, such as with <see cref="MainThreadDispatcher"/>, which runs nothing anymore.
    /// </para>
    /// <para>
    /// To run what is waiting in a <see cref="Debouncer"/>, set
    /// <see cref="Debouncer.RunsWhenQuitting"/>. That is done after the handlers of this event.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// GameLifecycle.Quitting += () =>
    /// {
    ///     // Task.Run uses a background thread, which doesn't keep the game open.
    ///     if (!Task.Run(WriteStatistics).Wait(TimeSpan.FromSeconds(10)))
    ///     {
    ///         MyMod.Instance.LogWarning("Writing the statistics took too long.");
    ///     }
    /// };
    /// </code>
    /// </example>
    [SinceVersion(0, 39, 0)]
    public static event Action? Quitting;

    // An event, because adding to one is thread-safe.
    private static event Action<Map>? NextMapReady;

    /// <summary>
    /// Runs an action once, the next time that <see cref="MapReady"/> comes, after the handlers of
    /// that event.
    /// </summary>
    /// <remarks>
    /// It waits for as long as it takes, also if the player leaves the current game first, so it can
    /// get a map of another game. It must not rely on anything from the game it was queued in. An
    /// action that is queued while a map is being reported runs for the one after it. Can be called
    /// from any thread.
    /// </remarks>
    /// <param name="action">The action to run with the map.</param>
    /// <exception cref="ArgumentNullException"><paramref name="action"/> is null.</exception>
    [SinceVersion(0, 37, 0)]
    public static void RunOnNextMapReady(Action<Map> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        NextMapReady += action;
    }

    internal static void Notify_NewGameStarted() => Tracker.NewGameStarted(Current.Game);

    internal static void Notify_GameLoaded() => Tracker.GameLoaded(Current.Game);

    /// <summary>
    /// Must be called before the game takes the current game's maps and world apart. Can be called
    /// several times for one game.
    /// </summary>
    internal static void Notify_LeavingCurrentGame() => Tracker.GameEnding();

    internal static void Notify_MapGenerated(Map map) => Tracker.MapGenerated(map);

    internal static void Notify_MapRemoved(Map map)
    {
        Tracker.MapRemoved(map);
        // After the handlers, which can still look up the map's components.
        MapComponentCaches.Clear();
    }

    internal static void Notify_MainMenuReached() =>
        Run(nameof(MainMenuReached), m => m.OnMainMenuReached, MainMenuReached);

    /// <summary>
    /// Must be called on the main thread when RimWorld is closing. Doesn't throw.
    /// </summary>
    internal static void Notify_Quitting()
    {
        Run(nameof(Quitting), m => m.OnQuitting, Quitting);
        // After the handlers, which can still request something.
        Debouncer.RunAllWhenQuitting();
    }

    private static void Run(
        string occasion,
        Func<IlyvionMod, Action> getMethod,
        Action? handlers
    ) =>
        LifecycleCallbacks.Run(
            occasion,
            [.. OverridesOf(getMethod), .. LifecycleCallbacks.Split(handlers)],
            callback => callback()
        );

    private static void Run<T>(
        string occasion,
        Func<IlyvionMod, Action<T>> getMethod,
        Action<T>? handlers,
        T argument
    ) =>
        LifecycleCallbacks.Run(
            occasion,
            [.. OverridesOf(getMethod), .. LifecycleCallbacks.Split(handlers)],
            callback => callback(argument)
        );

    // Only for events that rarely happen, not for ones that come every tick, frame or GUI event: this
    // goes through all mods and makes a delegate for each, every time.
    // The method of a delegate made from a virtual method is the override that it calls.
    private static IEnumerable<TCallback> OverridesOf<TCallback>(
        Func<IlyvionMod, TCallback> getMethod
    )
        where TCallback : Delegate =>
        LoadedModManager
            .ModHandles.OfType<IlyvionMod>()
            .Select(getMethod)
            .Where(callback => callback.Method.DeclaringType != typeof(IlyvionMod));
}
#pragma warning restore CA1003
