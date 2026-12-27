// RecentColors.cs
// Copyright (c) 2018 Karel Kroeze
// Copyright (c) 2026 Alexander Krivács Schrøder
// Adapted from https://github.com/fluffy-mods/ColourPicker, see LICENSE in this folder.

namespace ilyvion.Laboratory.UI.ColorPicker;

/// <summary>
/// The colours that the player chose last, the latest first. The file they are saved in is shared
/// with other mods that have a version of the same colour picker.
/// </summary>
internal static class RecentColors
{
    private const int MaxCount = 20;
    private const string RootNodeName = "ColorPicker";

    private static List<Color>? _colors;

    public static IReadOnlyList<Color> Colors => _colors ??= Read();

    internal static string FilePath =>
        Path.Combine(GenFilePaths.ConfigFolderPath, "ColorPicker.xml");

    public static void Add(Color color)
    {
        // Read again, since another mod's colour picker may have saved the file.
        _colors = [color, .. Read().Where(other => other != color).Take(MaxCount - 1)];
        Write(_colors);
    }

    /// <summary>Has the file read again when the colours are next needed.</summary>
    internal static void Forget() => _colors = null;

    private static List<Color> Read()
    {
        List<Color>? colors = null;
        try
        {
            if (File.Exists(FilePath))
            {
                // Unlike Load, this accepts a file without a meta header, as other mods save it.
                ScribeFileUtility.LoadFromString(
                    File.ReadAllText(FilePath),
                    () => Look(ref colors)
                );
            }
        }
#pragma warning disable CA1031 // Do not catch general exception types - the player can choose a colour without the recent ones
        catch (Exception e)
        {
            Logger.LogWarning($"Could not load the colour picker's recent colours: {e}");
        }
#pragma warning restore CA1031
        return colors ?? [];
    }

    private static void Write(List<Color>? colors)
    {
        try
        {
            ScribeFileUtility.Save(FilePath, RootNodeName, () => Look(ref colors));
        }
#pragma warning disable CA1031 // Do not catch general exception types - the chosen colour must still be used
        catch (Exception e)
        {
            Logger.LogWarning($"Could not save the colour picker's recent colours: {e}");
        }
#pragma warning restore CA1031
    }

    private static void Look(ref List<Color>? colors) =>
        Scribe_Collections.Look(ref colors, "RecentColors", LookMode.Value);
}
