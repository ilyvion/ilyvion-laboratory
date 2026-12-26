// GameScoped.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// A value that belongs to the current game. It is created the first time it is read in a game, and
/// dropped when the player leaves that game, by going to the main menu or loading a save.
/// </summary>
/// <remarks>
/// Keep it in a static field:
/// <code>
/// private static readonly GameScoped&lt;Dictionary&lt;Pawn, int&gt;&gt; ScoreCache = new(() => []);
/// </code>
/// Read <see cref="Value"/> each time and don't keep what it returns, which would outlive the game.
/// The value isn't saved with the game. Without a game, such as in the main menu,
/// <see cref="Value"/> can be read too, but the next game doesn't get the same value. To clear an
/// existing static field, <see cref="ClearOnGameEndAttribute"/> is simpler.
/// </remarks>
/// <typeparam name="T">The value type.</typeparam>
/// <param name="factory">Creates the value for a game.</param>
[SinceVersion(0, 37, 0)]
[method: SinceVersion(0, 37, 0)]
public sealed class GameScoped<T>(Func<T> factory) : IGameScoped
{
    private readonly Func<T> _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    private bool _hasValue;

    // The game the value belongs to.
    private int _gameId;

    /// <summary>The value for the current game. Only read it from the main thread.</summary>
    [SinceVersion(0, 37, 0)]
    public T Value
    {
        get
        {
            var gameId = CacheClock.GetCurrentGameId();
            if (!_hasValue || _gameId != gameId)
            {
                field = _factory();
                _gameId = gameId;
                if (!_hasValue)
                {
                    _hasValue = true;
                    GameEndClearing.Register(this);
                }
            }
            return field;
        }
        private set;
    } = default!;

    void IGameScoped.Drop()
    {
        Value = default!;
        _hasValue = false;
    }
}

/// <summary>Something with a value that <see cref="GameEndClearing"/> drops.</summary>
internal interface IGameScoped
{
    void Drop();
}
