// EnumExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class EnumExtensionsTests
{
    private enum Sample
    {
        First = 1,
        Second = 2,
        Fourth = 4,
    }

    [Fact]
    public static void GetValuesReturnsEveryConstantInValueOrder()
    {
        var values = Enum.GetValues<Sample>();

        Assert.Equal(3, values.Length);
        Assert.Equal(Sample.First, values[0]);
        Assert.Equal(Sample.Second, values[1]);
        Assert.Equal(Sample.Fourth, values[2]);
    }

    [Fact]
    public static void GetNamesReturnsEveryConstantNameInValueOrder()
    {
        var names = Enum.GetNames<Sample>();

        Assert.Equal(3, names.Length);
        Assert.Equal("First", names[0]);
        Assert.Equal("Second", names[1]);
        Assert.Equal("Fourth", names[2]);
    }

    [Fact]
    public static void GetNameReturnsTheConstantNameOrNull()
    {
        Assert.Equal("Second", Enum.GetName(Sample.Second));
        Assert.Null(Enum.GetName((Sample)3));
    }

    [Fact]
    public static void IsDefinedIsTrueOnlyForConstantValues()
    {
        Assert.True(Enum.IsDefined(Sample.Fourth));
        Assert.False(Enum.IsDefined((Sample)3));
    }

    [Fact]
    public static void ParseConvertsNamesAndNumericValues()
    {
        Assert.Equal(Sample.Second, Enum.Parse<Sample>("Second"));
        Assert.Equal(Sample.Fourth, Enum.Parse<Sample>("4"));
        _ = Assert.ThrowsAny<ArgumentException>(() => Enum.Parse<Sample>("second"));
    }

    [Fact]
    public static void ParseWithIgnoreCaseConvertsNamesRegardlessOfCase()
    {
        Assert.Equal(Sample.Second, Enum.Parse<Sample>("second", ignoreCase: true));
        _ = Assert.ThrowsAny<ArgumentException>(() =>
            Enum.Parse<Sample>("second", ignoreCase: false)
        );
    }
}
