// LogAssertions.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

/// <summary>Reads and checks the messages in the game's log.</summary>
internal static class LogAssertions
{
    /// <summary>Returns every logged text that ends with <paramref name="message"/>.</summary>
    internal static List<string> LoggedTexts(string message) =>
        [
            .. Log
                .Messages.Select(m => m.text)
                .Where(t => t.EndsWith(message, StringComparison.Ordinal)),
        ];

    /// <summary>
    /// Expects exactly one logged text to end with <paramref name="message"/>, and to be it with
    /// <paramref name="expectedPrefix"/> and a space in front.
    /// </summary>
    internal static void ExpectLoggedOnce(string expectedPrefix, string message)
    {
        var texts = LoggedTexts(message);
        Expect.AreEqual(1, texts.Count);
        Expect.AreEqual($"{expectedPrefix} {message}", texts.FirstOrDefault());
    }
}
