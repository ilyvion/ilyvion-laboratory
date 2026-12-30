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

    [TestCase(500f, ExpectedResult = "500 W")]
    [TestCase(1000f, ExpectedResult = "1 kiloW")]
    [TestCase(-2_000_000f, ExpectedResult = "-2 megaW")]
    [TestCase(3_000_000_000f, ExpectedResult = "3 gigaW")]
    [TestCase(5_000_000_000_000f, ExpectedResult = "5000 gigaW")]
    public static string FormatCountTranslatesItsDefaultUnitPrefixes(float value)
    {
        using StateRestorer restorer = new();
        restorer.SetTranslation("ilyvion.Laboratory.UnitPrefix.Kilo", "kilo");
        restorer.SetTranslation("ilyvion.Laboratory.UnitPrefix.Mega", "mega");
        restorer.SetTranslation("ilyvion.Laboratory.UnitPrefix.Giga", "giga");

        return Utils.FormatCount(value, "W");
    }

    [Test]
    public static void FormatCountShowsGivenUnitPrefixesUntranslated()
    {
        using StateRestorer restorer = new();
        restorer.SetTranslation("ilyvion.Laboratory.UnitPrefix.Kilo", "kilo");

        Expect.AreEqual("1 kW", Utils.FormatCount(1000f, "W", unitSuffixes: ["", "k"]));
    }

    // Translating without a language logs an error and gives the key.
    [TestCase(1000f, ExpectedResult = "1 kW")]
    [TestCase(1_000_000f, ExpectedResult = "1 MW")]
    [TestCase(1_000_000_000f, ExpectedResult = "1 GW")]
    public static string FormatCountWorksBeforeALanguageIsLoaded(float value)
    {
        using StateRestorer restorer = new();
        restorer.Set<LoadedLanguage?>(
            () => LanguageDatabase.activeLanguage,
            v => LanguageDatabase.activeLanguage = v,
            null
        );

        return Utils.FormatCount(value, "W");
    }
}
