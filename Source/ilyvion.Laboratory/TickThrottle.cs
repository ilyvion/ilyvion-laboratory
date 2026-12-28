// TickThrottle.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Limits how often something is done in game ticks, such as work in a patch that is called at
/// irregular times. With the default value, it hasn't been done yet.
/// </summary>
/// <remarks>
/// Keep it in a field that isn't <see langword="readonly"/>, one for each thing to limit, and pass
/// that field to <see cref="Every"/>. Set the field to <see langword="default"/> to have the next
/// call return true. The field can be static, since it starts again in another game. Only use it on
/// the main thread.
/// <para>
/// Use <see cref="RealTimeThrottle"/> for what should also happen while the game is paused, and
/// <see cref="Coroutines.TickCallbacks"/> to have something called regularly.
/// </para>
/// </remarks>
[SinceVersion(0, 38, 0)]
#pragma warning disable CA1815 // Only used by reference, so nothing compares two of them.
public struct TickThrottle
#pragma warning restore CA1815
{
    // 0 is the ID for no game, so the default value never belongs to the current one.
    private int _gameId;
    private int _lastRun;

    /// <summary>
    /// Whether to do something now: true the first time in a game, and then once at least
    /// <paramref name="ticks"/> have passed since this last returned true.
    /// </summary>
    /// <param name="throttle">The field that remembers when this last returned true.</param>
    /// <param name="ticks">
    /// The least number of ticks between two times. With 0 or less, this always returns true.
    /// </param>
    /// <returns>Whether to do it now.</returns>
    /// <exception cref="InvalidOperationException">There is no current game.</exception>
    [SinceVersion(0, 38, 0)]
    public static bool Every(ref TickThrottle throttle, int ticks)
    {
        var gameId = CacheClock.GetCurrentGameId();
        if (gameId == 0)
        {
            throw new InvalidOperationException("There are no ticks without a current game.");
        }

        var now = CacheClock.CurrentTick();
        if (throttle._gameId == gameId && now - throttle._lastRun < ticks)
        {
            return false;
        }

        throttle._gameId = gameId;
        throttle._lastRun = now;
        return true;
    }
}
