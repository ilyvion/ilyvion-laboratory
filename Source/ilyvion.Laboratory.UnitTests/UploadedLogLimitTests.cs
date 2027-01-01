// UploadedLogLimitTests.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public class UploadedLogLimitTests
{
    private static StringReader Log(int lines) =>
        new(string.Concat(Enumerable.Repeat("a line\n", lines)));

    // The other mods' own line before the log is one of the 10,000.
    [Theory]
    [InlineData(0, false)]
    [InlineData(9_996, false)]
    [InlineData(9_997, true)]
    [InlineData(50_000, true)]
    public void AMessageOfThreeLinesIsCutOffIfItEndsAfterTheLimit(int logLines, bool expected)
    {
        using var log = Log(logLines);

        Assert.Equal(expected, UploadedLogLimit.CutsOff("one\ntwo\nthree", log));
    }

    [Fact]
    public void WindowsLineBreaksCountOnce()
    {
        using var log = new StringReader(string.Concat(Enumerable.Repeat("a line\r\n", 9_996)));

        Assert.False(UploadedLogLimit.CutsOff("one\r\ntwo\r\nthree", log));
    }

    [Fact]
    public void AMessageLongerThanTheLimitIsCutOffInAnEmptyLog()
    {
        using var log = Log(0);

        Assert.True(UploadedLogLimit.CutsOff(new string('\n', UploadedLogLimit.MaxLines), log));
    }

    [Fact]
    public void TheRestOfAHugeLogIsNotRead()
    {
        using var log = Log(200_000);

        Assert.True(UploadedLogLimit.CutsOff("one", log));

        Assert.NotEqual(-1, log.Peek());
    }
}
