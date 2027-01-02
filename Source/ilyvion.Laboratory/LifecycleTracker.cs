// LifecycleTracker.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Decides which callbacks of <see cref="GameLifecycle"/> are due, so that each comes once and those
/// of a game's maps only come while the game is being played. Uses no game types, so that it can be
/// tested without the game.
/// </summary>
/// <typeparam name="TGame">The type of a game.</typeparam>
/// <typeparam name="TMap">The type of a map.</typeparam>
/// <param name="getMaps">Returns the maps that a game has now.</param>
/// <param name="onNewGameStarted">Called when a new game has started.</param>
/// <param name="onGameLoaded">Called when a game has been loaded.</param>
/// <param name="onGameEnding">Called when a game that has started or been loaded ends.</param>
/// <param name="onMapReady">Called when a map can be used.</param>
/// <param name="onMapRemoved">Called when a map that could be used is gone.</param>
internal sealed class LifecycleTracker<TGame, TMap>(
    Func<TGame, IEnumerable<TMap>> getMaps,
    Action<TGame> onNewGameStarted,
    Action<TGame> onGameLoaded,
    Action<TGame> onGameEnding,
    Action<TMap> onMapReady,
    Action<TMap> onMapRemoved
)
    where TGame : class
    where TMap : class
{
    private readonly List<TMap> _readyMaps = [];
    private TGame? _game;

    internal void NewGameStarted(TGame game) => Begin(game, onNewGameStarted);

    internal void GameLoaded(TGame game) => Begin(game, onGameLoaded);

    private void Begin(TGame game, Action<TGame> callback)
    {
        _readyMaps.Clear();
        _game = game;
        callback(game);
        foreach (var map in getMaps(game).ToList())
        {
            // A callback can leave the game or remove maps.
            if (!ReferenceEquals(_game, game))
            {
                return;
            }
            if (getMaps(game).Contains(map))
            {
                MapReady(map);
            }
        }
    }

    /// <summary>
    /// Can be called several times while the game is being left; only the first has an effect.
    /// </summary>
    internal void GameEnding()
    {
        if (_game is { } game)
        {
            _game = null;
            _readyMaps.Clear();
            onGameEnding(game);
        }
    }

    /// <summary>
    /// Does nothing before the game has started, since the maps it starts with come after that.
    /// </summary>
    internal void MapGenerated(TMap map)
    {
        if (_game != null)
        {
            MapReady(map);
        }
    }

    private void MapReady(TMap map)
    {
        if (!_readyMaps.Contains(map))
        {
            _readyMaps.Add(map);
            onMapReady(map);
        }
    }

    internal void MapRemoved(TMap map)
    {
        if (_readyMaps.Remove(map))
        {
            onMapRemoved(map);
        }
    }
}

/// <summary>Runs callbacks from mods, keeping their errors apart.</summary>
internal static class LifecycleCallbacks
{
    /// <summary>
    /// Runs all <paramref name="callbacks"/>. One that throws is logged and shown in the mod health
    /// window, and doesn't stop the others.
    /// </summary>
    /// <param name="occasion">What the callbacks are for, as mods know it.</param>
    /// <param name="callbacks">The callbacks, in the order to run them in.</param>
    /// <param name="run">Calls a callback.</param>
    internal static void Run<TCallback>(
        string occasion,
        IEnumerable<TCallback> callbacks,
        Action<TCallback> run
    )
        where TCallback : Delegate
    {
        foreach (var callback in callbacks)
        {
            try
            {
                run(callback);
            }
#pragma warning disable CA1031 // Do not catch general exception types - one mod's callback must not stop the others
            catch (Exception e)
#pragma warning restore CA1031
            {
                var name = CodeName.Of(callback).Append($" ({occasion})");
                FeatureFailedEvent failure = new(
                    name,
                    e,
                    isTurnedOff: false,
                    DiagnosticEvent.SourcesOf(callback),
                    code: callback.Method
                );
                DiagnosticsRegistry.Current.Record(failure);
                Logger.LogError(
                    $"The callback {failure.Numbered(name.WithTypes)} failed:\n{ExceptionText.ForLog(e)}"
                );
            }
        }
    }

    /// <summary>The single callbacks that <paramref name="handlers"/> consists of.</summary>
    internal static IEnumerable<TCallback> Split<TCallback>(TCallback? handlers)
        where TCallback : Delegate =>
        handlers == null ? [] : handlers.GetInvocationList().Cast<TCallback>();
}
