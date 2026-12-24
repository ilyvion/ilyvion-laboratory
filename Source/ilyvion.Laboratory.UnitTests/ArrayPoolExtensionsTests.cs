// ArrayPoolExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Buffers;
using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory.UnitTests;

public sealed class ArrayPoolExtensionsTests
{
    private sealed class RecordingPool : ArrayPool<int>
    {
        public List<int[]> Returned { get; } = [];

        public override int[] Rent(int minimumLength) => new int[minimumLength];

        public override void Return(int[] array, bool clearArray = false) => Returned.Add(array);
    }

    [Fact]
    public static void RentHasAtLeastTheRequestedLength()
    {
        using var rent = ArrayPool<int>.Shared.RentWithSelfReturn(10);

        Assert.True(rent.Arr.Length >= 10);
    }

    [Fact]
    public static void IndexerReadsAndWritesTheRentedArray()
    {
        using var rent = new RecordingPool().RentWithSelfReturn(3);
        var writable = rent;

        writable[1] = 42;

        Assert.Equal(42, rent.Arr[1]);
        Assert.Equal(42, rent[1]);
    }

    [Fact]
    public static void DisposeReturnsTheRentedArrayToItsPool()
    {
        var pool = new RecordingPool();
        var rent = pool.RentWithSelfReturn(3);
        var array = rent.Arr;

        Assert.Empty(pool.Returned);
        rent.Dispose();

        Assert.Same(array, Assert.Single(pool.Returned));
    }

    [Fact]
    public static void DisposingTwiceReturnsTheArrayOnce()
    {
        var pool = new RecordingPool();
        var rent = pool.RentWithSelfReturn(3);

        rent.Dispose();
        rent.Dispose();

        _ = Assert.Single(pool.Returned);
    }

    // Regression guard: a pool that gets the same array back twice hands it out to two renters.
    [Fact]
    public static void DisposingACopyAsWellReturnsTheArrayOnce()
    {
        var pool = new RecordingPool();
        var rent = pool.RentWithSelfReturn(3);
        var copy = rent;

        copy.Dispose();
        rent.Dispose();

        _ = Assert.Single(pool.Returned);
    }

    [Fact]
    public static void RentEqualsItsCopyBeforeDisposal()
    {
        using var rent = new RecordingPool().RentWithSelfReturn(3);
        var copy = rent;

        AssertEqualRents(rent, copy);
    }

    // Regression guard: equality used to compare the arrays, which are gone after disposal.
    [Fact]
    public static void RentEqualsItsCopyAfterDisposal()
    {
        var rent = new RecordingPool().RentWithSelfReturn(3);
        var copy = rent;

        rent.Dispose();

        AssertEqualRents(rent, copy);
    }

    [Fact]
    public static void SeparateRentsDiffer()
    {
        var pool = new RecordingPool();
        var first = pool.RentWithSelfReturn(3);
        var second = pool.RentWithSelfReturn(3);

        AssertDifferentRents(first, second);
        first.Dispose();
        AssertDifferentRents(first, second);
        second.Dispose();
        AssertDifferentRents(first, second);
    }

    // Regression guard: the hash code used to become 0 on disposal, which lost the rent in a
    // HashSet or Dictionary.
    [Fact]
    public static void DisposedRentIsStillFoundInAHashSet()
    {
        var rent = new RecordingPool().RentWithSelfReturn(3);
        var hashCode = rent.GetHashCode();
        HashSet<SelfReturningRent<int>> set = [rent];

        rent.Dispose();

        Assert.Equal(hashCode, rent.GetHashCode());
        Assert.Contains(rent, set);
    }

    // Regression guard: these members used to throw a NullReferenceException on a default rent.
    [Fact]
    public static void DefaultRentsAreEqual()
    {
        SelfReturningRent<int> first = default;
        SelfReturningRent<int> second = default;

        AssertEqualRents(first, second);
    }

    [Fact]
    public static void DefaultRentDiffersFromARealOne()
    {
        using var rent = new RecordingPool().RentWithSelfReturn(3);

        AssertDifferentRents(default, rent);
    }

    [Fact]
    public static void DisposingADefaultRentDoesNothing()
    {
        SelfReturningRent<int> rent = default;

        Assert.Null(Record.Exception(rent.Dispose));
    }

    private static void AssertEqualRents(SelfReturningRent<int> a, SelfReturningRent<int> b)
    {
        Assert.True(a.Equals(b));
        Assert.True(a.Equals((object)b));
        Assert.True(a == b);
        Assert.False(a != b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    private static void AssertDifferentRents(SelfReturningRent<int> a, SelfReturningRent<int> b)
    {
        Assert.False(a.Equals(b));
        Assert.False(b.Equals(a));
        Assert.False(a.Equals((object)b));
        Assert.False(a == b);
        Assert.True(a != b);
    }
}
