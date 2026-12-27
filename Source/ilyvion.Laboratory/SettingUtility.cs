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

    /// <summary>
    /// The colour as hexadecimal digits, two for each component; those of <paramref name="a"/> are
    /// left out if the colour is opaque.
    /// </summary>
    public static string ToHexColor(byte r, byte g, byte b, byte a) =>
        string.Format(
            CultureInfo.InvariantCulture,
            a == byte.MaxValue ? "{0:X2}{1:X2}{2:X2}" : "{0:X2}{1:X2}{2:X2}{3:X2}",
            r,
            g,
            b,
            a
        );

    /// <summary>
    /// Reads a colour written as 6 hexadecimal digits, or 8 with its opacity, after an optional
    /// <c>#</c>.
    /// </summary>
    public static bool TryParseHexColor(
        string text,
        out (byte R, byte G, byte B, byte A) components
    )
    {
        components = default;
        var digits = text.Trim();
        if (digits.Length > 0 && digits[0] == '#')
        {
            digits = digits[1..];
        }
        if (
            digits.Length is not (6 or 8)
            || !uint.TryParse(
                digits,
                NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture,
                out var number
            )
        )
        {
            return false;
        }

        if (digits.Length == 6)
        {
            number = (number << 8) | byte.MaxValue;
        }
        components = (
            (byte)(number >> 24),
            (byte)((number >> 16) & byte.MaxValue),
            (byte)((number >> 8) & byte.MaxValue),
            (byte)(number & byte.MaxValue)
        );
        return true;
    }
}
