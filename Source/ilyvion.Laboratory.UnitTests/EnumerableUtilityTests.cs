// EnumerableUtilityTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class EnumerableUtilityTests
{
    [Fact]
    public static void LazyOrderBySortsAscending()
    {
        int[] source = [5, 3, 4, 1, 2];

        var result = source.LazyOrderBy(x => x).ToArray();

        Assert.Equal(5, result.Length);
        Assert.Equal(1, result[0]);
        Assert.Equal(2, result[1]);
        Assert.Equal(3, result[2]);
        Assert.Equal(4, result[3]);
        Assert.Equal(5, result[4]);
    }

    [Fact]
    public static void LazyOrderByDescendingSortsDescending()
    {
        int[] source = [5, 3, 4, 1, 2];

        var result = source.LazyOrderByDescending(x => x).ToArray();

        Assert.Equal(5, result[0]);
        Assert.Equal(4, result[1]);
        Assert.Equal(3, result[2]);
        Assert.Equal(2, result[3]);
        Assert.Equal(1, result[4]);
    }

    [Fact]
    public static void LazyOrderBySortsLargeSequenceExercisingQuicksortBranch()
    {
        // The iterative quicksort in OrderedEnumerable falls back to insertion sort for
        // ranges of 8 elements or fewer; use a sequence larger than that to exercise the
        // partition/recursive-range branch as well.
        var source = Enumerable.Range(0, 100).Reverse().ToArray();

        var result = source.LazyOrderBy(x => x).ToArray();

        Assert.Equal(100, result.Length);
        for (var i = 0; i < result.Length; i++)
        {
            Assert.Equal(i, result[i]);
        }
    }

    [Fact]
    public static void LazyOrderByIsStableForEqualKeys()
    {
        (int Key, int OriginalIndex)[] source = [(1, 0), (2, 1), (1, 2), (2, 3), (1, 4)];

        var result = source.LazyOrderBy(x => x.Key).ToArray();

        // All "1" keys should retain their relative order, and likewise for "2" keys.
        var onesInOrder = result.Where(x => x.Key == 1).Select(x => x.OriginalIndex).ToArray();
        var twosInOrder = result.Where(x => x.Key == 2).Select(x => x.OriginalIndex).ToArray();

        Assert.Equal(3, onesInOrder.Length);
        Assert.Equal(0, onesInOrder[0]);
        Assert.Equal(2, onesInOrder[1]);
        Assert.Equal(4, onesInOrder[2]);

        Assert.Equal(2, twosInOrder.Length);
        Assert.Equal(1, twosInOrder[0]);
        Assert.Equal(3, twosInOrder[1]);
    }

    [Fact]
    public static void LazyOrderByThenBySortsByChainedKeys()
    {
        (int Primary, int Secondary)[] source = [(1, 2), (0, 1), (1, 1), (0, 2)];

        var result = source
            .LazyOrderBy(x => x.Primary)
            .CreateOrderedEnumerable(x => x.Secondary, null, false)
            .ToArray();

        Assert.Equal((0, 1), result[0]);
        Assert.Equal((0, 2), result[1]);
        Assert.Equal((1, 1), result[2]);
        Assert.Equal((1, 2), result[3]);
    }

    [Fact]
    public static void LazyOrderByReturnsEmptyForEmptySource()
    {
        var source = Array.Empty<int>();

        var result = source.LazyOrderBy(x => x).ToArray();

        Assert.Empty(result);
    }

    [Fact]
    public static void LazyOrderByReturnsSingleElementForSingletonSource()
    {
        int[] source = [42];

        var result = source.LazyOrderBy(x => x).ToArray();

        _ = Assert.Single(result);
        Assert.Equal(42, result[0]);
    }
}
