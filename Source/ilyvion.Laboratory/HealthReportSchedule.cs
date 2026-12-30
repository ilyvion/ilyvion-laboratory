// HealthReportSchedule.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Decides when to save the health report: soon after a problem was recorded, but once for problems
/// that come together, and not often while there are new ones all the time.
/// </summary>
internal sealed class HealthReportSchedule
{
    /// <summary>How many seconds to wait for more problems after the first one.</summary>
    internal const float Delay = 2f;

    /// <summary>The least number of seconds between two reports.</summary>
    internal const float MinInterval = 60f;

    private int _savedVersion;
    private float? _outdatedSince;
    private float? _lastSaved;

    /// <summary>
    /// Whether to save the report now. The caller is expected to do so when this returns
    /// <see langword="true"/>.
    /// </summary>
    /// <param name="problemVersion">
    /// The current <see cref="DiagnosticsRegistry.ProblemVersion"/>.
    /// </param>
    /// <param name="now">The current time in seconds.</param>
    internal bool IsDue(int problemVersion, float now)
    {
        if (problemVersion == _savedVersion)
        {
            return false;
        }
        _outdatedSince ??= now;
        if (now - _outdatedSince < Delay || now - _lastSaved < MinInterval)
        {
            return false;
        }
        _savedVersion = problemVersion;
        _outdatedSince = null;
        _lastSaved = now;
        return true;
    }

    /// <summary>
    /// Whether to save the report now that the game is closing: if there is a problem that isn't
    /// saved yet, however recent it or the last report is. The caller is expected to do so when this
    /// returns <see langword="true"/>.
    /// </summary>
    /// <param name="problemVersion">
    /// The current <see cref="DiagnosticsRegistry.ProblemVersion"/>.
    /// </param>
    internal bool IsDueWhenQuitting(int problemVersion)
    {
        if (problemVersion == _savedVersion)
        {
            return false;
        }
        _savedVersion = problemVersion;
        _outdatedSince = null;
        return true;
    }
}
