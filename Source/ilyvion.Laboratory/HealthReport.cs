// HealthReport.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text;
using System.Text.RegularExpressions;

namespace ilyvion.Laboratory;

/// <summary>
/// A mod as the <see cref="HealthReport"/> shows it.
/// </summary>
/// <param name="Name">The mod's name.</param>
/// <param name="PackageId">The mod's package ID.</param>
/// <param name="Version">
/// The version as the mod gives it, or <see langword="null"/> if it isn't known.
/// </param>
internal sealed record ReportedMod(string Name, string PackageId, string? Version);

/// <summary>
/// What a subsystem adds to the <see cref="HealthReport"/> besides its events.
/// </summary>
/// <param name="Title">The heading, in English.</param>
/// <param name="Items">The texts to list, in English. Each can have several lines.</param>
internal sealed record HealthReportSection(string Title, IReadOnlyList<string> Items);

/// <summary>
/// Writes the health of the mods as Markdown, in English, for a bug report. Texts that come from
/// mods are shown as code, so that nothing in them counts as Markdown, a mention of a user or a link
/// to an issue.
/// </summary>
/// <param name="anonymize">Removes what is personal from a text that comes from a mod.</param>
internal sealed class HealthReport(Func<string, string> anonymize)
{
    private const string UnknownMod = "Unknown mod";

    private static readonly Regex BacktickPattern = new("`+", RegexOptions.Compiled);
    private static readonly Regex LineBreakPattern = new(@"\s*[\r\n]\s*", RegexOptions.Compiled);

    private readonly StringBuilder _report = new();

    /// <param name="gameVersion">The version and build of the game.</param>
    /// <param name="mods">The mods with their events. Those without events are left out.</param>
    /// <param name="describe">Says how to show a mod.</param>
    /// <param name="sections">What the subsystems add. Those without items are left out.</param>
    /// <param name="activeMods">All active mods, in load order.</param>
    /// <param name="anonymize"><inheritdoc cref="HealthReport" path="/param[@name='anonymize']"/></param>
    internal static string Format<TMod>(
        string gameVersion,
        IEnumerable<ModHealth<TMod>> mods,
        Func<TMod, ReportedMod> describe,
        IEnumerable<HealthReportSection> sections,
        IReadOnlyCollection<ReportedMod> activeMods,
        Func<string, string> anonymize
    )
        where TMod : class
    {
        var report = new HealthReport(anonymize);
        report.AppendBlock("## Mod health report");
        report.AppendBlock($"RimWorld {gameVersion}");
        report.AppendProblems(mods, describe);
        foreach (var section in sections.Where(section => section.Items.Count > 0))
        {
            report.AppendBlock($"### {section.Title}");
            report.AppendItems(section.Items);
        }
        report.AppendModList(activeMods);
        return report._report.ToString();
    }

    /// <summary>
    /// Whether <paramref name="report"/> lists all of <paramref name="problems"/> under their mods,
    /// besides anything else. The version that a mod had doesn't matter.
    /// </summary>
    /// <param name="report">A report made by <see cref="Format"/>.</param>
    /// <param name="problems">
    /// The texts, as they are before they are formatted, each with its mod, or
    /// <see langword="null"/> if that isn't known.
    /// </param>
    /// <param name="anonymize"><inheritdoc cref="HealthReport" path="/param[@name='anonymize']"/></param>
    internal static bool ListsAll(
        string report,
        IEnumerable<(ReportedMod? Mod, string Text)> problems,
        Func<string, string> anonymize
    )
    {
        var formatter = new HealthReport(anonymize);
        return problems
            .GroupBy(problem => problem.Mod?.PackageId, problem => problem.Text)
            .All(texts =>
            {
                var items = formatter.ItemsOf(report, texts.Key);
                return texts.All(text =>
#if v1_6_OR_GREATER
                    items.Contains($"\n{formatter.Item(text)}\n", StringComparison.Ordinal)
#else
                    items.IndexOf($"\n{formatter.Item(text)}\n", StringComparison.Ordinal) >= 0
#endif
                );
            });
    }

