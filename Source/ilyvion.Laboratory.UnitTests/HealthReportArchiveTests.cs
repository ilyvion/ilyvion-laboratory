// HealthReportArchiveTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class HealthReportArchiveTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(),
        Path.GetRandomFileName(),
        "Reports"
    );

    public void Dispose()
    {
        var parent = Path.GetDirectoryName(_folder)!;
        if (Directory.Exists(parent))
        {
            Directory.Delete(parent, recursive: true);
        }
    }

    private static DateTime Day(int day) => new(2026, 1, day, 13, 14, 15, DateTimeKind.Utc);

    private HealthReportArchive Session(int day) => new(_folder, Day(day));

    private string EarlierThan(int day) =>
        string.Join(",", Session(day).ReadEarlier().Select(report => report.Text));

    [Fact]
    public void ThereAreNoReportsBeforeTheFirstOneIsWritten() =>
        Assert.Empty(Session(1).ReadEarlier());

    [Fact]
    public void AReportCanBeReadInTheNextSession()
    {
        Session(1).Write("Krivács\nsecond line");

        var report = Assert.Single(Session(2).ReadEarlier());

        Assert.Equal("Krivács\nsecond line", report.Text);
        Assert.Equal(Day(1), report.SessionStart);
        Assert.Equal(DateTimeKind.Utc, report.SessionStart.Kind);
    }

    [Fact]
    public void ASessionOnlyKeepsItsLatestReport()
    {
        var session = Session(1);
        session.Write("first");
        session.Write("second");

        Assert.Equal("second", EarlierThan(2));
        _ = Assert.Single(Directory.GetFiles(_folder));
    }

    [Fact]
    public void TheReportOfTheCurrentSessionIsNotAnEarlierOne()
    {
        Session(1).Write("earlier");
        Session(2).Write("current");

        Assert.Equal("earlier", EarlierThan(2));
    }

    [Fact]
    public void OnlyTheLatestSessionsAreKept()
    {
        for (var day = 1; day <= HealthReportArchive.MaxReports + 2; day++)
        {
            Session(day).Write($"{day}");
        }

        Assert.Equal("7,6,5,4,3", EarlierThan(20));
    }

    // The player's clock can have been set back since the earlier sessions.
    [Fact]
    public void TheCurrentReportIsKeptEvenIfItSeemsToBeTheOldest()
    {
        for (var day = 11; day < 11 + HealthReportArchive.MaxReports; day++)
        {
            Session(day).Write($"{day}");
        }

        Session(1).Write("1");

        Assert.Equal("15,14,13,12,1", EarlierThan(20));
    }

    [Fact]
    public void OtherFilesAreNeitherReadNorDeleted()
    {
        _ = Directory.CreateDirectory(_folder);
        var other = Path.Combine(_folder, "2020-01-01 my notes.md");
        File.WriteAllText(other, "notes");

        for (var day = 1; day <= HealthReportArchive.MaxReports + 1; day++)
        {
            Session(day).Write($"{day}");
        }

        Assert.True(File.Exists(other));
        Assert.DoesNotContain("notes", EarlierThan(20), StringComparison.Ordinal);
    }

    // What a crash in the middle of writing leaves behind.
    [Fact]
    public void AnUnfinishedFileIsNotAReport()
    {
        Session(1).Write("whole");
        File.WriteAllText(Path.Combine(_folder, "unfinished.tmp"), "ha");

        Assert.Equal("whole", EarlierThan(3));

        Session(2).Write("next");

        Assert.Equal("next,whole", EarlierThan(3));
        Assert.Equal(2, Directory.GetFiles(_folder).Length);
    }
}
