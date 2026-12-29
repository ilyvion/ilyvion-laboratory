// RichTextLayout.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if v1_7_OR_GREATER
using UnityStubs.Gui;
#endif

namespace ilyvion.Laboratory.UI;

/// <summary>
/// Finds where part of a label's text is drawn.
/// </summary>
internal static class RichTextLayout
{
#if !v1_7_OR_GREATER
    private static readonly GUIContent TempContent = new();
#endif

    /// <summary>
    /// The areas that the characters from <paramref name="start"/> up to <paramref name="end"/> of
    /// <paramref name="richText"/> take up when it is drawn in <paramref name="rect"/> with the
    /// current font and anchor: one for each line they are on. The indices count the characters of
    /// rich text tags too. The anchor has to be one of the left ones.
    /// </summary>
    public static List<Rect> GetSpanRects(Rect rect, string richText, int start, int end)
    {
        var rects = new List<Rect>();
        if (end <= start)
        {
            return rects;
        }

        var style = Text.CurFontStyle;
#if v1_7_OR_GREATER
        if (GuiBackend.Current is not { } backend)
        {
            return rects;
        }

        var content = new Rect(
            rect.x + style.padding.left + style.contentOffset.x,
            rect.y + style.padding.top + style.contentOffset.y,
            Mathf.Max(0f, rect.width - style.padding.horizontal),
            Mathf.Max(0f, rect.height - style.padding.vertical)
        );
        var wrapWidth = style.wordWrap ? content.width : -1f;

        var textHeight = backend
            .MeasureText(style.FontIndex, style.fontSize, style.fontStyle, richText, wrapWidth)
            .y;
        // TextAnchor's values are in rows of three: upper, middle and lower.
        var row = (int)style.alignment / 3;
        var top = content.y + ((content.height - textHeight) * row * 0.5f);

        backend.TextSelectionRects(
            style.FontIndex,
            style.fontSize,
            style.fontStyle,
            richText,
            wrapWidth,
            start,
            end,
            rects
        );
        for (var i = 0; i < rects.Count; i++)
        {
            var spanRect = rects[i];
            spanRect.x += content.x;
            spanRect.y += top;
            rects[i] = spanRect;
        }
        _ = rects.RemoveAll(spanRect => spanRect.width <= 0f);
#else
        TempContent.text = richText;
        var lineStart = style.GetCursorPixelPosition(rect, TempContent, start);
        var previous = lineStart;
        for (var i = start + 1; i <= end; i++)
        {
            var position = style.GetCursorPixelPosition(rect, TempContent, i);
            if (Mathf.Abs(position.y - lineStart.y) > 1f)
            {
                AddLine();
                lineStart = position;
            }
            previous = position;
        }
        AddLine();

        void AddLine()
        {
            if (previous.x > lineStart.x)
            {
                rects.Add(
                    new Rect(lineStart.x, lineStart.y, previous.x - lineStart.x, style.lineHeight)
                );
            }
        }
#endif

        return rects;
    }
}
