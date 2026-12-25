// Parts of the code:
// Copyright Karel Kroeze, 2020-2020

using ilyvion.Laboratory.Collections;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Extensions;

[SinceVersion(0, 3, 0)]
[HotSwappable]
public static class StringExtensions
{
    private static readonly LruCache<
        (
            string text,
            float width,
            GameFont font,
            string? customFontKey,
            int fontSize,
            FontStyle fontStyle
        ),
        (bool fits, Vector2 textSize)
    > _fitsCache = new(100);

    internal static void ClearFitsCache() => _fitsCache.Clear();

    [SinceVersion(0, 3, 0)]
    public static string Bold(this TaggedString text) => text.Resolve().Bold();

    [SinceVersion(0, 3, 0)]
    public static string Bold(this string text) => $"<b>{text}</b>";

    [SinceVersion(0, 3, 0)]
    public static bool Fits(this string text, float width, out Vector2 textSize)
    {
        var customFontKey = CustomFontManager.featureEnabled
            ? CustomFontManager.Instance.CurrentFontKey
            : null;
        var style = Text.CurFontStyle;
        var key = (text, width, Text.Font, customFontKey, style.fontSize, style.fontStyle);
        if (_fitsCache.TryGetValue(key, out var value))
        {
            textSize = value.textSize;
            return value.fits;
        }

        using (GUIScope.WordWrap(false))
        {
            textSize = Text.CalcSize(text);
            value = (textSize.x < width, textSize);
        }

        _fitsCache.Set(key, value);
        return value.fits;
    }

    [SinceVersion(0, 3, 0)]
    public static string Italic(this TaggedString text) => text.Resolve().Italic();

    [SinceVersion(0, 3, 0)]
    public static string Italic(this string text) => $"<i>{text}</i>";

    [SinceVersion(0, 3, 0)]
    public static bool CanParseAsInt(this string text) => int.TryParse(text, out var _);
}
