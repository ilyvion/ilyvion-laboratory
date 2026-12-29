// MarkdownLite.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text;
using System.Text.RegularExpressions;

namespace ilyvion.Laboratory;

/// <summary>
/// Which GitHub-style admonition marker (<c>&gt; [!NOTE]</c> and friends, see
/// <see href="https://github.com/orgs/community/discussions/16925"/>) a blockquote started with, if
/// any. <see cref="None"/> marks a plain blockquote with no marker.
/// </summary>
internal enum AdmonitionKind
{
    None,
    Note,
    Tip,
    Important,
    Warning,
    Caution,
}

/// <summary>
/// A clickable link in a <see cref="MarkdownText"/>: its label is the characters from
/// <paramref name="Start"/> up to <paramref name="End"/> of <see cref="MarkdownText.RichText"/>,
/// counting the characters of rich text tags too.
/// </summary>
internal readonly record struct MarkdownLink(int Start, int End, string Url)
{
    public MarkdownLink Shift(int offset) => new(Start + offset, End + offset, Url);
}

/// <summary>
/// Text with rich text tags for inline formatting, and the links in it.
/// </summary>
internal readonly record struct MarkdownText(string RichText, IReadOnlyList<MarkdownLink> Links)
{
    /// <summary>
    /// Makes the whole text italic, keeping the links on their labels.
    /// </summary>
    public MarkdownText Italicized()
    {
        const string open = "<i>";
        return new($"{open}{RichText}</i>", [.. Links.Select(link => link.Shift(open.Length))]);
    }
}

/// <summary>
/// One paragraph-level chunk of <see cref="MarkdownLite.ToBlocks"/> output: either a run of plain
/// text (<see cref="IsBlockquote"/> false, <see cref="Admonition"/> <see cref="AdmonitionKind.None"/>)
/// or a single blockquote's body. Rendering the block-level presentation (backgrounds, side bars,
/// icons) is left to the caller - <see cref="Text"/> only carries inline formatting and links.
/// </summary>
internal readonly record struct MarkdownBlock(
    bool IsBlockquote,
    AdmonitionKind Admonition,
    MarkdownText Text
)
{
    public string RichText => Text.RichText;
}

/// <summary>
/// Converts a small Markdown subset - bold, italic, inline code, links, backslash escapes, naked
/// URLs, and GitHub-style blockquotes/admonitions - into paragraph-level <see cref="MarkdownBlock"/>
/// values whose <see cref="MarkdownBlock.RichText"/> uses the rich text tags Unity's legacy IMGUI
/// label renderer understands (<see href="https://docs.unity3d.com/Manual/UIE-supported-tags.html"/>),
/// used to display <see cref="UpdateDef"/>/<see cref="ChangeLogParser"/> content via
/// <c>Widgets.Label</c>. IMGUI has no tag for links, so they are returned next to the rich text.
/// </summary>
internal static class MarkdownLite
{
    public const string CodeColorHex = "#8caaee";

    // Unity's rich text parser recognizes '<...>' as a tag regardless of whether it knows it, and
    // silently swallows the whole span when it doesn't - so any literal '<'/'>' left in the text
    // has to be swapped for lookalikes before it reaches Widgets.Label.
    private const char EscapedLessThan = '‹';
    private const char EscapedGreaterThan = '›';

    private static readonly Regex EscapePattern = new(
        @"\\([\\`*_\[\]()<>])",
        RegexOptions.Compiled
    );
    private static readonly Regex CodePattern = new("`([^`]+)`", RegexOptions.Compiled);

    // The content is made of other characters, whole "*italic*" spans and single asterisks, so that
    // in "***both***" the inner asterisks belong to the content. The group is atomic to keep
    // unclosed bold text with many asterisks from backtracking exponentially. The underscore form
    // works the same way, except that underscores inside a word are part of the word.
    private static readonly Regex BoldPattern = new(
        @"\*\*(?<text>(?>[^*]|\*(?!\s)[^*]+\*(?=\*\*|[^*]|$)|(?<!\*)\*(?!\*))+?)\*\*"
            + @"|(?<![^\W_])__(?<text>(?>[^_]|(?<=[^\W_])_+(?=[^\W_])"
            + @"|_(?!\s)(?>[^_]|(?<=[^\W_])_+(?=[^\W_]))+_(?=__|\W|$)|(?<!_)_(?!_))+?)__(?![^\W_])",
        RegexOptions.Compiled
    );

    // Underscores inside a word, such as a def name, are part of the word.
    private static readonly Regex ItalicPattern = new(
        @"\*(.+?)\*|(?<!\w)_(.+?)_(?!\w)",
        RegexOptions.Compiled
    );

