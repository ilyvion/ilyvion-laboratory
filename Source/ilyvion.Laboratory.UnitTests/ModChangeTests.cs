// ModChangeTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class ModChangeTests
{
    private static ModSnapshot Mod(string id, string? version = null, long? writeTime = null) =>
        new($"Mod {id}", $"author.{id}", version, writeTime);

    private static string Find(ModSnapshot[] saved, ModSnapshot[] current) =>
        string.Join("\n", ModChange.Find(saved, current).Select(change => change.ReportText));

    [Fact]
    public void ChangesAreListedInLoadOrderWithRemovedModsLast() =>
        Assert.Equal(
            """
            Mod new [author.new]: added, 3.0
            Mod files [author.files]: files changed
            Mod updated [author.updated]: 1.0 -> 1.1-beta
            Mod gone [author.gone]: removed, unknown version
            """,
            Find(
                [Mod("gone"), Mod("same", "1.0", 1), Mod("updated", "1.0"), Mod("files", null, 1)],
                [
                    Mod("new", "3.0"),
                    Mod("files", null, 2),
                    Mod("same", "1.0", 1),
                    Mod("updated", "1.1-beta"),
                ]
            )
        );

    [Fact]
    public void AModWithTheSameVersionIsUnchangedEvenIfItsFilesWereWrittenAgain() =>
        Assert.Equal("", Find([Mod("a", "1.0", 1)], [Mod("a", "1.0", 2)]));

    // RimWorld 1.3 doesn't know the versions of mods, so a save from it has none. Later versions
    // give an empty one for a mod without a version.
    [Theory]
    [InlineData(null, "1.0")]
    [InlineData("1.0", null)]
    [InlineData("", "")]
    [InlineData(" ", "1.0")]
    [InlineData("1.0", "")]
    public void WithoutAVersionOnBothSidesTheFilesAreCompared(string? saved, string? current)
    {
        Assert.Equal("", Find([Mod("a", saved, 1)], [Mod("a", current, 1)]));
        Assert.Equal(
            "Mod a [author.a]: files changed",
            Find([Mod("a", saved, 1)], [Mod("a", current, 2)])
        );
    }

    [Fact]
    public void AnEmptyVersionIsReportedAsUnknown() =>
        Assert.Equal(
            """
            Mod new [author.new]: added, unknown version
            Mod gone [author.gone]: removed, unknown version
            """,
            Find([Mod("gone", "")], [Mod("new", "")])
        );

    [Theory]
    [InlineData(null, 1L)]
    [InlineData(1L, null)]
    [InlineData(null, null)]
    public void AModWithNothingToCompareIsUnknownAndNotChanged(long? saved, long? current) =>
        Assert.Equal(
            ModChangeKind.Unknown,
            Assert.Single(ModChange.Find([Mod("a", null, saved)], [Mod("a", null, current)])).Kind
        );

    [Fact]
    public void TheCaseOfAPackageIdDoesNotMatterAndADuplicateIsNoError() =>
        Assert.Equal("", Find([Mod("A", "1"), Mod("a", "1")], [Mod("a", "1")]));

    [Fact]
    public void AnExpansionOnlyCountsWhenItIsAddedOrRemoved()
    {
        var current = Mod("expansion", "1.7") with { IsOfficial = true };

        Assert.Equal("", Find([Mod("expansion", "1.6")], [current]));
        Assert.Equal("Mod expansion [author.expansion]: added, 1.7", Find([], [current]));
    }

    private static IReadOnlyList<string> Report(
        string? oldGameVersion,
        ModSnapshot[]? saved,
        params ModSnapshot[] current
    ) => ChangesSinceSave.Find(oldGameVersion, saved, "1.7", current).ReportSection.Items;

    [Fact]
    public void TheReportSaysWhenNothingChanged() =>
        Assert.Equal(["No changes found"], Report("1.7", [Mod("a", "1")], Mod("a", "1")));

    [Fact]
    public void ASaveWithoutVersionsIsReportedAsUnknown() =>
        Assert.Equal(
            ["Mods: unknown, the save doesn't have their versions"],
            Report(null, null, Mod("a", "1"))
        );

    [Fact]
    public void TheReportHasTheChangeOfTheGameFirst() =>
        Assert.Equal(
            ["RimWorld: 1.6 -> 1.7", "Mod a [author.a]: 1 -> 2"],
            Report("1.6", [Mod("a", "1")], Mod("a", "2"))
        );

    private static IReadOnlyList<string> Updates(
        string? oldGameVersion,
        ModSnapshot[]? saved,
        params ModSnapshot[] current
    ) => ChangesSinceSave.Find(oldGameVersion, saved, "1.7", current).Updates;

    [Fact]
    public void UpdatesLeaveOutModsWithNothingToCompare() =>
        Assert.Equal(
            [
                "RimWorld: 1.6 -> 1.7",
                "Mod a [author.a]: 1 -> 2",
                "Mod files [author.files]: files changed",
            ],
            Updates(
                "1.6",
                [Mod("a", "1"), Mod("b"), Mod("files", null, 1)],
                Mod("a", "2"),
                Mod("b"),
                Mod("files", null, 2)
            )
        );

    [Fact]
    public void AddedAndRemovedModsAreNoUpdates() =>
        Assert.Empty(
            Updates("1.7", [Mod("gone", "1"), Mod("same", "1")], Mod("new", "1"), Mod("same", "1"))
        );

    [Fact]
    public void ThereAreNoUpdatesWhenNothingChangedOrNothingWasSaved()
    {
        Assert.Empty(Updates("1.7", [Mod("a", "1")], Mod("a", "1")));
        Assert.Empty(Updates(null, null, Mod("a", "1")));
    }
}

