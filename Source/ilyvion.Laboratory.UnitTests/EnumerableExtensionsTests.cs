// EnumerableExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory.UnitTests;

public sealed class EnumerableExtensionsTests
{
    [Fact]
    public static void ChunkToTuplePairsConsecutiveElements()
    {
        int[] source = [1, 2, 3, 4];

        Assert.Equal([(1, 2), (3, 4)], source.ChunkToTuple());
    }

    [Fact]
    public static void ChunkToTupleOfAnEmptySequenceIsEmpty() =>
        Assert.Empty(Array.Empty<int>().ChunkToTuple());

    [Fact]
    public static void ChunkToTupleThrowsOnAnOddNumberOfElements()
    {
        int[] source = [1, 2, 3];

        _ = Assert.Throws<ArgumentException>(() => source.ChunkToTuple().ToArray());
    }

    [Fact]
    public static void ChunkToTupleThrowsOnNull() =>
        Assert.Throws<ArgumentNullException>(() =>
            ((IEnumerable<int>)null!).ChunkToTuple().ToArray()
        );

    [Fact]
    public static void SumTupleSumsEachPosition()
    {
        (int, int)[] source = [(1, 10), (2, 20), (-4, 30)];

        Assert.Equal((-1, 60), source.SumTuple());
    }

    [Fact]
    public static void SumTupleOfAnEmptySequenceIsZero() =>
        Assert.Equal((0, 0), Array.Empty<(int, int)>().SumTuple());

    [Fact]
    public static void SumTupleThrowsOnOverflowInEitherPosition()
    {
        (int, int)[] first = [(int.MaxValue, 0), (1, 0)];
        (int, int)[] second = [(0, int.MaxValue), (0, 1)];

        _ = Assert.Throws<OverflowException>(() => first.SumTuple());
        _ = Assert.Throws<OverflowException>(() => second.SumTuple());
    }

    [Fact]
    public static void SumTupleThrowsOnNull() =>
        Assert.Throws<ArgumentNullException>(() => ((IEnumerable<(int, int)>)null!).SumTuple());

    // All-positive and all-negative sequences show that 0 isn't used as a starting value.
    [Theory]
    [InlineData(new[] { 3, 1, 2 }, 1, 3)]
    [InlineData(new[] { -2, -1, -3 }, -3, -1)]
    [InlineData(new[] { 5 }, 5, 5)]
    [InlineData(new int[0], 0, 0)]
    public static void MinAndMaxFindsBothEnds(int[] source, int min, int max) =>
        Assert.Equal((min, max), source.MinAndMax());

    [Fact]
    public static void MinAndMaxThrowsOnNull() =>
        Assert.Throws<ArgumentNullException>(() => ((IEnumerable<int>)null!).MinAndMax());
}
