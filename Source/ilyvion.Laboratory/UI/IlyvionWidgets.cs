// IlyvionWidgets.cs
// Copyright (c) 2024, 2026–2027 Alexander Krivács Schrøder

// Parts of the code:
// Copyright Karel Kroeze, 2017-2020

using Verse.Sound;

namespace ilyvion.Laboratory.UI;

[SinceVersion(0, 3, 0)]
public static class IlyvionWidgets
{
    /// <summary>The dashes of the line being drawn; reused to not allocate for every line.</summary>
    private static readonly List<(Vector2 Start, Vector2 End, Color Color)> _dashes = [];

    [SinceVersion(0, 3, 0)]
    public static void DrawDashedLine(
        Vector2 start,
        Vector2 end,
        float rawDashLength,
        Color color,
        float width,
        float dashSpacing = 2f
    )
    {
        _dashes.Clear();
        AddDashes(_dashes, start, end, rawDashLength, color, dashSpacing);
        foreach (var dash in _dashes)
        {
            Widgets.DrawLine(dash.Start, dash.End, dash.Color, width);
        }
    }

    /// <summary>Adds the dashes of a dashed line to <paramref name="lines"/>.</summary>
    internal static void AddDashes(
        List<(Vector2 Start, Vector2 End, Color Color)> lines,
        Vector2 start,
        Vector2 end,
        float rawDashLength,
        Color color,
        float dashSpacing = 2f
    )
    {
        var lineLength = (end - start).magnitude;
        var rawDashCount = lineLength / (rawDashLength + dashSpacing);

        var okayLength = rawDashCount >= 4 || (rawDashLength / 2) < 1;
        while (!okayLength)
        {
            rawDashCount = lineLength / (rawDashLength + dashSpacing);
            if (rawDashCount >= 4 || (rawDashLength / 2) < 1)
            {
                okayLength = true;
            }
            else
            {
                rawDashLength /= 2;
            }
        }

        var dashCount = Mathf.Floor(rawDashCount);
        if (dashCount < 1)
        {
            // There is no room for a dash and its spacing.
            lines.Add((start, end, color));
            return;
        }

        var dashLength = (lineLength - (dashCount * dashSpacing)) / dashCount;
        var dashSpaceLength = dashLength + dashSpacing;

        var rise = end.y - start.y;
        var risePerUnit = rise / lineLength;
        var run = end.x - start.x;
        var runPerUnit = run / lineLength;

        for (var segment = 0; segment < dashCount; segment++)
        {
            var segmentX = start.x + (segment * dashSpaceLength * runPerUnit);
            var segmentY = start.y + (segment * dashSpaceLength * risePerUnit);
            var segmentStart = new Vector2(segmentX, segmentY);
            var segmentEnd = new Vector2(
                segmentX + (dashLength * runPerUnit),
                segmentY + (dashLength * risePerUnit)
            );

            lines.Add((segmentStart, segmentEnd, color));
        }
    }