    // The label's second branch allows one level of nested "[...]" (e.g. a "[JGH]" tag prefix
    // before the link text) to appear literally inside the label without prematurely closing it;
    // the URL's does the same for "(...)". Anything after the URL (a link title) is ignored.
    private static readonly Regex LinkPattern = new(
        @"\[(?<label>(?:[^\[\]]|\[[^\[\]]*\])+)\]"
            + @"\(\s*(?<url>(?:[^()\s]|\([^()\s]*\))+)(?:\s[^)]*)?\)",
        RegexOptions.Compiled
    );
    private static readonly Regex NakedUrlPattern = new(
        $@"https?://[^\s{EscapedLessThan}{EscapedGreaterThan}]+",
        RegexOptions.Compiled
    );
    private static readonly Regex BlockquoteLinePattern = new(
        @"^[ \t]*>[ \t]?(?<text>.*)$",
        RegexOptions.Compiled
    );
    private static readonly Regex AdmonitionMarkerPattern = new(
        @"^\[!(?<type>NOTE|TIP|IMPORTANT|WARNING|CAUTION)\]$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase
    );

    // Backslash-escaped characters are swapped out for a private-use placeholder before any
    // markdown/tag processing runs, so e.g. "\*" can't be mistaken for bold/italic syntax, then
    // swapped back to the literal character (or its escaped lookalike, for '<'/'>') at the end.
    private const char EscapedCharBase = '\uE000';

    // Each formatting pass in AppendLine swaps its output for a placeholder from this range too,
    // so e.g. a "**" pair introduced by an earlier pass's substitution (or literal markup inside a
    // code span) can't be picked up and reformatted by a later pass. AppendExpanded turns the
    // placeholders back into their real text.
    private const char FormattedSpanBase = '\uF000';

    // Trailing punctuation (e.g. the '.' ending a sentence, or a ')' closing a parenthetical) and
    // emphasis markers are excluded from the link itself so it still reads naturally in
    // surrounding prose.
    private const string UrlTrailingPunctuation = ".,;:!?)]*_";

    // Content can hold placeholders of other spans. Url is null for anything but a link.
    private readonly record struct FormattedSpan(
        string Open,
        string Content,
        string Close,
        string? Url = null
    );

    private static int NakedUrlLength(string url)
    {
        var length = url.Length;
        while (length > 0 && UrlTrailingPunctuation.Contains(url[length - 1]))
        {
            // A ')' that closes a '(' in the URL is part of the URL.
            if (
                url[length - 1] == ')'
                && url.Take(length).Count(c => c == '(') >= url.Take(length).Count(c => c == ')')
            )
            {
                break;
            }

            length--;
        }

        return length;
    }

