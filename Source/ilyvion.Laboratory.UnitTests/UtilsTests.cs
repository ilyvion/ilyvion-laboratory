// UtilsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class UtilsTests
{
    // The default unit prefixes are translated, which needs the game.
    private static readonly string[] _unitSuffixes = ["", "k", "M", "G"];

    // Regression guard for commit 6964fbc: FormatCount() looped while
    // i < unitSuffixes.Length, which let i reach unitSuffixes.Length and crash with an
    // IndexOutOfRangeException once a value was large enough to run past the largest suffix (G).
    [Fact]
    public static void FormatCountDoesNotCrashPastLargestSuffix()
    {
        var result = Utils.FormatCount(1_000_000_000_000f, "s", unitSuffixes: _unitSuffixes);

        Assert.Equal("1000 Gs", result);
    }

    [Fact]
    public static void FormatCountUsesLargestSuffixForValueBelowThreshold()
    {
        var result = Utils.FormatCount(500f, "s", unitSuffixes: _unitSuffixes);

        Assert.Equal("500 s", result);
    }

    [Fact]
    public static void FormatCountConvertsToNextSuffixAboveThreshold()
    {
        var result = Utils.FormatCount(1500f, "s", unitSuffixes: _unitSuffixes);

        Assert.Equal("1.5 ks", result);
    }

    // Only positive values were compared to the threshold, so negative ones were never shortened.
    [Theory]
    [InlineData(-1500f, "-1.5 ks")]
    [InlineData(-2_000_000f, "-2 Ms")]
    [InlineData(-500f, "-500 s")]
    public static void FormatCountShortensNegativeValues(float value, string expected) =>
        Assert.Equal(expected, Utils.FormatCount(value, "s", unitSuffixes: _unitSuffixes));

    // These all mean something in a numeric format string; '%' multiplies the value by 100.
    [Theory]
    [InlineData("%", "50 %")]
    [InlineData("‰", "50 ‰")]
    [InlineData("m0#", "50 m0#")]
    [InlineData("a.b,c;d", "50 a.b,c;d")]
    [InlineData("'x' \"y\" \\z", "50 'x' \"y\" \\z")]
    [InlineData("", "50 ")]
    public static void FormatCountShowsSuffixAsWritten(string suffix, string expected) =>
        Assert.Equal(expected, Utils.FormatCount(50f, suffix));

    [Fact]
    public static void FormatCountShowsUnitSuffixAsWritten()
    {
        var result = Utils.FormatCount(1500f, "s", unitSuffixes: ["", "%0"]);

        Assert.Equal("1.5 %0s", result);
    }

    [Theory]
    [InlineData(999f, "999 s")]
    [InlineData(1000f, "1 ks")]
    [InlineData(-1000f, "-1 ks")]
    [InlineData(1_000_000f, "1 Ms")]
    public static void FormatCountShortensValuesFromTheThreshold(float value, string expected) =>
        Assert.Equal(expected, Utils.FormatCount(value, "s", unitSuffixes: _unitSuffixes));

    // The unit prefix was chosen before rounding, so these were shown as '1000 s' and '1000 ks'.
    [Theory]
    [InlineData(999.96f, "1 ks")]
    [InlineData(-999.96f, "-1 ks")]
    [InlineData(999_999f, "1 Ms")]
    [InlineData(-999_999f, "-1 Ms")]
    [InlineData(999.94f, "999.9 s")]
    [InlineData(999_940f, "999.9 ks")]
    public static void FormatCountShortensValuesThatRoundToTheThreshold(
        float value,
        string expected
    ) => Assert.Equal(expected, Utils.FormatCount(value, "s", unitSuffixes: _unitSuffixes));

    [Theory]
    [InlineData(999.6f, 0, "1 ks")]
    [InlineData(999.4f, 0, "999 s")]
    [InlineData(999.96f, 2, "999.96 s")]
    [InlineData(999.996f, 2, "1 ks")]
    [InlineData(999_960f, 2, "1 Ms")]
    [InlineData(0.00012f, 10, "0.00012 s")]
    public static void FormatCountRoundsToTheShownDecimalsBeforeShortening(
        float value,
        int decimals,
        string expected
    ) =>
        Assert.Equal(
            expected,
            Utils.FormatCount(value, "s", decimals, threshold: 1000, _unitSuffixes)
        );

    // Rounding before dividing as well would turn 1.94996 into 1.95, and then into 2.
    [Fact]
    public static void FormatCountRoundsOnlyOnce()
    {
        var result = Utils.FormatCount(1949.96f, "s", unitSuffixes: _unitSuffixes);

        Assert.Equal("1.9 ks", result);
    }

#if v1_7_OR_GREATER
    // Graphs format every axis label for every GUI event.
    [Fact]
    public static void FormatCountDoesNotAllocateItsDefaultUnitSuffixes()
    {
        var withDefault = AllocatedBytes(null);
        var withGiven = AllocatedBytes(_unitSuffixes);

        Assert.Equal(withGiven, withDefault);
    }

    private static long AllocatedBytes(string[]? unitSuffixes)
    {
        // The first call may allocate for one-time initialization.
        _ = Utils.FormatCount(5f, "s", unitSuffixes: unitSuffixes);

        var before = GC.GetAllocatedBytesForCurrentThread();
        _ = Utils.FormatCount(5f, "s", unitSuffixes: unitSuffixes);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
#endif
}
