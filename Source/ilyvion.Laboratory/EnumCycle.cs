// EnumCycle.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>Steps through the constants of <typeparamref name="TEnum"/>.</summary>
internal static class EnumCycle<TEnum>
    where TEnum : struct, Enum
{
    // Constants with the same value would otherwise keep Next from getting past them.
    private static readonly TEnum[] _values = [.. Enum.GetValues<TEnum>().Distinct()];

    /// <summary>The constants, with only one of those that have the same value.</summary>
    public static IReadOnlyList<TEnum> Values => _values;

    /// <summary>
    /// Returns the constant after <paramref name="value"/>, or the first one if
    /// <paramref name="value"/> is the last or isn't a constant of <typeparamref name="TEnum"/>.
    /// </summary>
    public static TEnum Next(TEnum value) =>
        _values.Length == 0 ? value : _values[(Array.IndexOf(_values, value) + 1) % _values.Length];
}
