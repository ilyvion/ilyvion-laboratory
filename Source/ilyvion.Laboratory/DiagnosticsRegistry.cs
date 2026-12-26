// DiagnosticsRegistry.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Holds the problems that the library has detected in the mods using it since the game started, and
/// which patches and integrations the mods have applied with it. Recording works from any thread, and before defs and translations are loaded.
/// </summary>
internal sealed class DiagnosticsRegistry
{
    /// <summary>
    /// The registry the library records in. Tests substitute their own.
    /// </summary>
    internal static DiagnosticsRegistry Current { get; set; } = new();

    private readonly Lock _gate = new();
    private readonly List<DiagnosticEvent> _events = [];
    private readonly HashSet<PatchSet> _patchSets = [];
    private readonly List<IntegrationResult> _integrations = [];

    /// <summary>Adds patches that a mod has applied or tried to apply.</summary>
    internal void Record(PatchSet patchSet)
    {
        lock (_gate)
        {
            _ = _patchSets.Add(patchSet);
        }
    }

    /// <summary>Adds the outcome of a mod's integration with another mod.</summary>
    internal void Record(IntegrationResult integration)
    {
        lock (_gate)
        {
            _integrations.Add(integration);
        }
    }

    /// <summary>A copy of the patch sets recorded so far.</summary>
    internal List<PatchSet> GetPatchSets()
    {
        lock (_gate)
        {
            return [.. _patchSets];
        }
    }

    /// <summary>A copy of the integrations recorded so far, in order.</summary>
    internal List<IntegrationResult> GetIntegrations()
    {
        lock (_gate)
        {
            return [.. _integrations];
        }
    }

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
