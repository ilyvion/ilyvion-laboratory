// SettingValidators.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Ready-made checks for <see cref="Setting{T}.Validator"/>.
/// </summary>
[SinceVersion(0, 37, 0)]
public static class SettingValidators
{
    /// <summary>
    /// Accepts the values from <paramref name="min"/> to <paramref name="max"/>, both included.
    /// </summary>
    /// <typeparam name="T">The type of the setting's value.</typeparam>
    /// <param name="min">The lowest valid value.</param>
    /// <param name="max">The highest valid value.</param>
    /// <exception cref="ArgumentException">
    /// <paramref name="min"/> is higher than <paramref name="max"/>.
    /// </exception>
    [SinceVersion(0, 37, 0)]
    public static Func<T, bool> InRange<T>(T min, T max)
        where T : struct, IComparable<T> =>
        min.CompareTo(max) > 0
            ? throw new ArgumentException(
                $"The lowest value, {min}, is higher than the highest, {max}.",
                nameof(min)
            )
            : value => value.CompareTo(min) >= 0 && value.CompareTo(max) <= 0;

    /// <summary>
    /// Accepts the values that <typeparamref name="T"/> has a name for. Combinations of flags have
    /// none, unless the enum declares them.
    /// </summary>
    /// <typeparam name="T">The enum.</typeparam>
    [SinceVersion(0, 37, 0)]
    public static Func<T, bool> IsDefined<T>()
        where T : struct, Enum =>
#if v1_7_OR_GREATER
        Enum.IsDefined;
#else
        value => Enum.IsDefined(typeof(T), value);
#endif
}
