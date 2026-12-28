// LogThrottle.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;

namespace ilyvion.Laboratory;

/// <summary>
/// Remembers when a message was last logged and how many were left out since, for
/// <see cref="IlyvionMod.LogWarningThrottled"/>, <see cref="IlyvionMod.LogErrorThrottled"/> and
/// <see cref="IlyvionMod.LogExceptionThrottled"/>. With the default value, nothing was logged yet.
/// </summary>
/// <remarks>
/// Keep it in a field that isn't <see langword="readonly"/>, and pass that field by reference. It
/// has no lock: if several threads log with the same one at the same time, a message too many can be
/// logged, and the number of those left out can be wrong.
/// </remarks>
[SinceVersion(0, 38, 0)]
#pragma warning disable CA1815 // Only used by reference, so nothing compares two of them.
public struct LogThrottle
#pragma warning restore CA1815
{
    private bool _hasLogged;
    private long _loggedAt;
    private int _leftOut;

    /// <summary>
    /// Whether to log a message now. If not, it is counted as left out.
    /// </summary>
    /// <param name="now">
    /// The current time, in the unit of <see cref="Stopwatch.GetTimestamp"/>.
    /// </param>
    /// <param name="intervalSeconds">
    /// How many seconds must have passed since a message was last logged.
    /// </param>
    /// <param name="leftOut">
    /// How many messages were left out since then, if this one is to be logged; otherwise 0.
    /// </param>
    internal bool ShouldLog(long now, float intervalSeconds, out int leftOut)
    {
        if (_hasLogged && (now - _loggedAt) / (double)Stopwatch.Frequency < intervalSeconds)
        {
            _leftOut++;
            leftOut = 0;
            return false;
        }

        leftOut = _leftOut;
        _leftOut = 0;
        _loggedAt = now;
        _hasLogged = true;
        return true;
    }
}
