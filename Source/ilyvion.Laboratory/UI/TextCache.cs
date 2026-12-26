// TextCache.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.Collections;

namespace ilyvion.Laboratory.UI;

/// <summary>
/// Measures text like <see cref="Text.CalcSize"/> and <see cref="Text.CalcHeight"/>, but remembers
/// the results, for text that is measured each time it is drawn.
/// </summary>
/// <remarks>
/// Results are kept separately for each font, font size, font style, custom font, word wrap setting
/// and UI scale. Only the most recently used ones are kept, so text that is different each time it is
/// drawn, such as a running timer, is better measured directly. Call it only while the game draws
/// its interface.
/// </remarks>
[SinceVersion(0, 37, 0)]
public static class TextCache
{
    private const int Capacity = 500;

    /// <summary>The settings, other than the wrap width, that the size of a text depends on.</summary>
    private readonly record struct TextSettings(
        GameFont Font,
        string? CustomFontKey,
        int FontSize,
        FontStyle FontStyle,
        bool WordWrap,
        float UIScale
    )
    {
        internal static TextSettings Current
        {
            get
            {
                var style = Text.CurFontStyle;
                return new(
                    Text.Font,
                    CustomFontManager.featureEnabled
                        ? CustomFontManager.Instance.CurrentFontKey
                        : null,
                    style.fontSize,
                    style.fontStyle,
                    Text.WordWrap,
                    Prefs.UIScale
                );
            }
        }
    }

    private static readonly LruCache<(string Text, TextSettings Settings), Vector2> _sizes = new(
        Capacity
    );

    private static readonly LruCache<
        (string Text, float Width, TextSettings Settings),
        float
    > _heights = new(Capacity);

    /// <summary>
    /// The size of <paramref name="text"/> in the current font, as <see cref="Text.CalcSize"/>
    /// returns it.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public static Vector2 Size(string text)
    {
        var key = (text, TextSettings.Current);
        if (!_sizes.TryGetValue(key, out var size))
        {
            size = Text.CalcSize(text);
            _sizes.Set(key, size);
        }
        return size;
    }

    /// <summary>
    /// The height of <paramref name="text"/> in the current font when it is wrapped to
    /// <paramref name="width"/>, as <see cref="Text.CalcHeight"/> returns it.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public static float Height(string text, float width)
    {
        var key = (text, width, TextSettings.Current);
        if (!_heights.TryGetValue(key, out var height))
        {
            height = Text.CalcHeight(text, width);
            _heights.Set(key, height);
        }
        return height;
    }

    internal static void Clear()
    {
        _sizes.Clear();
        _heights.Clear();
    }
}
