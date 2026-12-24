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

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public static void CountIsExactlyComparesTheCount(int count, bool expected)
    {
        int[] collection = [1, 2, 3];

        Assert.Equal(expected, collection.CountIsExactly(count));
        Assert.Equal(expected, Iterate(collection).CountIsExactly(count));
    }

    [Fact]
    public static void CountIsExactlyZeroOnlyForEmptySequences()
    {
        Assert.True(Iterate<int>([]).CountIsExactly(0));
        Assert.False(Iterate([1]).CountIsExactly(0));
    }

    [Fact]
    public static void CountIsExactlyStopsOnceTheCountIsExceeded()
    {
        var read = 0;
        var source = Enumerable.Range(0, 100).Select(_ => ++read);

        Assert.False(source.CountIsExactly(2));
        Assert.Equal(3, read);
    }

    [Fact]
    public static void CountIsExactlyRejectsInvalidArguments()
    {
        IEnumerable<int> missing = null!;
        int[] source = [1];

        _ = Assert.Throws<ArgumentNullException>(() => missing.CountIsExactly(0));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => source.CountIsExactly(-1));
    }

    // The nullable declarations here and in the WhereNotNull tests are part of what is tested: with
    // the wrong annotations on the methods, the build has nullability warnings.
    [Fact]
    public static void EmptyIfNullReturnsAnEmptySequenceForNull()
    {
        IEnumerable<int>? source = null;

        Assert.Empty(source.EmptyIfNull());
    }

    [Fact]
    public static void EmptyIfNullReturnsTheSourceWhenThereIsOne()
    {
        IEnumerable<int> source = [1, 2];

        Assert.Same(source, source.EmptyIfNull());
    }

    [Fact]
    public static void NullableSumAddsTheValues()
    {
        Assert.Equal<decimal?>(3.5m, new decimal?[] { 1.5m, 2m }.NullableSum());
        Assert.Equal<double?>(3.5, new double?[] { 1.5, 2 }.NullableSum());
        Assert.Equal<int?>(3, new int?[] { 1, 2 }.NullableSum());
        Assert.Equal<long?>(3, new long?[] { 1, 2 }.NullableSum());
        Assert.Equal<float?>(3.5f, new float?[] { 1.5f, 2 }.NullableSum());
    }

    [Fact]
    public static void NullableSumOfAnEmptySequenceIsZero()
    {
        Assert.Equal<decimal?>(0, Array.Empty<decimal?>().NullableSum());
        Assert.Equal<double?>(0, Array.Empty<double?>().NullableSum());
        Assert.Equal<int?>(0, Array.Empty<int?>().NullableSum());
        Assert.Equal<long?>(0, Array.Empty<long?>().NullableSum());
        Assert.Equal<float?>(0, Array.Empty<float?>().NullableSum());
    }

    [Fact]
    public static void NullableSumIsNullWhenAnyValueIs()
    {
        Assert.Null(new decimal?[] { 1, null, 2 }.NullableSum());
        Assert.Null(new double?[] { 1, null, 2 }.NullableSum());
        Assert.Null(new int?[] { 1, null, 2 }.NullableSum());
        Assert.Null(new long?[] { 1, null, 2 }.NullableSum());
        Assert.Null(new float?[] { 1, null, 2 }.NullableSum());
    }

    [Fact]
    public static void NullableSumOfIntegersThrowsOnOverflow()
    {
        _ = Assert.Throws<OverflowException>(() => new int?[] { int.MaxValue, 1 }.NullableSum());
        _ = Assert.Throws<OverflowException>(() => new long?[] { long.MaxValue, 1 }.NullableSum());
    }

    [Fact]
    public static void NullableSumThrowsOnNull()
    {
        AssertRejectsNullSource(() => ((IEnumerable<decimal?>)null!).NullableSum());
        AssertRejectsNullSource(() => ((IEnumerable<double?>)null!).NullableSum());
        AssertRejectsNullSource(() => ((IEnumerable<int?>)null!).NullableSum());
        AssertRejectsNullSource(() => ((IEnumerable<long?>)null!).NullableSum());
        AssertRejectsNullSource(() => ((IEnumerable<float?>)null!).NullableSum());
    }

    [Fact]
    public static void WhereNotNullKeepsTheReferencesThatAreNotNull()
    {
        IEnumerable<string?> source = ["a", null, "bb"];

        var lengths = source.WhereNotNull().Select(x => x.Length);

        Assert.Equal([1, 2], lengths);
    }

    [Fact]
    public static void WhereNotNullKeepsTheValuesThatAreNotNull()
    {
        IEnumerable<int?> source = [0, null, 1];

        var result = source.WhereNotNull();

        Assert.Equal([0, 1], result);
    }

    // It has to throw right away, not when the result is enumerated.
    [Fact]
    public static void WhereNotNullThrowsOnNull()
    {
        AssertRejectsNullSource(() => ((IEnumerable<string>)null!).WhereNotNull());
        AssertRejectsNullSource(() => ((IEnumerable<int?>)null!).WhereNotNull());
    }

    private static void AssertRejectsNullSource(Func<object?> call) =>
        Assert.Equal("source", Assert.Throws<ArgumentNullException>(call).ParamName);

    // Hides the collection's Count, so that it has to be enumerated.
    private static IEnumerable<T> Iterate<T>(T[] items)
    {
        foreach (var item in items)
        {
            yield return item;
        }
    }
}
