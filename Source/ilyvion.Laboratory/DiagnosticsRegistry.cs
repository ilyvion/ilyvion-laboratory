// DiagnosticsRegistry.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Holds the problems that the library has detected in the mods using it since the game started.
/// Recording works from any thread, and before defs and translations are loaded.
/// </summary>
internal sealed class DiagnosticsRegistry
{
    /// <summary>
    /// The registry the library records in. Tests substitute their own.
    /// </summary>
    internal static DiagnosticsRegistry Current { get; set; } = new();

    private readonly Lock _gate = new();
    private readonly List<DiagnosticEvent> _events = [];

    /// <summary>
    /// Adds <paramref name="diagnosticEvent"/>, in place of an earlier one about the same problem.
    /// </summary>
    internal void Record(DiagnosticEvent diagnosticEvent)
    {
        lock (_gate)
        {
            var index = _events.FindIndex(diagnosticEvent.ReportsSameProblemAs);
            if (index >= 0)
            {
                _events[index] = diagnosticEvent;
            }
            else
            {
                _events.Add(diagnosticEvent);
            }
        }
    }

    /// <summary>
    /// A copy of the events recorded so far, in the order in which their problems first occurred.
    /// </summary>
    internal List<DiagnosticEvent> GetEvents()
    {
        lock (_gate)
        {
            return [.. _events];
        }
    }
}