    /// <summary>
    /// The part of <paramref name="report"/> below the heading of the mod with
    /// <paramref name="packageId"/>, or of the unknown mod if that is <see langword="null"/>. Empty
    /// if the report has no such heading.
    /// </summary>
    private string ItemsOf(string report, string? packageId)
    {
        var mod =
            packageId == null
                ? UnknownMod
                : $@"`.*` \(`+ ?{Regex.Escape(SingleLine(packageId))} .*`\)";
        // No line of an item starts with #, since those after its first are indented.
        return Regex
            .Match(
                report,
                $@"^#### {mod}: .*(?<items>\n(?:(?!#).*\n)*)",
                RegexOptions.Multiline | RegexOptions.CultureInvariant
            )
            .Groups["items"]
            .Value;
    }

    private void AppendProblems<TMod>(
        IEnumerable<ModHealth<TMod>> mods,
        Func<TMod, ReportedMod> describe
    )
        where TMod : class
    {
        AppendBlock("### Problems");
        var found = false;
        foreach (var health in mods.Where(health => health.Events.Count > 0))
        {
            found = true;
            var name = health.Mod == null ? UnknownMod : Heading(describe(health.Mod));
            AppendBlock($"#### {name}: {NameOf(health.Status)}");
            AppendItems(health.Events.OrderByDescending(e => e.Status).Select(e => e.ReportText));
        }
        if (!found)
        {
            AppendBlock("No problems found.");
        }
    }

    private void AppendModList(IReadOnlyCollection<ReportedMod> activeMods)
    {
        AppendBlock("### Active mods");
        // GitHub only reads the contents as Markdown if there are empty lines around them.
        AppendBlock($"<details>\n<summary>{activeMods.Count} mods, in load order</summary>");
        AppendBlock(
            Fence(
                string.Join(
                    "\n",
                    activeMods.Select(mod =>
                        SingleLine($"{mod.Name} [{mod.PackageId}] {VersionOf(mod)}")
                    )
                )
            )
        );
        AppendBlock("</details>");
    }

    private string Heading(ReportedMod mod) =>
        $"{CodeSpan(SingleLine(mod.Name))} ({CodeSpan(SingleLine($"{mod.PackageId} {VersionOf(mod)}"))})";

    private static string VersionOf(ReportedMod mod) =>
        mod.Version is { } version && !string.IsNullOrWhiteSpace(version)
            ? version
            : "(unknown version)";

    private static string NameOf(HealthStatus status) =>
        status switch
        {
            HealthStatus.Healthy => "OK",
            HealthStatus.Degraded => "incomplete",
            HealthStatus.Broken => "broken",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

    /// <summary>Appends <paramref name="markdown"/>, with an empty line before it.</summary>
    private void AppendBlock(string markdown)
    {
        if (_report.Length > 0)
        {
            _ = _report.Append('\n');
        }
        _ = _report.Append(markdown).Append('\n');
    }

    private void AppendItems(IEnumerable<string> items) =>
        AppendBlock(string.Join("\n", items.Select(Item)));

    private string Item(string text)
    {
        var lines = anonymize(text).Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        return "- "
            + (
                lines.IndexOf('\n') < 0
                    ? CodeSpan(lines)
                    // Indented, to stay part of the list item.
                    : Fence(lines).Replace("\n", "\n  ")
            );
    }

    private string SingleLine(string text) => LineBreakPattern.Replace(anonymize(text), " ").Trim();

    // Code ends at a run of as many backticks as it starts with, so it needs more than the text has.
    private static string Backticks(string text, int minimum) =>
        new(
            '`',
            Math.Max(
                minimum,
                BacktickPattern
                    .Matches(text)
                    .Cast<Match>()
                    .Select(match => match.Length + 1)
                    .DefaultIfEmpty(0)
                    .Max()
            )
        );

    private static string CodeSpan(string text)
    {
        var backticks = Backticks(text, minimum: 1);
        // Markdown removes one space from each side, which keeps the backticks apart.
        var padding = backticks.Length > 1 ? " " : "";
        return backticks + padding + text + padding + backticks;
    }

    private static string Fence(string text)
    {
        var backticks = Backticks(text, minimum: 3);
        return $"{backticks}text\n{text}\n{backticks}";
    }
}
