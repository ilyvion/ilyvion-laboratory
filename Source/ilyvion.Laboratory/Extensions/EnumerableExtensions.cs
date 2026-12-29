// EnumerableExtensions.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.Extensions;

[SinceVersion(0, 3, 0)]
public static class EnumerableExtensions
{
    [SinceVersion(0, 3, 0)]
    public static IEnumerable<(T, T)> ChunkToTuple<T>(this IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        using var enumerator = items.GetEnumerator();

        while (enumerator.MoveNext())
        {
            var first = enumerator.Current;
            var hasSecond = enumerator.MoveNext();
            if (!hasSecond)
            {
                throw new ArgumentException("Collection must have even number of elements.");
            }
            var second = enumerator.Current;

            yield return (first, second);
        }
    }

    [SinceVersion(0, 3, 0)]
    public static (int, int) SumTuple(this IEnumerable<(int, int)> source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var num1 = 0;
        var num2 = 0;
        foreach (var item in source)
        {
            num1 = checked(num1 + item.Item1);
            num2 = checked(num2 + item.Item2);
        }
        return (num1, num2);
    }

    [SinceVersion(0, 5, 0)]
    public static (int min, int max) MinAndMax(this IEnumerable<int> source)
    {
        var (min, max) = source.Aggregate(
            ((int?)null, (int?)null),
            (acc, value) =>
                (
                    acc.Item1.HasValue ? Math.Min(acc.Item1.Value, value) : value,
                    acc.Item2.HasValue ? Math.Max(acc.Item2.Value, value) : value
                )
        );

        return (min ?? 0, max ?? 0);
    }
}
