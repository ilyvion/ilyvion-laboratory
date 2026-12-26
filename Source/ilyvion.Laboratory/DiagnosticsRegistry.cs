// DiagnosticsRegistry.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text;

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

    /// <summary>
    /// Groups <paramref name="events"/> by the mod they belong to, with those of no known mod last,
    /// under <see langword="null"/>.
    /// </summary>
    /// <param name="events">The events to group.</param>
    /// <param name="modOf">Gives the mod that has an assembly, if any.</param>
    internal static List<IGrouping<TMod?, DiagnosticEvent>> GroupByMod<TMod>(
        IEnumerable<DiagnosticEvent> events,
        Func<Assembly, TMod?> modOf
    )
        where TMod : class =>
        [
            .. events
                .GroupBy(e => e.Sources.Select(modOf).FirstOrDefault(mod => mod != null))
                .OrderBy(group => group.Key == null),
        ];

    /// <summary>
    /// The untranslated text of <paramref name="groups"/>, for sending to mod authors.
    /// </summary>
    /// <param name="groups">The events, grouped by mod.</param>
    /// <param name="nameOf">Gives the name to show for a mod.</param>
    internal static string FormatReport<TMod>(
        IEnumerable<IGrouping<TMod?, DiagnosticEvent>> groups,
        Func<TMod, string> nameOf
    )
        where TMod : class
    {
        var report = new StringBuilder();
        foreach (var group in groups)
        {
            if (report.Length > 0)
            {
                _ = report.Append('\n');
            }
            _ = report.Append(group.Key == null ? "Unknown mod" : nameOf(group.Key)).Append(":\n");
            foreach (var diagnosticEvent in group)
            {
                _ = report.Append("- ").Append(diagnosticEvent.ReportText).Append('\n');
            }
        }
        return report.ToString();
    }
}