public sealed class ModWriteTimeTests : IDisposable
{
    private static readonly DateTime _old = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _new = new(2021, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly string _mod = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    public ModWriteTimeTests()
    {
        foreach (var folder in new[] { "About", ".git", "1.7/Assemblies", "1.7/Defs/Things" })
        {
            _ = Directory.CreateDirectory(Path.Combine(_mod, folder));
        }
        foreach (var file in new[] { "LoadFolders.xml", "About/About.xml", ".gitignore" })
        {
            File.WriteAllText(Path.Combine(_mod, file), "");
            File.SetLastWriteTimeUtc(Path.Combine(_mod, file), _old);
        }
        foreach (var folder in Directory.GetDirectories(_mod, "*", SearchOption.AllDirectories))
        {
            Directory.SetLastWriteTimeUtc(folder, _old);
        }
        Directory.SetLastWriteTimeUtc(_mod, _old);
    }

    public void Dispose() => Directory.Delete(_mod, recursive: true);

    private static long Seconds(DateTime time) => new DateTimeOffset(time).ToUnixTimeSeconds();

    [Fact]
    public void AnUntouchedModHasTheTimeItWasWritten() =>
        Assert.Equal(Seconds(_old), ModWriteTime.Of(_mod));

    [Theory]
    [InlineData("")]
    [InlineData("1.7")]
    [InlineData("1.7/Assemblies")]
    public void AChangedFolderCounts(string folder)
    {
        Directory.SetLastWriteTimeUtc(Path.Combine(_mod, folder), _new);

        Assert.Equal(Seconds(_new), ModWriteTime.Of(_mod));
    }

    [Theory]
    [InlineData("LoadFolders.xml")]
    [InlineData("About/About.xml")]
    public void AChangedFileCounts(string file)
    {
        File.SetLastWriteTimeUtc(Path.Combine(_mod, file), _new);

        Assert.Equal(Seconds(_new), ModWriteTime.Of(_mod));
    }

    [Fact]
    public void HiddenFilesAndFoldersDoNotCount()
    {
        File.SetLastWriteTimeUtc(Path.Combine(_mod, ".gitignore"), _new);
        Directory.SetLastWriteTimeUtc(Path.Combine(_mod, ".git"), _new);

        Assert.Equal(Seconds(_old), ModWriteTime.Of(_mod));
    }

    [Fact]
    public void AMissingFolderHasNoTime() =>
        Assert.Null(ModWriteTime.Of(Path.Combine(_mod, "missing")));
}
