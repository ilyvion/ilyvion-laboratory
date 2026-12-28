// UpdateStagger.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Spreads the ticks at which the values of one cache go stale. Every value has its own offset, and
/// goes stale at each tick that is its offset plus a multiple of the update interval's length, so
/// values that are updated on the same tick don't go stale together.
/// </summary>
/// <param name="updateInterval">The most ticks a value stays fresh.</param>
internal sealed class UpdateStagger(int updateInterval)
{
    // 2^32 divided by the golden ratio. Its multiples, modulo 2^32, are spread evenly for any number
    // of values.
    private const uint GoldenRatioFraction = 2654435769;

    // A value is still fresh at an age of updateInterval ticks, so it is updated every
    // updateInterval + 1 ticks.
    private readonly long _period = Math.Max(1L, updateInterval + 1L);

    private uint _count;
    private int _gameId;

    /// <summary>
    /// Gets the offset for the next value. The offsets start over in every game, and depend only on
    /// the order of the calls, so that they are the same for all players of a multiplayer game.
    /// </summary>
    /// <param name="gameId">The current game's <see cref="CacheClock.GetCurrentGameId"/>.</param>
    /// <returns>the offset, at least 0 and at most the update interval</returns>
    internal int NextOffset(int gameId)
    {
        if (_gameId != gameId)
        {
            _gameId = gameId;
            _count = 0;
        }
        var fraction = unchecked(_count++ * GoldenRatioFraction);
        return (int)((fraction * (ulong)_period) >> 32);
    }

    /// <summary>
    /// Whether a value with <paramref name="offset"/> went stale after <paramref name="updateTick"/>
    /// and no later than <paramref name="tick"/>.
    /// </summary>
    internal bool IsStale(int offset, int updateTick, int tick) =>
        GetPeriodIndex(offset, updateTick) != GetPeriodIndex(offset, tick);

    // Adding a period keeps the dividend positive, since an offset is less than one.
    private long GetPeriodIndex(int offset, int tick) => (tick + _period - offset) / _period;
}
