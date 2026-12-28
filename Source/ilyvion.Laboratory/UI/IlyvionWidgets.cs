// Parts of the code:
// Copyright Karel Kroeze, 2017-2020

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