    [SinceVersion(0, 3, 0)]
    public static bool DisableableButtonText(
        Rect rect,
        string label,
        bool drawBackground = true,
        bool doMouseoverSound = true,
        Color? textColor = null,
        bool enabled = true,
        TextAnchor? overrideTextAnchor = null
    )
    {
        var realizedTextColor = textColor ?? Widgets.NormalOptionColor;

        var color = GUI.color;
        if (!enabled)
        {
            if (drawBackground)
            {
                GUI.color = Color.gray;
                var atlas = Widgets.ButtonBGAtlas;
                Widgets.DrawAtlas(rect, atlas);
                GUI.color = color;
            }
            else
            {
                GUI.color = realizedTextColor;
            }

            var anchor = Text.Anchor;
            Text.Anchor =
                overrideTextAnchor
                ?? (drawBackground ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
            var wordWrap = Text.WordWrap;
            if (rect.height < Text.LineHeight * 2f)
            {
                Text.WordWrap = false;
            }
            Widgets.Label(rect, label);
            Text.Anchor = anchor;
            GUI.color = color;
            Text.WordWrap = wordWrap;

            GUI.color = color;

            return false;
        }
        else
        {
            return Widgets.ButtonText(
                rect,
                label,
                drawBackground,
                doMouseoverSound,
                realizedTextColor,
                enabled
#if !v1_3
                ,
                overrideTextAnchor
#endif
            );
        }
    }

    [SinceVersion(0, 5, 0)]
    public static void Label(
        Rect rect,
        string label,
        TextAnchor textAnchor = TextAnchor.UpperLeft,
        GameFont gameFont = GameFont.Small,
        Color? color = null,
        float leftMargin = 0f,
        bool wordWrap = true
    )
    {
        rect.xMin += leftMargin;
        using var _ = GUIScope.Multiple(null, gameFont, color ?? Color.white, wordWrap, textAnchor);
        Widgets.Label(rect, label);
    }

    [SinceVersion(0, 5, 0)]
    public static void Label(
        Rect rect,
        string label,
        string? tooltip,
        TextAnchor textAnchor = TextAnchor.UpperLeft,
        GameFont gameFont = GameFont.Small,
        Color? color = null,
        float leftMargin = 0f,
        bool wordWrap = true
    )
    {
        if (!tooltip.NullOrEmpty())
        {
            TooltipHandler.TipRegion(rect, tooltip);
        }

        Label(rect, label, textAnchor, gameFont, color, leftMargin, wordWrap);
    }

    /// <summary>
    /// Draws <paramref name="label"/> with a 1px outline in <paramref name="outlineColor"/>, so it
    /// stays legible over a busy background such as a progress bar. The outline is made by drawing
    /// the label eight more times, once per neighbouring pixel, before the label itself, so it
    /// costs nine label draws; use it sparingly.
    /// </summary>
    [SinceVersion(0, 27, 0)]
    public static void LabelOutline(
        Rect rect,
        string label,
        string? tooltip,
        TextAnchor textAnchor,
        GameFont gameFont,
        Color textColor,
        Color outlineColor,
        float leftMargin = 0f,
        bool wordWrap = true
    )
    {
        if (!tooltip.NullOrEmpty())
        {
            TooltipHandler.TipRegion(rect, tooltip);
        }

        rect.xMin += leftMargin;
        using var _ = GUIScope.Multiple(null, gameFont, outlineColor, wordWrap, textAnchor);
        for (var xOffset = -1; xOffset <= 1; xOffset++)
        {
            for (var yOffset = -1; yOffset <= 1; yOffset++)
            {
                if (xOffset == 0 && yOffset == 0)
                {
                    continue;
                }
                Rect offsetRect = new(rect) { x = rect.x + xOffset, y = rect.y + yOffset };
                Widgets.Label(offsetRect, label);
            }
        }

        GUI.color = textColor;
        Widgets.Label(rect, label);
    }

    [SinceVersion(0, 5, 0)]
    public static void Label(
        ref Vector2 position,
        float width,
        float height,
        string label,
        TextAnchor textAnchor = TextAnchor.UpperLeft,
        GameFont gameFont = GameFont.Small,
        Color? color = null,
        float leftMmargin = 0f,
        bool wrap = true
    )
    {
        var labelRect = new Rect(position.x, position.y, width, height);
        position.y += height;
        Label(labelRect, label, textAnchor, gameFont, color, leftMmargin, wrap);
    }

    /// <summary>
    /// Divides <paramref name="rect"/> into cells of equal width, one for each constant of
    /// <typeparamref name="TEnum"/>, and calls <paramref name="drawCell"/> for each from left to
    /// right, such as to draw a row of toggles of which one is on.
    /// </summary>
    /// <param name="rect">The rect of the whole row.</param>
    /// <param name="drawCell">
    /// Draws the cell of a value, and handles clicks on it. It gets the cell's rect and the value.
    /// Constants with the same value share one cell.
    /// </param>
    [SinceVersion(0, 38, 0)]
    public static void EnumRow<TEnum>(Rect rect, Action<Rect, TEnum> drawCell)
        where TEnum : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(drawCell);

        var values = EnumCycle<TEnum>.Values;
        var cellWidth = rect.width / values.Count;
        for (var i = 0; i < values.Count; i++)
        {
            drawCell(new Rect(rect.x + (i * cellWidth), rect.y, cellWidth, rect.height), values[i]);
        }
    }

