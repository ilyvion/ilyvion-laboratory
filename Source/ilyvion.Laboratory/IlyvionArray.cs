// IlyvionArray.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

[SinceVersion(0, 5, 0)]
public static class IlyvionArray
{
    [SinceVersion(0, 5, 0)]
    public static void SortBy<T, TSortBy>(this T[] list, Func<T, TSortBy> selector)
        where TSortBy : IComparable<TSortBy>
    {
        ArgumentNullException.ThrowIfNull(list);

        if (list.Length > 1)
        {
            Array.Sort(list, (a, b) => selector(a).CompareTo(selector(b)));
        }
    }

    [SinceVersion(0, 5, 0)]
    public static void SortBy<T, TSortBy>(
        this T[] list,
        int index,
        int length,
        Func<T, TSortBy> selector
    )
        where TSortBy : IComparable<TSortBy>
    {
        ArgumentNullException.ThrowIfNull(list);

        if (list.Length > 1)
        {
            Array.Sort(
                list,
                index,
                length,
                Comparer<T>.Create((a, b) => selector(a).CompareTo(selector(b)))
            );
        }
    }
}
