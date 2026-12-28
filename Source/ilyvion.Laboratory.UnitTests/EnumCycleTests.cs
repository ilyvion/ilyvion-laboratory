// EnumCycleTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class EnumCycleTests
{
    private enum Sample
    {
        First = 1,
        Second = 2,
        Fourth = 4,
    }

#pragma warning disable CA1069 // The duplicate value is what is tested.
    private enum WithAlias
    {
        First,
        AlsoFirst = 0,
        Second,
    }
#pragma warning restore CA1069

    private enum Empty { }

    [Fact]
    public static void NextGoesThroughEveryConstantAndStartsOver()
    {
        Assert.Equal(Sample.Second, EnumCycle<Sample>.Next(Sample.First));
        Assert.Equal(Sample.Fourth, EnumCycle<Sample>.Next(Sample.Second));
        Assert.Equal(Sample.First, EnumCycle<Sample>.Next(Sample.Fourth));
    }

    [Fact]
    public static void NextOfAnUndefinedValueIsTheFirstConstant() =>
        Assert.Equal(Sample.First, EnumCycle<Sample>.Next((Sample)3));

    [Fact]
    public static void NextGetsPastConstantsWithTheSameValue()
    {
        Assert.Equal(WithAlias.Second, EnumCycle<WithAlias>.Next(WithAlias.First));
        Assert.Equal(WithAlias.First, EnumCycle<WithAlias>.Next(WithAlias.Second));
    }

    [Fact]
    public static void NextInAnEnumWithoutConstantsIsTheSameValue() =>
        Assert.Equal((Empty)5, EnumCycle<Empty>.Next((Empty)5));

    [Fact]
    public static void ValuesHasEveryValueOnceInOrder()
    {
        Assert.Equal([Sample.First, Sample.Second, Sample.Fourth], EnumCycle<Sample>.Values);
        Assert.Equal([WithAlias.First, WithAlias.Second], EnumCycle<WithAlias>.Values);
        Assert.Empty(EnumCycle<Empty>.Values);
    }
}