    /// <summary>
    /// Whether <paramref name="url"/> is a web or Steam address, as opposed to e.g. a relative path
    /// or a local file.
    /// </summary>
    private static bool IsOpenable(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https" or "steam";

    private static char RestoreEscapedChar(char c, List<char> escapedChars) =>
        c >= EscapedCharBase && c < EscapedCharBase + escapedChars.Count
            ? escapedChars[c - EscapedCharBase]
            : c;

    private static void AppendExpanded(
        string text,
        List<FormattedSpan> spans,
        List<char> escapedChars,
        StringBuilder builder,
        List<MarkdownLink> links
    )
    {
        foreach (var c in text)
        {
            if (c < FormattedSpanBase || c >= FormattedSpanBase + spans.Count)
            {
                _ = builder.Append(
                    RestoreEscapedChar(c, escapedChars) switch
                    {
                        '<' => EscapedLessThan,
                        '>' => EscapedGreaterThan,
                        var original => original,
                    }
                );
                continue;
            }

            var span = spans[c - FormattedSpanBase];
            _ = builder.Append(span.Open);
            var start = builder.Length;
            AppendExpanded(span.Content, spans, escapedChars, builder, links);
            if (span.Url != null && IsOpenable(span.Url))
            {
                links.Add(new MarkdownLink(start, builder.Length, span.Url));
            }
            _ = builder.Append(span.Close);
        }
    }

    private static void AppendLine(
        string line,
        List<char> escapedChars,
        StringBuilder builder,
        List<MarkdownLink> links
    )
    {
        var spans = new List<FormattedSpan>();

        string Protect(string open, string content, string close, string? url = null)
        {
            spans.Add(new FormattedSpan(open, content, close, url));
            return ((char)(FormattedSpanBase + spans.Count - 1)).ToString();
        }

        string ProtectColored(string content, string? url = null)
        {
            return Protect($"<color={CodeColorHex}>", content, "</color>", url);
        }

        string ProtectLink(string label, string url)
        {
            var realUrl = string.Concat(url.Select(c => RestoreEscapedChar(c, escapedChars)));
            return ProtectColored(label, realUrl);
        }

        string ProtectEmphasis(string text)
        {
            text = BoldPattern.Replace(
                text,
                m => Protect("<b>", ProtectEmphasis(m.Groups["text"].Value), "</b>")
            );
            return ItalicPattern.Replace(
                text,
                m =>
                    Protect(
                        "<i>",
                        ProtectEmphasis(
                            m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value
                        ),
                        "</i>"
                    )
            );
        }

        line = line.Replace('<', EscapedLessThan).Replace('>', EscapedGreaterThan);
        line = CodePattern.Replace(line, m => ProtectColored(m.Groups[1].Value));

        // Links go before emphasis, so that '*' and '_' in a URL stay part of it.
        line = LinkPattern.Replace(
            line,
            m => ProtectLink(ProtectEmphasis(m.Groups["label"].Value), m.Groups["url"].Value)
        );
        line = NakedUrlPattern.Replace(
            line,
            m =>
            {
                var length = NakedUrlLength(m.Value);
                var url = m.Value[..length];
                var trailing = m.Value[length..];
                return $"{ProtectLink(url, url)}{trailing}";
            }
        );
        line = ProtectEmphasis(line);

        AppendExpanded(line, spans, escapedChars, builder, links);
    }

    private static MarkdownText RenderLines(IEnumerable<string> lines, List<char> escapedChars)
    {
        var builder = new StringBuilder();
        var links = new List<MarkdownLink>();
        var isFirst = true;
        foreach (var line in lines)
        {
            if (!isFirst)
            {
                _ = builder.Append('\n');
            }
            isFirst = false;

            AppendLine(line, escapedChars, builder, links);
        }

        return new MarkdownText(builder.ToString(), links);
    }

    private static MarkdownBlock RenderBlockquote(List<string> quoteLines, List<char> escapedChars)
    {
        var admonitionMatch =
            quoteLines.Count > 0
                ? AdmonitionMarkerPattern.Match(quoteLines[0].Trim())
                : Match.Empty;

        var admonition = admonitionMatch.Success
#if v1_6_OR_GREATER
            ? Enum.Parse<AdmonitionKind>(admonitionMatch.Groups["type"].Value, true)
#else
            ? (AdmonitionKind)
                Enum.Parse(typeof(AdmonitionKind), admonitionMatch.Groups["type"].Value, true)
#endif
            : AdmonitionKind.None;

        var bodyLines = admonitionMatch.Success ? quoteLines.Skip(1) : quoteLines;
        var body = RenderLines(bodyLines.Where(line => line.Length > 0), escapedChars);

        return new MarkdownBlock(true, admonition, body);
    }

    public static List<MarkdownBlock> ToBlocks(string text)
    {
        var escapedChars = new List<char>();
        text = EscapePattern.Replace(
            text,
            match =>
            {
                escapedChars.Add(match.Groups[1].Value[0]);
                return ((char)(EscapedCharBase + escapedChars.Count - 1)).ToString();
            }
        );

        var lines = Regex.Split(text, "\r\n|\r|\n");
        var blocks = new List<MarkdownBlock>();
        var textLines = new List<string>();

        void FlushText()
        {
            if (textLines.Count == 0)
            {
                return;
            }

            blocks.Add(
                new MarkdownBlock(false, AdmonitionKind.None, RenderLines(textLines, escapedChars))
            );
            textLines = [];
        }

        var lineIndex = 0;
        while (lineIndex < lines.Length)
        {
            var match = BlockquoteLinePattern.Match(lines[lineIndex]);
            if (!match.Success)
            {
                textLines.Add(lines[lineIndex]);
                lineIndex++;
                continue;
            }

            FlushText();

            var quoteLines = new List<string>();
            while (
                lineIndex < lines.Length
                && (match = BlockquoteLinePattern.Match(lines[lineIndex])).Success
            )
            {
                quoteLines.Add(match.Groups["text"].Value);
                lineIndex++;
            }

            blocks.Add(RenderBlockquote(quoteLines, escapedChars));
        }

        FlushText();
        return blocks;
    }

    /// <summary>
    /// Converts <paramref name="text"/> to a single text, for callers that render a single-line
    /// label rather than a full <see cref="ToBlocks"/>-aware block layout. Any blockquote content
    /// is folded in as italicized inline text since there's no block-level decoration (side bar,
    /// icon) to draw here.
    /// </summary>
    public static MarkdownText ToText(string text)
    {
        var builder = new StringBuilder();
        var links = new List<MarkdownLink>();
        var isFirst = true;
        foreach (var block in ToBlocks(text))
        {
            if (!isFirst)
            {
                _ = builder.Append('\n');
            }
            isFirst = false;

            var blockText = block.IsBlockquote ? block.Text.Italicized() : block.Text;
            var offset = builder.Length;
            links.AddRange(blockText.Links.Select(link => link.Shift(offset)));
            _ = builder.Append(blockText.RichText);
        }

        return new MarkdownText(builder.ToString(), links);
    }

    /// <summary>
    /// The rich text of <see cref="ToText"/>, without its links.
    /// </summary>
    public static string ToRichText(string text) => ToText(text).RichText;
}
