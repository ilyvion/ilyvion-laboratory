// HealthReportTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;

namespace ilyvion.Laboratory.UnitTests;

public sealed class HealthReportTests
{
    private static readonly ReportedMod _known = new("Known mod", "author.known", "1.2.0-beta");
    private static readonly ReportedMod _unversioned = new("Old mod", "author.old", null);

    private static ModHealth<ReportedMod> Health(
        ReportedMod? mod,
        params DiagnosticEvent[] events
    ) => new(mod, events);

    private static TranspilerFallbackEvent Fallback(string detail, string? feature = null) =>
        new("patch A", detail, feature, []);

    private static string Format(
        ModHealth<ReportedMod>[] mods,
        HealthReportSection[]? sections = null,
        ReportedMod[]? activeMods = null,
        Func<string, string>? anonymize = null
    ) =>
        HealthReport.Format(
            "1.7.1234 rev5",
            mods,
            mod => mod,
            sections ?? [],
            activeMods ?? [],
            anonymize ?? (text => text)
        );

    [Fact]
    public void ProblemsComeFirstAndTheModListLast() =>
        Assert.Equal(
            """
            ## Mod health report

            RimWorld 1.7.1234 rev5

            ### Problems

            #### `Known mod` (`author.known 1.2.0-beta`): broken

            - `Could not patch A, IL does not match expectations: second SomeFeature is unavailable.`
            - `Could not patch A, IL does not match expectations: first`

            #### Unknown mod: incomplete

            - `Could not patch A, IL does not match expectations: third`

            ### Caches

            - `Some cache: 90%`
            - `Other cache: 10%`

            ### Active mods

            <details>
            <summary>2 mods, in load order</summary>

            ```text
            Old mod [author.old] (unknown version)
            Known mod [author.known] 1.2.0-beta
            ```

            </details>

            """,
            Format(
                [
                    Health(_known, Fallback("first"), Fallback("second", "SomeFeature")),
                    Health(null, Fallback("third")),
                    Health(_unversioned),
                ],
                [
                    new HealthReportSection("Coroutines", []),
                    new HealthReportSection("Caches", ["Some cache: 90%", "Other cache: 10%"]),
                ],
                [_unversioned, _known]
            )
        );

    [Fact]
    public void AReportWithoutProblemsSaysSo() =>
        Assert.Contains(
            "### Problems\n\nNo problems found.\n\n### Active mods",
            Format([Health(_known)]),
            StringComparison.Ordinal
        );

    [Fact]
    public void AModWithProblemsCanHaveAnUnknownVersion() =>
        Assert.Contains(
            "#### `Old mod` (`author.old (unknown version)`): incomplete",
            Format([Health(_unversioned, Fallback("detail"))]),
            StringComparison.Ordinal
        );

    [Fact]
    public void ATextWithSeveralLinesIsABlockInsideItsListItem() =>
        Assert.Contains(
            "- ```text\n  Could not patch A, IL does not match expectations: one\n  two\n  ```\n",
            Format([Health(_known, Fallback("one\r\ntwo\r\n"))]),
            StringComparison.Ordinal
        );

    [Fact]
    public void BackticksInATextDoNotEndTheCode()
    {
        var report = Format(
            [Health(_known, Fallback("List`1"), Fallback("a\n```\nb"))],
            activeMods: [new ReportedMod("```", "author.ticks", "1")]
        );

        Assert.Contains("expectations: List`1 ``\n", report, StringComparison.Ordinal);
        Assert.Contains("- ````text\n", report, StringComparison.Ordinal);
        Assert.Contains("````text\n``` [author.ticks] 1\n````", report, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "first")]
    [InlineData(true, "List`1", "first")]
    [InlineData(true, "secret\r\nlines")]
    [InlineData(false, "first", "other")]
    // Only the start of a text, or only one of its lines.
    [InlineData(false, "fir")]
    [InlineData(false, "lines")]
    public void AReportListsTheTextsThatItWasMadeWith(bool expected, params string[] details)
    {
        static string anonymize(string text)
        {
            return Regex.Replace(text, "secret", "hidden");
        }
        var report = Format(
            [Health(_known, Fallback("first"), Fallback("List`1"), Fallback("secret\r\nlines"))],
            anonymize: anonymize
        );

        Assert.Equal(
            expected,
            HealthReport.ListsAll(
                report,
                details.Select(detail => Fallback(detail).ReportText),
                anonymize
            )
        );
    }

    [Fact]
    public void ALineBreakInAModsNameDoesNotStartANewLine()
    {
        var mod = new ReportedMod("Two\n lines", "author.lines", "1");

        var report = Format([Health(mod, Fallback("detail"))], activeMods: [mod]);

        Assert.Contains("#### `Two lines` (", report, StringComparison.Ordinal);
        Assert.Contains("\nTwo lines [author.lines] 1\n", report, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryTextFromAModIsAnonymized()
    {
        var mod = new ReportedMod("secret name", "secret.id", "secret version");

        var report = Format(
            [Health(mod, Fallback("secret detail"), Fallback("secret\nlines"))],
            [new HealthReportSection("Section", ["secret item"])],
            [mod],
            text => Regex.Replace(text, "secret", "hidden")
        );

        Assert.DoesNotContain("secret", report, StringComparison.Ordinal);
        Assert.Contains("hidden item", report, StringComparison.Ordinal);
    }
}
