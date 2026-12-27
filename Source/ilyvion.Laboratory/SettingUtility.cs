// SettingUtility.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// The parts of declared settings that need neither the game nor Unity.
/// </summary>
internal static class SettingUtility
{
    /// <summary>
    /// The value a slider gives for the position <paramref name="value"/>: the nearest one that is
    /// a whole number of <paramref name="step"/>s from <paramref name="min"/>, or one of the ends.
    /// </summary>
    /// <param name="value">The position of the slider.</param>
    /// <param name="min">The lowest value.</param>
    /// <param name="max">The highest value.</param>
    /// <param name="step">
    /// The distance between two values; <see langword="null"/> to allow any value.
    /// </param>
    public static double Snap(double value, double min, double max, double? step)
    {
        if (value <= min)
        {
            return min;
        }
        if (value >= max)
        {
            return max;
        }
        if (step is not { } size || size <= 0)
        {
            return value;
        }

        var steps = Math.Round((value - min) / size, MidpointRounding.AwayFromZero);
        return Math.Min(min + (steps * size), max);
    }

    /// <summary>
    /// The translation key of a setting: its saved name with an upper case first letter, after
    /// <paramref name="prefix"/>.
    /// </summary>
    public static string TranslationKey(string prefix, string name) =>
        prefix + char.ToUpperInvariant(name[0]) + name[1..];
}