    /// <summary>
    /// Returns the rects of a grid whose columns and rows have the given sizes, such as for a small
    /// table with a narrow column of labels. For equal cells that fill a rect, use
    /// <see cref="Extensions.RectExtensions.DivideIntoGrid"/>.
    /// </summary>
    /// <param name="pos">The top left corner of the grid.</param>
    /// <param name="widths">The width of each column, from left to right.</param>
    /// <param name="heights">The height of each row, from top to bottom.</param>
    /// <param name="columnGap">The space between two columns, in addition to their widths.</param>
    /// <param name="rowGap">The space between two rows, in addition to their heights.</param>
    /// <returns>The rects of the cells, as <c>[row, column]</c>.</returns>
#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional
    [SinceVersion(0, 40, 0)]
    public static Rect[,] BuildGridRects(
        Vector2 pos,
        float[] widths,
        float[] heights,
        float columnGap = 0f,
        float rowGap = 0f
    )
    {
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(heights);

        var rects = new Rect[heights.Length, widths.Length];
        var y = pos.y;
        for (var row = 0; row < heights.Length; row++)
        {
            var x = pos.x;
            for (var column = 0; column < widths.Length; column++)
            {
                rects[row, column] = new Rect(x, y, widths[column], heights[row]);
                x += widths[column] + columnGap;
            }
            y += heights[row] + rowGap;
        }
        return rects;
    }
#pragma warning restore CA1814 // Prefer jagged arrays over multidimensional

    /// <summary>
    /// Draws a label with a checkbox at the right end of <paramref name="rect"/>. The whole rect is
    /// highlighted under the mouse, shows the tooltip and can be clicked, which plays the sound of
    /// the game's checkboxes.
    /// </summary>
    /// <param name="rect">The rect of the whole toggle.</param>
    /// <param name="label">The label, centered vertically at the left end.</param>
    /// <param name="checkOn">Whether the toggle is on. A click changes it.</param>
    /// <param name="tooltip">The tooltip, or <see langword="null"/> for none.</param>
    /// <param name="checkboxSize">The width and height of the checkbox.</param>
    /// <param name="margin">
    /// The gap to the left of the label, between it and the checkbox, and to the right of the
    /// checkbox.
    /// </param>
    /// <param name="iconSpace">
    /// The width directly to the left of the checkbox that the label keeps clear, for icons that the
    /// caller draws there. Draw icons that can be clicked before the toggle, which otherwise takes
    /// the click.
    /// </param>
    /// <param name="gameFont">The font of the label.</param>
    /// <param name="wordWrap">Whether a label that is too long continues on the next line.</param>
    [SinceVersion(0, 38, 0)]
    public static void DrawToggle(
        Rect rect,
        string label,
        ref bool checkOn,
        TipSignal? tooltip = null,
        float checkboxSize = 24f,
        float margin = 6f,
        float iconSpace = 0f,
        GameFont gameFont = GameFont.Small,
        bool wordWrap = true
    )
    {
        if (
            DrawToggleAndGetClick(
                rect,
                label,
                checkOn ? MultiCheckboxState.On : MultiCheckboxState.Off,
                tooltip,
                checkboxSize,
                margin,
                iconSpace,
                gameFont,
                wordWrap
            )
        )
        {
            checkOn = !checkOn;
            PlayToggleSound(checkOn);
        }
    }

