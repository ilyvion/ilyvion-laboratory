// DiagnosticsRegistry.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Holds the problems that the library has detected in the mods using it since the game started, and
/// which patches, integrations and injected fields of the mods it has applied. Recording works from
/// any thread, and before defs and translations are loaded.
/// </summary>
internal sealed class DiagnosticsRegistry
{
    /// <summary>
    /// The registry the library records in. Tests substitute their own.
    /// </summary>
    internal static DiagnosticsRegistry Current { get; set; } = new();

    /// <summary>
    /// How many different coroutine failures are kept for each mod. Mods can name their coroutines
    /// after what they work on, so there is no end to the names.
    /// </summary>
    internal const int MaxCoroutineFailures = 20;

    private long _lastRecordingNumber;
    private int _problemVersion;

    /// <summary>
    /// A number that changes when a problem is recorded that is new or has another status than
    /// before, but not when a known one just happens again. It is 0 until the first problem.
    /// </summary>
    internal int ProblemVersion => Volatile.Read(ref _problemVersion);

    /// <summary>
    /// How many failures that can happen repeatedly were recorded, known ones included. Unlike
    /// <see cref="ProblemVersion"/>, it changes each time one happens again.
    /// </summary>
    internal long LastRecordingNumber => Interlocked.Read(ref _lastRecordingNumber);

    private readonly Lock _gate = new();
    private readonly List<DiagnosticEvent> _events = [];
    private readonly HashSet<PatchSet> _patchSets = [];
    private readonly List<IntegrationResult> _integrations = [];
    private readonly HashSet<InjectedField> _injectedFields = [];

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

    /// <summary>Adds an injected field that the library has bound.</summary>
    internal void Record(InjectedField injectedField)
    {
        lock (_gate)
        {
            _ = _injectedFields.Add(injectedField);
        }
    }

    /// <summary>A copy of the bound injected fields recorded so far.</summary>
    internal List<InjectedField> GetInjectedFields()
    {
        lock (_gate)
        {
            return [.. _injectedFields];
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
            if (diagnosticEvent is RepeatedFailureEvent failure)
            {
                failure.RecordingNumber = Interlocked.Increment(ref _lastRecordingNumber);
            }

            var index = _events.FindIndex(diagnosticEvent.ReportsSameProblemAs);
            if (index >= 0)
            {
                var earlierStatus = _events[index].Status;
                diagnosticEvent.Number = _events[index].Number;
                diagnosticEvent.Continue(_events[index]);
                _events[index] = diagnosticEvent;
                if (diagnosticEvent.Status != earlierStatus)
                {
                    _ = Interlocked.Increment(ref _problemVersion);
                }
            }
            else
            {
                if (diagnosticEvent is CoroutineFailedEvent coroutineFailure)
                {
                    MakeRoomFor(coroutineFailure);
                }
                diagnosticEvent.Number =
                    _events
                        .Where(diagnosticEvent.HasSameSubjectAs)
                        .Select(other => other.Number)
                        .DefaultIfEmpty(0)
                        .Max() + 1;
                _events.Add(diagnosticEvent);
                _ = Interlocked.Increment(ref _problemVersion);
            }
        }
    }

    /// <summary>
    /// Removes the failure of a coroutine of the same mod that happened the longest ago, if there
    /// are as many as are kept.
    /// </summary>
    private void MakeRoomFor(CoroutineFailedEvent failure)
    {
        var others = _events
            .OfType<CoroutineFailedEvent>()
            .Where(other => other.Sources.SequenceEqual(failure.Sources))
            .OrderBy(other => other.RecordingNumber)
            .ToList();
        if (others.Count >= MaxCoroutineFailures)
        {
            _ = _events.Remove(others[0]);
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
