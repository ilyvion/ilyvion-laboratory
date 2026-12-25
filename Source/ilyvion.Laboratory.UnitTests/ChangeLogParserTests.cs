// ChangeLogParserTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class ChangeLogParserTests
{
    private const string SampleChangeLog = """
        # Changelog

        All notable changes to this project will be documented in this file.

        ## [Unreleased]

        ### Added

        - Something not yet released.

        ## [1.1.0] - 2024-03-14

        ### Added

        - First added thing.
        - Second added thing.

        ### Fixed

        - A bug.

        ## [1.0.0] 2023-01-01

        - Initial release, no subsections.

        ## [0.5.0] - 2024-09-15

        ### Dependencies

        - ilyvion's Laboratory: v0.13
            > [!IMPORTANT]
            > This release requires an update to ilyvion's Laboratory!
        """;

    [Fact]
    public static void ParseSkipsSectionsWithoutADate()
    {
        var entries = ChangeLogParser.Parse(
            SampleChangeLog,
            "Test:",
            "Test mod",
            null,
            null,
            null,
            false
        );

        Assert.DoesNotContain("Test:Unreleased", entries.Select(entry => entry.Key));
    }

    [Fact]
    public static void ParseSkipsOnlyTheSectionsWithADateThatDoesNotExist()
    {
        List<UpdateEntry>? entries = null;
        try
        {
            entries = ChangeLogParser.Parse(
                """
                ## [1.2.0] - 2025-13-01

                - No such month.

                ## [1.1.0] - 2025-02-30

                - No such day.

                ## [1.0.0] - 2025-01-01

                - Valid.
                """,
                "Test:",
                "Test mod",
                null,
                null,
                null,
                false
            );
        }
        catch (FormatException) { }

        Assert.NotNull(entries);
        _ = Assert.Single(entries!);
        Assert.Equal("Test:1.0.0", entries[0].Key);
        Assert.Equal("- Valid.", entries[0].ContentList[0].text);
    }

    [Fact]
    public static void ParseGroupsBulletsUnderTheirSubsectionHeader()
    {
        var entries = ChangeLogParser.Parse(
            SampleChangeLog,
            "Test:",
            "Test mod",
            null,
            null,
            null,
            false
        );

        var entry = entries.Single(entry => entry.Key == "Test:1.1.0");

        Assert.Equal(new DateTime(2024, 3, 14), entry.Date);
        Assert.Equal(2, entry.ContentList.Count);
        Assert.Equal("Added", entry.ContentList[0].header);
        Assert.Equal("- First added thing.\n- Second added thing.", entry.ContentList[0].text);
        Assert.Equal("Fixed", entry.ContentList[1].header);
        Assert.Equal("- A bug.", entry.ContentList[1].text);
    }

    [Fact]
    public static void ParseAcceptsAVersionHeaderWithNoDashBeforeTheDate()
    {
        var entries = ChangeLogParser.Parse(
            SampleChangeLog,
            "Test:",
            "Test mod",
            null,
            null,
            null,
            false
        );

        var entry = entries.Single(entry => entry.Key == "Test:1.0.0");

        Assert.Equal(new DateTime(2023, 1, 1), entry.Date);
        _ = Assert.Single(entry.ContentList);
        Assert.Null(entry.ContentList[0].header);
        Assert.Equal("- Initial release, no subsections.", entry.ContentList[0].text);
    }

    [Fact]
    public static void ParseFoldsIndentedLinesFollowingABulletIntoThatBulletsText()
    {
        var entries = ChangeLogParser.Parse(
            SampleChangeLog,
            "Test:",
            "Test mod",
            null,
            null,
            null,
            false
        );

        var entry = entries.Single(entry => entry.Key == "Test:0.5.0");

        _ = Assert.Single(entry.ContentList);
        Assert.Equal(
            "- ilyvion's Laboratory: v0.13\n> [!IMPORTANT]\n> This release requires an update to ilyvion's Laboratory!",
            entry.ContentList[0].text
        );
    }

    private static List<UpdateEntry> ParseText(string changeLogText) =>
        ChangeLogParser.Parse(changeLogText, "Test:", "Test mod", null, null, null, false);

    // Regression guard: only bullets written with '-' used to be read.
    [Theory]
    [InlineData("-")]
    [InlineData("*")]
    [InlineData("+")]
    public static void ParseAcceptsEveryBulletCharacter(string bullet)
    {
        var entries = ParseText(
            $"## [1.0.0] - 2025-01-01\n\n### Added\n\n{bullet} First.\n  More.\n{bullet} **Second**."
        );

        var content = Assert.Single(Assert.Single(entries).ContentList);
        Assert.Equal("Added", content.header);
        Assert.Equal("- First.\nMore.\n- **Second**.", content.text);
    }

    // Regression guard: the bullets below these headers used to be added to the version above.
    [Theory]
    [InlineData("## 1.1.0 - 2025-01-01", "1.1.0")]
    [InlineData("## 1.1.0 2025-01-01", "1.1.0")]
    [InlineData("## v1.1.0-beta.1 - 2025-01-01", "v1.1.0-beta.1")]
    [InlineData("## [1.1.0] - 2025-01-01 [YANKED]", "1.1.0")]
    [InlineData("## 1.1.0 - 2025-01-01 [yanked]", "1.1.0")]
    public static void ParseAcceptsOtherVersionHeaders(string header, string version)
    {
        var entries = ParseText($"## [1.2.0] - 2025-02-01\n\n- Newer.\n\n{header}\n\n- Older.\n");

        Assert.Equal(["Test:1.2.0", $"Test:{version}"], entries.Select(entry => entry.Key));
        Assert.Equal("- Newer.", Assert.Single(entries[0].ContentList).text);
        Assert.Equal("- Older.", Assert.Single(entries[1].ContentList).text);
        Assert.Equal(version, entries[1].Version);
        Assert.Equal(new DateTime(2025, 1, 1), entries[1].Date);
    }

    // Regression guard: the bullets below these headers used to be added to the version above.
    [Theory]
    [InlineData("## Unreleased")]
    [InlineData("## 1.1.0")]
    [InlineData("## Older versions")]
    [InlineData("## [1.1.0] - January 2025")]
    public static void ParseEndsAVersionAtAnyOtherHeaderOfTheSameLevel(string header)
    {
        var entries = ParseText(
            $"## [1.2.0] - 2025-02-01\n\n- Newer.\n\n{header}\n\n- Other.\n\n## [1.0.0] - 2025-01-01\n\n- Older.\n"
        );

        Assert.Equal(["Test:1.2.0", "Test:1.0.0"], entries.Select(entry => entry.Key));
        Assert.Equal("- Newer.", Assert.Single(entries[0].ContentList).text);
        Assert.Equal("- Older.", Assert.Single(entries[1].ContentList).text);
    }

    [Fact]
    public static void ParseCarriesTheSameSourceFieldsOntoEveryEntry()
    {
        var entries = ChangeLogParser.Parse(
            SampleChangeLog,
            "Test:",
            "Test mod",
            "Banner.png",
            "https://example.com",
            null,
            true
        );

        Assert.NotEmpty(entries);
        foreach (var entry in entries)
        {
            Assert.Equal("Test mod", entry.SourceModName);
            Assert.Equal("Banner.png", entry.Banner);
            Assert.Equal("https://example.com", entry.LinkUrl);
            Assert.True(entry.Important);
        }
    }
}
