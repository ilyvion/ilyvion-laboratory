// HarmonyTraceException.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

/// <summary>
/// An exception whose text is like that of any exception on RimWorld 1.6 and earlier, where the
/// Harmony mod writes each stack trace only once, and a reference to it from then on.
/// </summary>
#pragma warning disable CA1032, CA1064 // Only thrown and made by tests, which always give it a trace
internal sealed class HarmonyTraceException(
    string message,
    string trace,
    Exception? innerException = null
) : Exception(message, innerException)
#pragma warning restore CA1032, CA1064
{
    private static readonly HashSet<string> _seenTraces = [];

    /// <summary>The start of the text of a trace, by which later ones refer to it.</summary>
    internal static string ReferenceTo(string trace) =>
        $"[Ref {StringComparer.Ordinal.GetHashCode(trace):X}]";

    internal static void ForgetTraces()
    {
        _seenTraces.Clear();
        ExceptionText.Clear();
    }

    public override string ToString()
    {
        var inner =
            InnerException == null
                ? ""
                : $" ---> {InnerException}\n  --- End of inner exception stack trace ---";
        var text = _seenTraces.Add(trace)
            ? $"\n{trace}"
            : " Duplicate stacktrace, see ref for original";
        return $"{nameof(HarmonyTraceException)}: {Message}{inner}\n{ReferenceTo(trace)}{text}";
    }
}
