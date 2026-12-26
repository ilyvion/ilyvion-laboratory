// ReportAnonymizerTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class ReportAnonymizerTests
{
    private static string Anonymize(
        string text,
        string? userName = null,
        params (string?, string)[] folders
    ) => new ReportAnonymizer(userName, folders).Anonymize(text);

    [Theory]
    [InlineData("in /home/jane/mods/A.dll:0", "in /home/USER/mods/A.dll:0")]
    [InlineData("/var/home/jane/a", "/var/home/USER/a")]
    [InlineData("/run/media/jane/disk/a", "/run/media/USER/disk/a")]
    [InlineData("/Users/jane/Library", "/Users/USER/Library")]
    [InlineData(@"C:\Users\Jane Doe\AppData\a.xml", @"C:\Users\USER\AppData\a.xml")]
    [InlineData(@"C:\\Users\\Jane\\a", @"C:\\Users\\USER\\a")]
    [InlineData(@"z:\home\jane\a", @"z:\home\USER\a")]
    [InlineData("file:///C:/users/jane/a", "file:///C:/users/USER/a")]
    [InlineData("'/home/jane' is missing", "'/home/USER' is missing")]
    [InlineData("/home/jane/a\n/home/john/b", "/home/USER/a\n/home/USER/b")]
    [InlineData(@"C:\Users\O'Neil\a", @"C:\Users\USER\a")]
    public void UserFoldersOfEverySystemLoseTheirName(string text, string expected) =>
        Assert.Equal(expected, Anonymize(text));

    [Theory]
    [InlineData("patch Users.Home, IL does not match")]
    [InlineData("found 2: Verse.Widgets.Label, Verse.Widgets.Label")]
    [InlineData("/opt/games/RimWorld/Mods")]
    public void OtherTextIsKept(string text) => Assert.Equal(text, Anonymize(text, "jane"));

    [Theory]
    [InlineData("/userdata/76561190000000001/a", "/userdata/[Steam Id redacted]/a")]
    [InlineData("Steam_76561190000000001 left", "Steam_[Steam Id redacted] left")]
    [InlineData("176561190000000001", "176561190000000001")]
    [InlineData("765611900000000012", "765611900000000012")]
    [InlineData("12345678901234567", "12345678901234567")]
    public void OnlySteamIdsAreRemovedFromNumbers(string text, string expected) =>
        Assert.Equal(expected, Anonymize(text));

    [Fact]
    public void TheUserNameIsRemovedFromPathsOutsideTheHomeFolder()
    {
        Assert.Equal(@"D:\USER\Games", Anonymize(@"D:\Jane\Games", "jane"));
        // It can be an ordinary word too.
        Assert.Equal("D:/planets jane", Anonymize("D:/planets jane", "plane"));
    }

    [Fact]
    public void TheInnermostKnownFolderIsReplaced() =>
        Assert.Equal(
            "~/a [data]/b ~",
            Anonymize(
                "/srv/jd/a /srv/jd/data/b /srv/jd",
                null,
                ("/srv/jd/", "~"),
                ("/srv/jd/data", "[data]")
            )
        );

    [Fact]
    public void AKnownFolderIsFoundWithOtherSlashesAndCapitals() =>
        Assert.Equal(
            @"~/a ~\\b",
            Anonymize(@"d:/jane doe/a D:\\Jane Doe\\b", null, (@"D:\Jane Doe", "~"))
        );

    [Fact]
    public void AFolderWhoseNameOnlyStartsLikeAKnownOneIsKept() =>
        Assert.Equal("/srv/jdoe/a", Anonymize("/srv/jdoe/a", null, ("/srv/jd", "~")));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/")]
    [InlineData(@"C:\")]
    public void AMissingFolderOrTheRootOfADriveIsNotReplaced(string? folder) =>
        Assert.Equal(@"/srv/a C:\b", Anonymize(@"/srv/a C:\b", "", (folder, "~")));
}
