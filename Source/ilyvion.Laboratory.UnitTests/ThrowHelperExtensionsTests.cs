// ThrowHelperExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class ThrowHelperExtensionsTests
{
    private static TException? Catch<TException>(Action action)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException e)
        {
            return e;
        }
        return null;
    }

    [Fact]
    public static void ThrowIfNullThrowsWithArgumentNameOnNull()
    {
        object? argument = null;

        var caught = Catch<ArgumentNullException>(() =>
            ArgumentNullException.ThrowIfNull(argument)
        );

        Assert.True(caught?.GetType() == typeof(ArgumentNullException));
        Assert.Equal(nameof(argument), caught?.ParamName);
    }

    [Fact]
    public static void ThrowIfNullDoesNotThrowOnNonNull()
    {
        var argument = new object();

        var caught = Catch<ArgumentNullException>(() =>
            ArgumentNullException.ThrowIfNull(argument)
        );

        Assert.True(caught == null);
    }

    [Fact]
    public static void ThrowIfNegativeThrowsWithArgumentNameAndValueOnNegative()
    {
        var count = -1;

        var caught = Catch<ArgumentOutOfRangeException>(() =>
            ArgumentOutOfRangeException.ThrowIfNegative(count)
        );

        Assert.True(caught?.GetType() == typeof(ArgumentOutOfRangeException));
        Assert.Equal(nameof(count), caught?.ParamName);
        Assert.True(Equals(caught?.ActualValue, -1));
    }

    [Fact]
    public static void SignHelpersAcceptAndRejectTheExpectedValues()
    {
        Assert.True(
            Catch<ArgumentOutOfRangeException>(() => ArgumentOutOfRangeException.ThrowIfNegative(0))
                == null
        );
        Assert.True(
            Catch<ArgumentOutOfRangeException>(() => ArgumentOutOfRangeException.ThrowIfZero(0))
                != null
        );
        Assert.True(
            Catch<ArgumentOutOfRangeException>(() => ArgumentOutOfRangeException.ThrowIfZero(-1f))
                == null
        );
        Assert.True(
            Catch<ArgumentOutOfRangeException>(() =>
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(0L)
            ) != null
        );
        Assert.True(
            Catch<ArgumentOutOfRangeException>(() =>
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(0.5)
            ) == null
        );
    }

    [Fact]
    public static void ComparisonHelpersAcceptAndRejectTheExpectedValues()
    {
        Assert.True(
            Catch<ArgumentOutOfRangeException>(() => ArgumentOutOfRangeException.ThrowIfEqual(1, 1))
                != null
        );
        Assert.True(
            Catch<ArgumentOutOfRangeException>(() =>
                ArgumentOutOfRangeException.ThrowIfNotEqual(1, 1)
            ) == null
        );
        Assert.True(
            Catch<ArgumentOutOfRangeException>(() =>
                ArgumentOutOfRangeException.ThrowIfGreaterThan(2, 1)
            ) != null
        );
        Assert.True(
            Catch<ArgumentOutOfRangeException>(() =>
                ArgumentOutOfRangeException.ThrowIfGreaterThan(1, 1)
            ) == null
        );
        Assert.True(
            Catch<ArgumentOutOfRangeException>(() =>
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(1, 1)
            ) != null
        );
        Assert.True(
            Catch<ArgumentOutOfRangeException>(() =>
                ArgumentOutOfRangeException.ThrowIfLessThan(0, 1)
            ) != null
        );
        Assert.True(
            Catch<ArgumentOutOfRangeException>(() =>
                ArgumentOutOfRangeException.ThrowIfLessThan(1, 1)
            ) == null
        );
        Assert.True(
            Catch<ArgumentOutOfRangeException>(() =>
                ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(1, 1)
            ) != null
        );
    }
}
