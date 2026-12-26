// ReportAnonymizer.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;

namespace ilyvion.Laboratory;

/// <summary>
/// Removes Steam IDs from a text that is meant to be posted publicly, and the player's user name and
/// folders whose names can be personal from the paths in it. Paths are recognized with either kind
/// of slash, and with doubled ones.
/// </summary>
internal sealed class ReportAnonymizer
{
    private const string UserPlaceholder = "USER";
    private const string Slash = @"[\\/]+";

    private static readonly char[] _slashes = ['\\', '/'];

    // The folder after one that holds a folder for each user. A name with spaces in it can only be
    // told from the text after it if the path goes on.
    private static readonly Regex UserFolderPattern = new(
        $"""(?<=[\\/](?:home|users|media|documents and settings){Slash})(?:[^\\/\r\n:*?"<>|]+(?=[\\/])|[^\\/\s:*?"<>|'`,;)]+)""",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    );

    // The 64-bit ID of a personal account, which all start with the same digits.
    private static readonly Regex SteamIdPattern = new(
        @"(?<![0-9])7656119[0-9]{10}(?![0-9])",
        RegexOptions.Compiled
    );

    private readonly List<(Regex Pattern, string Replacement)> _replacements = [];

    /// <param name="userName">The player's user name on their computer.</param>
    /// <param name="folders">
    /// Folders to replace, each with what to show for it. Those without a path are ignored.
    /// </param>
    internal ReportAnonymizer(
        string? userName,
        IEnumerable<(string? Path, string Replacement)> folders
    )
    {
        // A folder comes before the ones it is in.
        foreach (var (path, replacement) in folders.OrderByDescending(f => f.Path?.Length ?? 0))
        {
            var names = path?.Split(_slashes, StringSplitOptions.RemoveEmptyEntries) ?? [];
            // The root of a drive or of the file system says nothing about the player.
            if (names.Length == 0 || (names.Length == 1 && names[0][^1] == ':'))
            {
                continue;
            }
            var root = _slashes.Contains(path![0]) ? Slash : "";
            Add(
                $@"(?<!\w){root}{string.Join(Slash, names.Select(Regex.Escape))}(?![\w-])",
                replacement
            );
        }

        if (!string.IsNullOrWhiteSpace(userName))
        {
            Add($@"(?<=[\\/]){Regex.Escape(userName!)}(?![\w-])", UserPlaceholder);
        }
    }

    private void Add(string pattern, string replacement) =>
        _replacements.Add(
            (
                new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
                replacement
            )
        );

    internal string Anonymize(string text)
    {
        foreach (var (pattern, replacement) in _replacements)
        {
            text = pattern.Replace(text, _ => replacement);
        }
        text = UserFolderPattern.Replace(text, UserPlaceholder);
        return SteamIdPattern.Replace(text, "[Steam Id redacted]");
    }
}
