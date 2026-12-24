// BoxedTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class BoxedTests
{
    [Fact]
    public static void ValueGetReturnsInitialValue()
    {
        var boxed = new Boxed<int>(5);

        Assert.Equal(5, boxed.Value);
    }

    [Fact]
    public static void ValueSetUpdatesValue()
    {
        var boxed = new Boxed<int>(5) { Value = 10 };

        Assert.Equal(10, boxed.Value);
    }

    [Fact]
    public static void RefValueMutatesThroughReference()
    {
        var boxed = new Boxed<int>(5);
        Assert.Equal(5, boxed.Value);

        boxed.RefValue = 42;

        Assert.Equal(42, boxed.Value);
    }

    [Fact]
    public static void ImplicitConversionToValueReturnsCurrentValue()
    {
        var boxed = new Boxed<int>(7);

        int converted = boxed;

        Assert.Equal(7, converted);
    }

    [Fact]
    public static void ExplicitConversionFromValueCreatesBoxedWithThatValue()
    {
        var boxed = (Boxed<int>)7;

        Assert.Equal(7, boxed.Value);
    }

    [Fact]
    public static void ToAnyBoxedCopiesCurrentValue()
    {
        var boxed = new Boxed<int>(3);

        var anyBoxed = boxed.ToAnyBoxed();

        Assert.Equal(3, anyBoxed.Value);
    }

    [Fact]
    public static void AnyBoxedValueGetReturnsInitialValue()
    {
        var anyBoxed = new AnyBoxed<string>("hello");

        Assert.Equal("hello", anyBoxed.Value);
    }

    [Fact]
    public static void AnyBoxedValueSetUpdatesValue()
    {
        var anyBoxed = new AnyBoxed<string>("hello") { Value = "world" };

        Assert.Equal("world", anyBoxed.Value);
    }

    [Fact]
    public static void AnyBoxedRefValueMutatesThroughReference()
    {
        var anyBoxed = new AnyBoxed<string>("hello");
        Assert.Equal("hello", anyBoxed.Value);

        anyBoxed.RefValue = "world";

        Assert.Equal("world", anyBoxed.Value);
    }

    [Fact]
    public static void AnyBoxedImplicitConversionToValueReturnsCurrentValue()
    {
        var anyBoxed = new AnyBoxed<string>("hello");

        string converted = anyBoxed;

        Assert.Equal("hello", converted);
    }

    [Fact]
    public static void AnyBoxedExplicitConversionFromValueCreatesBoxedWithThatValue()
    {
        var anyBoxed = (AnyBoxed<string>)"hello";

        Assert.Equal("hello", anyBoxed.Value);
    }
}
