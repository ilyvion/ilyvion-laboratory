// Utils.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

#pragma warning disable CA1724

[SinceVersion(0, 3, 0)]
public static class Utils
{
    private static readonly string[] _untranslatedUnitPrefixes = ["", "k", "M", "G"];

    internal static InvalidOperationException MissingInitialization(string problematicType) =>
        new(
            $"{problematicType} is not properly initialized. "
                + $"Is the {Constants.AssemblyName} library in use without the companion mod being active?"
        );

    /// <summary>
    /// Matches on <see cref="ModMetaData.PackageIdNonUnique"/>, which lacks the <c>_steam</c>
    /// postfix a Workshop copy's package id gets when a local copy of the mod is also installed.
    /// </summary>
    internal static ModMetaData? FindActiveMod(string packageId) =>
        ModsConfig.ActiveModsInLoadOrder.FirstOrDefault(mod =>
            string.Equals(mod.PackageIdNonUnique, packageId, StringComparison.OrdinalIgnoreCase)
        );

    /// <summary>
    /// Round up to given precision, saturating at <see cref="int.MaxValue"/>
    /// </summary>
    /// <param name="value">input</param>
    /// <param name="precision">number of digits to preserve past the magnitude, should be equal to or greater than zero.</param>
    [SinceVersion(0, 3, 0)]
    public static int CeilToPrecision(float value, int precision = 1)
    {
        if (value >= int.MaxValue)
        {
            return int.MaxValue;
        }

        var magnitude = Mathf.FloorToInt(Mathf.Log10(value + 1));
        var unit = Mathf.FloorToInt(Mathf.Pow(10, Mathf.Max(magnitude - precision, 0)));
        return (int)Math.Min((long)Mathf.CeilToInt((value + 1) / unit) * unit, int.MaxValue);
    }

    /// <summary>
    /// Shows a value with at most one decimal and its unit, shortened with a unit prefix when it
    /// reaches <paramref name="threshold"/>, such as <c>1.5 kW</c> for 1500 W.
    /// </summary>
    /// <param name="value">The value to show.</param>
    /// <param name="suffix">The unit, which is shown as it is given.</param>
    /// <param name="threshold">How much larger each unit prefix is than the one before it.</param>
    /// <param name="unitSuffixes">
    /// The unit prefixes, starting with the one for values below <paramref name="threshold"/>. By
    /// default, these are none, k, M and G, in the player's language.
    /// </param>
    [SinceVersion(0, 3, 0)]
    public static string FormatCount(
        float value,
        string suffix,
        int threshold = 1000,
        string[]? unitSuffixes = null
    ) => FormatCount(value, suffix, decimals: 1, threshold, unitSuffixes);

    /// <summary>
    /// Shows at most <paramref name="decimals"/> decimals of a value that is too small to be
    /// shortened. A shortened value has at most one.
    /// </summary>
    internal static string FormatCount(
        float value,
        string suffix,
        int decimals,
        int threshold,
        string[]? unitSuffixes
    )
    {
        var unitSuffixCount = (unitSuffixes ?? _untranslatedUnitPrefixes).Length;

        var i = 0;
        var shownDecimals = decimals;
        var shownValue = RoundToDecimals(value, shownDecimals);
        while (Math.Abs(shownValue) >= threshold && i < unitSuffixCount - 1)
        {
            value /= threshold;
            i++;
            shownDecimals = 1;
            shownValue = RoundToDecimals(value, shownDecimals);
        }

        // The suffixes stay out of the format string, where characters such as '%' have a meaning.
        var decimalDigits = new string('#', shownDecimals);
        var number = shownValue.ToString($"0.{decimalDigits}", CultureInfo.CurrentCulture);
        var unitPrefix = unitSuffixes is null ? DefaultUnitPrefix(i) : unitSuffixes[i];
        return $"{number} {unitPrefix}{suffix}";
    }

    // Uses no game types itself, so that values without a unit prefix don't need the game.
    private static string DefaultUnitPrefix(int index) =>
        index == 0 ? _untranslatedUnitPrefixes[index] : TranslatedUnitPrefix(index);

    private static string TranslatedUnitPrefix(int index) =>
        index switch
        {
            // Translating logs an error while the game hasn't chosen its language yet.
            _ when LanguageDatabase.activeLanguage is null => _untranslatedUnitPrefixes[index],
            1 => LanguageData.UnitPrefix.Kilo,
            2 => LanguageData.UnitPrefix.Mega,
            3 => LanguageData.UnitPrefix.Giga,
            _ => throw new ArgumentOutOfRangeException(nameof(index), index, null),
        };

    private static float RoundToDecimals(float value, int decimals) =>
        (float)Math.Round(value, decimals, MidpointRounding.AwayFromZero);
}
