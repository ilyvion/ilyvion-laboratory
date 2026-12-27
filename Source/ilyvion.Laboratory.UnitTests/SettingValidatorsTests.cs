// SettingValidatorsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public class SettingValidatorsTests
{
    private enum Mode
    {
        Slow = 1,
        Fast = 2,
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(7, true)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void ARangeIncludesBothOfItsEnds(int value, bool expected) =>
        Assert.Equal(expected, SettingValidators.InRange(5, 10)(value));

    [Theory]
    [InlineData(0.5f, true)]
    [InlineData(1.01f, false)]
    [InlineData(float.NaN, false)]
    [InlineData(float.PositiveInfinity, false)]
    public void ARangeOfDecimalsRefusesWhatIsNotANumberInIt(float value, bool expected) =>
        Assert.Equal(expected, SettingValidators.InRange(0f, 1f)(value));

    [Fact]
    public void ARangeWithItsEndsSwappedIsRejected() =>
        Assert.Throws<ArgumentException>(() => SettingValidators.InRange(10, 5));

    [Fact]
    public void OnlyNamedEnumValuesAreDefined()
    {
        var validator = SettingValidators.IsDefined<Mode>();

        Assert.True(validator(Mode.Fast));
        Assert.False(validator((Mode)3));
    }
}
