// StringExtensions.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

// Parts of the code:
// Copyright Karel Kroeze, 2020-2020

using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Extensions;

[SinceVersion(0, 3, 0)]
public static class StringExtensions
{
    [SinceVersion(0, 3, 0)]
    public static string Bold(this TaggedString text) => text.Resolve().Bold();

    [SinceVersion(0, 3, 0)]
    public static string Bold(this string text) => $"<b>{text}</b>";

    [SinceVersion(0, 3, 0)]
    public static bool Fits(this string text, float width, out Vector2 textSize)
    {
        using (GUIScope.WordWrap(false))
        {
            textSize = TextCache.Size(text);
        }
        return textSize.x < width;
    }

    [SinceVersion(0, 3, 0)]
    public static string Italic(this TaggedString text) => text.Resolve().Italic();

    [SinceVersion(0, 3, 0)]
    public static string Italic(this string text) => $"<i>{text}</i>";

    [SinceVersion(0, 3, 0)]
    public static bool CanParseAsInt(this string text) => int.TryParse(text, out var _);
}
