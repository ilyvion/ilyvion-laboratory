// HealthReportSchedule.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Decides when to save the health report: soon after a problem was recorded, but once for problems
/// that come together, and not often while there are new ones all the time.
/// </summary>
internal sealed class HealthReportSchedule
{
    /// <summary>How many seconds to wait for more problems after the first one.</summary>
    internal const float Delay = 2f;

    /// <summary>The least number of seconds between two reports with new problems.</summary>
    internal const float MinInterval = 60f;

    /// <summary>
    /// The least number of seconds after a report until one is saved because a known problem
    /// happened again.
    /// </summary>
    internal const float KnownProblemInterval = 300f;

    private int _savedVersion;
    private long _savedRecordingNumber;
    private float? _outdatedSince;
    private float? _lastSaved;
    private float? _lastSavedNewProblem;

    /// <summary>
    /// Whether to save the report now. For a known problem that happens again, that is only after
    /// <see cref="KnownProblemInterval"/>, since it can happen in every tick. The caller is expected
    /// to save it when this returns <see langword="true"/>.
    /// </summary>
    /// <param name="problemVersion">
    /// The current <see cref="DiagnosticsRegistry.ProblemVersion"/>.
    /// </param>
    /// <param name="recordingNumber">
    /// The current <see cref="DiagnosticsRegistry.LastRecordingNumber"/>.
    /// </param>
    /// <param name="now">The current time in seconds.</param>
    internal bool IsDue(int problemVersion, long recordingNumber, float now)
    {
        if (problemVersion == _savedVersion)
        {
            if (
                recordingNumber == _savedRecordingNumber
                || !(now - _lastSaved >= KnownProblemInterval)
            )
            {
                return false;
            }
            _savedRecordingNumber = recordingNumber;
            _lastSaved = now;
            return true;
        }
        _outdatedSince ??= now;
        // Reports about known problems don't count, so that they never hold up a new one.
        if (now - _outdatedSince < Delay || now - _lastSavedNewProblem < MinInterval)
        {
            return false;
        }
        _savedVersion = problemVersion;
        _savedRecordingNumber = recordingNumber;
        _outdatedSince = null;
        _lastSaved = now;
        _lastSavedNewProblem = now;
        return true;
    }

    /// <summary>
    /// Whether to save the report now that the game is closing: if there is a problem that isn't
    /// saved yet, or a known one happened again, however recent it or the last report is. The caller
    /// is expected to do so when this returns <see langword="true"/>.
    /// </summary>
    /// <param name="problemVersion">
    /// The current <see cref="DiagnosticsRegistry.ProblemVersion"/>.
    /// </param>
    /// <param name="recordingNumber">
    /// The current <see cref="DiagnosticsRegistry.LastRecordingNumber"/>.
    /// </param>
    internal bool IsDueWhenQuitting(int problemVersion, long recordingNumber)
    {
        if (problemVersion == _savedVersion && recordingNumber == _savedRecordingNumber)
        {
            return false;
        }
        _savedVersion = problemVersion;
        _savedRecordingNumber = recordingNumber;
        _outdatedSince = null;
        return true;
    }
}
