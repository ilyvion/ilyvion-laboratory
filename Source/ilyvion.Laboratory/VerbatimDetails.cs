// VerbatimDetails.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;

namespace ilyvion.Laboratory;

/// <summary>
/// Puts names and error messages in a translation without changing them. The game capitalizes what
/// comes after a colon, a line break or the end of a sentence in a translation with arguments, and
/// removes what is in angle brackets when it is converted to a string, also in the arguments. So
/// <see cref="Add"/> gives a placeholder to pass as the argument, and <see cref="InsertInto"/>
/// replaces the placeholders in the finished text.
/// </summary>
/// <example>
/// <code>
/// VerbatimDetails details = new();
/// return details.InsertInto(LanguageData.Some.Text(details.Add(typeName), count));
/// </code>
/// </example>
internal sealed class VerbatimDetails
{
    // Private use characters, which are in no translation. The game capitalizes the first letter or
    // digit of a sentence, so the digit keeps it from capitalizing what follows the placeholder.
    private const char Start = '\uE000';
    private const char End = '\uE001';

    private static readonly Regex _placeholder = new($"{Start}([0-9]+){End}");

    private readonly List<string> _details = [];

    /// <summary>
    /// Keeps <paramref name="detail"/> for <see cref="InsertInto"/>, and returns its placeholder.
    /// </summary>
    internal string Add(string? detail)
    {
        _details.Add(detail ?? "");
        return $"{Start}{_details.Count - 1}{End}";
    }

    /// <summary>
    /// Replaces the placeholders from <see cref="Add"/> in <paramref name="text"/> with the details.
    /// </summary>
    internal string InsertInto(string text) =>
        _placeholder.Replace(
            text,
            match =>
                int.TryParse(match.Groups[1].Value, out var index) && index < _details.Count
                    ? _details[index]
                    : match.Value
        );
}