    /// <summary>
    /// Draws a toggle that can also be partly on, such as for a group of which only some are on. A
    /// click plays the sound of the game's checkboxes.
    /// </summary>
    /// <param name="rect">The rect of the whole toggle.</param>
    /// <param name="label">The label, centered vertically at the left end.</param>
    /// <param name="state">Whether the toggle is on, off or partly on.</param>
    /// <param name="setOn">
    /// Called when the toggle is clicked, with whether to turn it on. That is
    /// <see langword="false"/> if it is on, and <see langword="true"/> if it is off or partly on.
    /// </param>
    /// <param name="tooltip">The tooltip, or <see langword="null"/> for none.</param>
    /// <param name="checkboxSize">The width and height of the checkbox.</param>
    /// <param name="margin">
    /// The gap to the left of the label, between it and the checkbox, and to the right of the
    /// checkbox.
    /// </param>
    /// <param name="iconSpace">
    /// The width directly to the left of the checkbox that the label keeps clear, for icons that the
    /// caller draws there. Draw icons that can be clicked before the toggle, which otherwise takes
    /// the click.
    /// </param>
    /// <param name="gameFont">The font of the label.</param>
    /// <param name="wordWrap">Whether a label that is too long continues on the next line.</param>
    [SinceVersion(0, 38, 0)]
    public static void DrawToggle(
        Rect rect,
        string label,
        MultiCheckboxState state,
        Action<bool> setOn,
        TipSignal? tooltip = null,
        float checkboxSize = 24f,
        float margin = 6f,
        float iconSpace = 0f,
        GameFont gameFont = GameFont.Small,
        bool wordWrap = true
    )
    {
        ArgumentNullException.ThrowIfNull(setOn);

        if (
            DrawToggleAndGetClick(
                rect,
                label,
                state,
                tooltip,
                checkboxSize,
                margin,
                iconSpace,
                gameFont,
                wordWrap
            )
        )
        {
            var on = state != MultiCheckboxState.On;
            setOn(on);
            PlayToggleSound(on);
        }
    }

    /// <summary>Plays the sound of a toggle that was turned on or off.</summary>
    internal static void PlayToggleSound(bool on) =>
        (on ? SoundDefOf.Checkbox_TurnedOn : SoundDefOf.Checkbox_TurnedOff).PlayOneShotOnCamera();

    /// <summary>Draws a toggle, and returns whether it was clicked.</summary>
    private static bool DrawToggleAndGetClick(
        Rect rect,
        string label,
        MultiCheckboxState state,
        TipSignal? tooltip,
        float checkboxSize,
        float margin,
        float iconSpace,
        GameFont gameFont,
        bool wordWrap
    )
    {
        var checkboxRect = new Rect(
            rect.xMax - margin - checkboxSize,
            rect.y + ((rect.height - checkboxSize) / 2f),
            checkboxSize,
            checkboxSize
        );
        var labelX = rect.x + margin;
        var labelRect = new Rect(
            labelX,
            rect.y,
            Math.Max(checkboxRect.x - iconSpace - margin - labelX, 0f),
            rect.height
        );

        Label(labelRect, label, TextAnchor.MiddleLeft, gameFont, wordWrap: wordWrap);
        if (tooltip.HasValue)
        {
            TooltipHandler.TipRegion(rect, tooltip.Value);
        }
        GUI.DrawTexture(
            checkboxRect,
            state switch
            {
                MultiCheckboxState.On => Widgets.CheckboxOnTex,
                MultiCheckboxState.Off => Widgets.CheckboxOffTex,
                MultiCheckboxState.Partial or _ => Widgets.CheckboxPartialTex,
            }
        );
        Widgets.DrawHighlightIfMouseover(rect);
        return Widgets.ButtonInvisible(rect);
    }
}

#if v1_3
[SinceVersion(0, 3, 0)]
public static class ListingStandardBackwardsCompatible
{
    [SinceVersion(0, 3, 0)]
    public static float SliderLabeled(
        this Listing_Standard listing,
        string label,
        float val,
        float min,
        float max,
        float labelPct = 0.5f,
        string? tooltip = null
    )
    {
        ArgumentNullException.ThrowIfNull(listing);

        var rect = listing.GetRect(30f);
        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(rect.LeftPart(labelPct), label);
        if (tooltip != null)
        {
            TooltipHandler.TipRegion(rect.LeftPart(labelPct), tooltip);
        }
        Text.Anchor = TextAnchor.UpperLeft;
        var result = Widgets.HorizontalSlider(
            rect.RightPart(1f - labelPct),
            val,
            min,
            max,
            middleAlignment: true
        );
        listing.Gap(listing.verticalSpacing);
        return result;
    }
}
#endif
