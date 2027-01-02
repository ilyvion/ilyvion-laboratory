// ExceptionText.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

using System.Diagnostics;
using System.Text.RegularExpressions;

namespace ilyvion.Laboratory;

/// <summary>
/// The text of exceptions, with the stack traces that the Harmony mod leaves out of it.
/// </summary>
/// <remarks>
/// On RimWorld 1.6 and earlier, the Harmony mod writes a stack trace in full only the first time that
/// any exception with it is turned into text, and a reference to that from then on. The full one is
/// lost for the player if it wasn't written to the log or to where the reference ends up.
/// </remarks>
internal static class ExceptionText
{
    private const int MaxTraces = 200;

    private static readonly Regex _references = new(@"\[Ref [0-9A-F]+\]");
    private static readonly Regex _fullTraces = new(
        @"(?<reference>\[Ref [0-9A-F]+\])\r?\n"
            + @"(?<trace>.*?)(?=\r?\n\s*--- End of inner exception stack trace|<---|\z)",
        RegexOptions.Singleline
    );
    private static readonly Regex _duplicates = new(
        @"(?<reference>\[Ref [0-9A-F]+\]) Duplicate stacktrace, see ref for original"
    );

    private static readonly Dictionary<string, Trace> _traces = [];

    private sealed class Trace(string text)
    {
        public string Text { get; } = text;

        public bool IsLogged { get; set; }
    }

    /// <summary>The text with every stack trace in full, for anything but the log.</summary>
    /// <param name="exception">The exception.</param>
    internal static string Of(Exception exception) => GetText(exception, isForLog: false);

    /// <summary>
    /// The text for the log. A stack trace is only a reference if the log has it in full already.
    /// </summary>
    /// <param name="exception">The exception.</param>
    internal static string ForLog(Exception exception) => GetText(exception, isForLog: true);

    private static string GetText(Exception exception, bool isForLog)
    {
        var text = exception.ToString();
        if (!_references.IsMatch(text))
        {
            return text;
        }

        lock (_traces)
        {
            foreach (Match match in _fullTraces.Matches(text))
            {
                if (_traces.Count >= MaxTraces)
                {
                    _traces.Clear();
                }
                _traces[match.Groups["reference"].Value] = new(match.Groups["trace"].Value)
                {
                    IsLogged = isForLog,
                };
            }
            return _duplicates.Replace(
                text,
                match => Complete(match, text, exception, isForLog) ?? match.Value
            );
        }
    }

    /// <summary>
    /// The full stack trace for a reference, or <see langword="null"/> to keep the reference.
    /// </summary>
    private static string? Complete(Match match, string text, Exception exception, bool isForLog)
    {
        var reference = match.Groups["reference"].Value;
        if (!_traces.TryGetValue(reference, out var trace))
        {
            // Something else was given the full one, which is usually the log.
            return !isForLog && TraceAt(match.Index, text, exception) is { } withoutPatches
                ? $"{reference}\n{withoutPatches}"
                : null;
        }
        if (isForLog)
        {
            if (trace.IsLogged)
            {
                return null;
            }
            trace.IsLogged = true;
        }
        return $"{reference}\n{trace.Text}";
    }

    /// <summary>
    /// The stack trace that the reference at <paramref name="index"/> is for, as the runtime writes
    /// it, or <see langword="null"/> if that isn't clear.
    /// </summary>
    private static string? TraceAt(int index, string text, Exception exception)
    {
        List<StackTrace> innermostFirst = [];
        for (var e = exception; e != null; e = e.InnerException)
        {
            StackTrace trace = new(e, fNeedFileInfo: true);
            if (trace.FrameCount > 0)
            {
                innermostFirst.Insert(0, trace);
            }
        }
        var references = _references.Matches(text).Cast<Match>().ToList();
        return references.Count == innermostFirst.Count
            ? innermostFirst[references.FindIndex(r => r.Index == index)].ToString().TrimEnd()
            : null;
    }

    /// <summary>Forgets the stack traces, for tests.</summary>
    internal static void Clear()
    {
        lock (_traces)
        {
            _traces.Clear();
        }
    }
}
