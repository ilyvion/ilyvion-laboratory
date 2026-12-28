// RealTimeThrottle.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;

namespace ilyvion.Laboratory;

/// <summary>
/// Limits how often something is done in real time, such as reading data again for a window that is
/// drawn every frame. With the default value, it hasn't been done yet.
/// </summary>
/// <remarks>
/// Keep it in a field that isn't <see langword="readonly"/>, one for each thing to limit, and pass
/// that field to <see cref="Every"/>. Set the field to <see langword="default"/> to have the next
/// call return true. It has no lock, so don't use the same one on several threads at the same time.
/// <para>
/// Use <see cref="TickThrottle"/> to count game ticks, <see cref="Debouncer"/> to do something once
/// it is no longer requested, and <see cref="LogThrottle"/> for logging.
/// </para>
/// </remarks>
[SinceVersion(0, 38, 0)]
#pragma warning disable CA1815 // Only used by reference, so nothing compares two of them.
public struct RealTimeThrottle
#pragma warning restore CA1815
{
    private bool _hasRun;
    private long _lastRun;

    /// <summary>
    /// Whether to do something now: true the first time, and then once at least
    /// <paramref name="seconds"/> have passed since this last returned true.
    /// </summary>
    /// <remarks>
    /// The time also passes while the game is paused and in the main menu, and doesn't depend on the
    /// game's speed.
    /// </remarks>
    /// <param name="throttle">The field that remembers when this last returned true.</param>
    /// <param name="seconds">
    /// The least number of seconds between two times. With 0 or less, this always returns true.
    /// </param>
    /// <returns>Whether to do it now.</returns>
    [SinceVersion(0, 38, 0)]
    public static bool Every(ref RealTimeThrottle throttle, float seconds) =>
        throttle.TryRun(Stopwatch.GetTimestamp(), seconds);

    /// <param name="now">
    /// The current time, in the unit of <see cref="Stopwatch.GetTimestamp"/>.
    /// </param>
    /// <param name="seconds"><inheritdoc cref="Every" path="/param[@name='seconds']"/></param>
    internal bool TryRun(long now, float seconds)
    {
        if (_hasRun && !HasPassed(_lastRun, now, seconds))
        {
            return false;
        }

        _lastRun = now;
        _hasRun = true;
        return true;
    }

    /// <summary>
    /// Whether at least <paramref name="seconds"/> lie between two times in the unit of
    /// <see cref="Stopwatch.GetTimestamp"/>.
    /// </summary>
    internal static bool HasPassed(long since, long now, float seconds) =>
        (now - since) / (double)Stopwatch.Frequency >= seconds;
}
