// ActivatorUtilityTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class ActivatorUtilityTests
{
    private class Sample(string value)
    {
        public string Value { get; } = value;

        public Sample()
            : this("default") { }
    }

    private sealed class DerivedSample : Sample;

    [Fact]
    public static void CreateInstanceUsesTheParameterlessConstructorWithoutArguments()
    {
        var instance = ActivatorUtility.CreateInstance<Sample>(typeof(Sample));

        Assert.Equal("default", instance.Value);
    }

    [Fact]
    public static void CreateInstancePassesArgumentsToTheConstructor()
    {
        var instance = ActivatorUtility.CreateInstance<Sample>(typeof(Sample), "given");

        Assert.Equal("given", instance.Value);
    }

    [Fact]
    public static void CreateInstanceCreatesTheGivenTypeCastToTheRequestedType()
    {
        var instance = ActivatorUtility.CreateInstance<Sample>(typeof(DerivedSample));

        Assert.True(instance.GetType() == typeof(DerivedSample));
    }

    [Fact]
    public static void CreateInstanceThrowsOnNullType() =>
        _ = Assert.ThrowsAny<InvalidOperationException>(() =>
            ActivatorUtility.CreateInstance<Sample>(null)
        );

    [Fact]
    public static void CreateInstanceThrowsOnNullableValueType() =>
        _ = Assert.ThrowsAny<InvalidOperationException>(() =>
            ActivatorUtility.CreateInstance<int?>(typeof(int?))
        );
}
