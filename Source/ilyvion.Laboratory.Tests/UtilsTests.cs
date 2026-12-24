// UtilsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class UtilsTests
{
    // Regression guard for commit 6964fbc: CeilToPrecision() clamped the exponent to a minimum
    // of 1, so any precision request finer than "round to the nearest 10" was ignored and small
    // values always rounded to the nearest 10 instead of the requested precision.
    [Test]
    public static void CeilToPrecisionHonorsPrecisionForSmallValues()
    {
        var result = Utils.CeilToPrecision(4, precision: 0);

        Expect.AreEqual(5, result);
    }

    [Test]
    public static void CeilToPrecisionRoundsToNearestUnitByDefault()
    {
        var result = Utils.CeilToPrecision(25);

        Expect.AreEqual(26, result);
    }

    [Test]
    public static void CeilToPrecisionRoundsUpToUnitForLargeValue()
    {
        var result = Utils.CeilToPrecision(1234, precision: 2);

        Expect.AreEqual(1240, result);
    }

    // Rounding up past int.MaxValue overflows to a negative number.
    [TestCase(int.MaxValue, ExpectedResult = int.MaxValue)]
    [TestCase(2_140_000_000f, ExpectedResult = int.MaxValue)]
    [TestCase(float.PositiveInfinity, ExpectedResult = int.MaxValue)]
    [TestCase(2_000_000_000f, ExpectedResult = 2_000_000_000)]
    public static int CeilToPrecisionSaturatesAtTheLargestInt(float value) =>
        Utils.CeilToPrecision(value);

    // Regression guard for commit 6964fbc: FormatCount() looped while
    // i < unitSuffixes.Length, which let i reach unitSuffixes.Length and crash with an
    // IndexOutOfRangeException once a value was large enough to run past the largest suffix (G).
    [Test]
    public static void FormatCountDoesNotCrashPastLargestSuffix()
    {
        var result = Utils.FormatCount(1_000_000_000_000f, "s");

        Expect.AreEqual("1000 Gs", result);
    }

    [Test]
    public static void FormatCountUsesLargestSuffixForValueBelowThreshold()
    {
        var result = Utils.FormatCount(500f, "s");

        Expect.AreEqual("500 s", result);
    }

    [Test]
    public static void FormatCountConvertsToNextSuffixAboveThreshold()
    {
        var result = Utils.FormatCount(1500f, "s");

        Expect.AreEqual("1.5 ks", result);
    }

    // Only positive values were compared to the threshold, so negative ones were never shortened.
    [TestCase(-1500f, ExpectedResult = "-1.5 ks")]
    [TestCase(-2_000_000f, ExpectedResult = "-2 Ms")]
    [TestCase(-500f, ExpectedResult = "-500 s")]
    public static string FormatCountShortensNegativeValues(float value) =>
        Utils.FormatCount(value, "s");

    // These all mean something in a numeric format string; '%' multiplies the value by 100.
    [TestCase("%", ExpectedResult = "50 %")]
    [TestCase("‰", ExpectedResult = "50 ‰")]
    [TestCase("m0#", ExpectedResult = "50 m0#")]
    [TestCase("a.b,c;d", ExpectedResult = "50 a.b,c;d")]
    [TestCase("'x' \"y\" \\z", ExpectedResult = "50 'x' \"y\" \\z")]
    [TestCase("", ExpectedResult = "50 ")]
    public static string FormatCountShowsSuffixAsWritten(string suffix) =>
        Utils.FormatCount(50f, suffix);

    [Test]
    public static void FormatCountShowsUnitSuffixAsWritten()
    {
        var result = Utils.FormatCount(1500f, "s", unitSuffixes: ["", "%0"]);

        Expect.AreEqual("1.5 %0s", result);
    }

    [TestCase(999f, ExpectedResult = "999 s")]
    [TestCase(1000f, ExpectedResult = "1 ks")]
    [TestCase(-1000f, ExpectedResult = "-1 ks")]
    [TestCase(1_000_000f, ExpectedResult = "1 Ms")]
    public static string FormatCountShortensValuesFromTheThreshold(float value) =>
        Utils.FormatCount(value, "s");

    // The unit prefix was chosen before rounding, so these were shown as '1000 s' and '1000 ks'.
    [TestCase(999.96f, ExpectedResult = "1 ks")]
    [TestCase(-999.96f, ExpectedResult = "-1 ks")]
    [TestCase(999_999f, ExpectedResult = "1 Ms")]
    [TestCase(-999_999f, ExpectedResult = "-1 Ms")]
    [TestCase(999.94f, ExpectedResult = "999.9 s")]
    [TestCase(999_940f, ExpectedResult = "999.9 ks")]
    public static string FormatCountShortensValuesThatRoundToTheThreshold(float value) =>
        Utils.FormatCount(value, "s");

    [TestCase(999.6f, 0, ExpectedResult = "1 ks")]
    [TestCase(999.4f, 0, ExpectedResult = "999 s")]
    [TestCase(999.96f, 2, ExpectedResult = "999.96 s")]
    [TestCase(999.996f, 2, ExpectedResult = "1 ks")]
    [TestCase(999_960f, 2, ExpectedResult = "1 Ms")]
    [TestCase(0.00012f, 10, ExpectedResult = "0.00012 s")]
    public static string FormatCountRoundsToTheShownDecimalsBeforeShortening(
        float value,
        int decimals
    ) => Utils.FormatCount(value, "s", decimals, threshold: 1000, unitSuffixes: null);

    // Rounding before dividing as well would turn 1.94996 into 1.95, and then into 2.
    [Test]
    public static void FormatCountRoundsOnlyOnce()
    {
        var result = Utils.FormatCount(1949.96f, "s");

        Expect.AreEqual("1.9 ks", result);
    }
}
