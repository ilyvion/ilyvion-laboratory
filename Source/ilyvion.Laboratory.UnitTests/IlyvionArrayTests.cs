// IlyvionArrayTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class IlyvionArrayTests
{
    [Fact]
    public static void SortBySortsByTheSelectedKey()
    {
        string[] array = ["ccc", "a", "dddd", "bb"];

        array.SortBy(x => x.Length);

        Assert.Equal(["a", "bb", "ccc", "dddd"], array);
    }

    [Fact]
    public static void SortByWithARangeLeavesTheRestAlone()
    {
        int[] array = [9, 4, 3, 2, 0];

        array.SortBy(1, 3, x => x);

        Assert.Equal([9, 2, 3, 4, 0], array);
    }

    [Fact]
    public static void SortByAcceptsArraysWithNothingToSort()
    {
        int[] empty = [];
        int[] single = [1];

        empty.SortBy(x => x);
        empty.SortBy(0, 0, x => x);
        single.SortBy(x => x);
        single.SortBy(0, 1, x => x);

        Assert.Empty(empty);
        Assert.Equal([1], single);
    }

    [Fact]
    public static void SortByThrowsOnNull()
    {
        int[] array = null!;

        _ = Assert.Throws<ArgumentNullException>(() => array.SortBy(x => x));
        _ = Assert.Throws<ArgumentNullException>(() => array.SortBy(0, 0, x => x));
    }
}
