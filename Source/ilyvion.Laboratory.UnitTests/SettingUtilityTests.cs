// SettingUtilityTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public class SettingUtilityTests
{
    [Theory]
    [InlineData(3.4, 0, 10, 1.0, 3)]
    [InlineData(3.5, 0, 10, 1.0, 4)]
    [InlineData(-3.5, -10, 10, 1.0, -3)]
    [InlineData(6, 5, 50, 5.0, 5)]
    [InlineData(8, 5, 50, 5.0, 10)]
    public void SnapsToTheNearestStep(
        double value,
        double min,
        double max,
        double step,
        double expected
    ) => Assert.Equal(expected, SettingUtility.Snap(value, min, max, step), 9);

    [Fact]
    public void StepsAreCountedFromTheLowestValue() =>
        Assert.Equal(7, SettingUtility.Snap(6.5, 1, 20, 3), 9);

    [Theory]
    [InlineData(10)]
    [InlineData(12)]
    public void TheHighestValueCanBeReachedWhenTheStepsMissIt(double value) =>
        Assert.Equal(10, SettingUtility.Snap(value, 0, 10, 3), 9);

    [Fact]
    public void AStepNeverGoesAboveTheHighestValue() =>
        Assert.Equal(10, SettingUtility.Snap(9.5, 0, 10, 6), 9);

    [Fact]
    public void ValuesBelowTheLowestBecomeTheLowest() =>
        Assert.Equal(1, SettingUtility.Snap(-5, 1, 10, 1), 9);

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    public void AnyValueIsAllowedWithoutAStep(double? step) =>
        Assert.Equal(1.2345, SettingUtility.Snap(1.2345, 0, 10, step), 9);

    [Fact]
    public void DecimalStepsGiveTheSameFloatAsTheNumberWrittenOut() =>
        Assert.Equal(1.15f, (float)SettingUtility.Snap(1.16, 1, 3, 0.05));

    [Fact]
    public void TheTranslationKeyIsTheNameWithAnUpperCaseFirstLetter() =>
        Assert.Equal(
            "MyMod.Settings.MaxDistance",
            SettingUtility.TranslationKey("MyMod.Settings.", "maxDistance")
        );

    [Theory]
    [InlineData(255, 128, 0, 255, "FF8000")]
    [InlineData(1, 2, 3, 0, "01020300")]
    public void AHexCodeOnlyHasTheOpacityOfAColorThatIsNotOpaque(
        byte r,
        byte g,
        byte b,
        byte a,
        string expected
    )
    {
        var text = SettingUtility.ToHexColor(r, g, b, a);

        Assert.Equal(expected, text);
        Assert.True(SettingUtility.TryParseHexColor(text, out var components));
        Assert.Equal((r, g, b, a), components);
    }

    [Theory]
    [InlineData("#ff8000")]
    [InlineData(" FF8000FF ")]
    public void AHexCodeCanBeWrittenInSeveralWays(string text)
    {
        Assert.True(SettingUtility.TryParseHexColor(text, out var components));
        Assert.Equal(((byte)255, (byte)128, (byte)0, (byte)255), components);
    }

    [Theory]
    [InlineData("")]
    [InlineData("#")]
    [InlineData("FF800")]
    [InlineData("FF80000")]
    [InlineData("GG8000")]
    [InlineData("-F8000")]
    public void OtherTextsAreNotHexCodes(string text) =>
        Assert.False(SettingUtility.TryParseHexColor(text, out _));
}
