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
