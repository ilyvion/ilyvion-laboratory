// FillableBar.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UI;

/// <summary>The direction in which a <see cref="FillableBar"/> fills up.</summary>
[SinceVersion(0, 38, 0)]
public enum BarDirection
{
    /// <summary>The fill starts at the left edge.</summary>
    [SinceVersion(0, 38, 0)]
    LeftToRight,

    /// <summary>The fill starts at the right edge.</summary>
    [SinceVersion(0, 38, 0)]
    RightToLeft,

    /// <summary>The fill starts at the bottom edge.</summary>
    [SinceVersion(0, 38, 0)]
    BottomToTop,

    /// <summary>The fill starts at the top edge.</summary>
    [SinceVersion(0, 38, 0)]
    TopToBottom,
}

/// <summary>What is drawn around a <see cref="FillableBar"/>.</summary>
[SinceVersion(0, 38, 0)]
public enum BarFrame
{
    /// <summary>Nothing; the bar uses its whole rect.</summary>
    [SinceVersion(0, 38, 0)]
    None,

    /// <summary>
    /// A grey line 1 wide, with a gap of 1 outside it. The bar is 2 smaller on each side.
    /// </summary>
    [SinceVersion(0, 38, 0)]
    Outline,

    /// <summary>
    /// A black border 3 wide, like that of the game's own bars. The bar is 3 smaller on each side,
    /// and black where nothing else is drawn.
    /// </summary>
    [SinceVersion(0, 38, 0)]
    Border,
}

/// <summary>
/// A bar that shows a value between zero and <see cref="Max"/>, with any number of marks.
/// </summary>
/// <example>
/// A bar that shows how close a stock is to its target:
/// <code>
/// var bar = new FillableBar(rect, FillableBar.MaxForTarget(target, stock));
/// bar.Draw(stock, fillTexture);
/// bar.DrawMark(target);
/// </code>
/// </example>
[SinceVersion(0, 38, 0)]
public readonly record struct FillableBar
{
    /// <param name="rect">The rect of the whole bar, including its frame.</param>
    /// <param name="max">The value at which the bar is full.</param>
    /// <param name="direction">The direction in which the bar fills up.</param>
    /// <param name="frame">What to draw around the bar.</param>
    [SinceVersion(0, 38, 0)]
    public FillableBar(
        Rect rect,
        float max = 1f,
        BarDirection direction = BarDirection.LeftToRight,
        BarFrame frame = BarFrame.Outline
    )
    {
        OuterRect = rect;
        Max = max;
        Direction = direction;
        Frame = frame;

        var margin = frame switch
        {
            BarFrame.Outline => 2f,
            BarFrame.Border => 3f,
            BarFrame.None or _ => 0f,
        };
        InnerRect = new Rect(
            rect.x + margin,
            rect.y + margin,
            Math.Max(rect.width - (margin * 2f), 0f),
            Math.Max(rect.height - (margin * 2f), 0f)
        );
    }

    /// <summary>The rect of the whole bar, including its frame.</summary>
    [SinceVersion(0, 38, 0)]
    public Rect OuterRect { get; }

    /// <summary>The rect inside the frame, which a full bar fills.</summary>
    [SinceVersion(0, 38, 0)]
    public Rect InnerRect { get; }

    /// <summary>The value at which the bar is full.</summary>
    [SinceVersion(0, 38, 0)]
    public float Max { get; }

    /// <summary>The direction in which the bar fills up.</summary>
    [SinceVersion(0, 38, 0)]
    public BarDirection Direction { get; }

    /// <summary>What is drawn around the bar.</summary>
    [SinceVersion(0, 38, 0)]
    public BarFrame Frame { get; }

    /// <summary>
    /// The <see cref="Max"/> for a bar that shows a number of things and a target for it. The bar
    /// reaches past the target by a fifth, rounded down to a whole number, but by at least 1, so
    /// that a mark at the target isn't at the very end. It always has room for
    /// <paramref name="value"/>.
    /// </summary>
    /// <param name="target">The target, or the highest one if there are several.</param>
    /// <param name="value">
    /// The highest value that the bar shows, including what is expected to be added.
    /// </param>
    [SinceVersion(0, 38, 0)]
    public static float MaxForTarget(float target, float value) =>
        Math.Max(Math.Max((float)Math.Floor(target * 1.2f), target + 1f), value);

    /// <summary>
    /// The part of <see cref="InnerRect"/> that is filled at <paramref name="value"/>. Values below
    /// zero count as zero, and values above <see cref="Max"/> as <see cref="Max"/>.
    /// </summary>
    [SinceVersion(0, 38, 0)]
    public Rect FillRect(float value)
    {
        var fraction = Max > 0f ? Mathf.Clamp01(value / Max) : 0f;
        var rect = InnerRect;
        switch (Direction)
        {
            case BarDirection.RightToLeft:
                rect.xMin = rect.xMax - (rect.width * fraction);
                break;
            case BarDirection.BottomToTop:
                rect.yMin = rect.yMax - (rect.height * fraction);
                break;
            case BarDirection.TopToBottom:
                rect.height *= fraction;
                break;
            case BarDirection.LeftToRight:
            default:
                rect.width *= fraction;
                break;
        }
        return rect;
    }

    /// <summary>Draws the frame, the background and the fill, but no marks.</summary>
    /// <param name="value">The value that the bar shows.</param>
    /// <param name="fillTexture">The texture of the filled part.</param>
    /// <param name="backgroundTexture">
    /// The texture behind the fill, or <see langword="null"/> to draw none.
    /// </param>
    /// <param name="expected">
    /// What is expected to be added to <paramref name="value"/>, shown as a second segment past the
    /// fill. Nothing is shown for zero or less.
    /// </param>
    /// <param name="expectedTexture">
    /// The texture of that segment, or <see langword="null"/> to not draw it. It is also drawn
    /// behind the fill.
    /// </param>
    [SinceVersion(0, 38, 0)]
    public void Draw(
        float value,
        Texture2D fillTexture,
        Texture2D? backgroundTexture = null,
        float expected = 0f,
        Texture2D? expectedTexture = null
    )
    {
        if (Frame == BarFrame.Outline)
        {
            var gray = Color.gray;
            using var _ = GUIScope.Color(in gray);
            Widgets.DrawBox(OuterRect.ContractedBy(1f));
        }
        else if (Frame == BarFrame.Border)
        {
            GUI.DrawTexture(OuterRect, BaseContent.BlackTex);
        }

        if (backgroundTexture != null)
        {
            GUI.DrawTexture(InnerRect, backgroundTexture);
        }
        if (expected > 0f && expectedTexture != null)
        {
            GUI.DrawTexture(FillRect(value + expected), expectedTexture);
        }
        GUI.DrawTexture(FillRect(value), fillTexture);
    }

    /// <summary>
    /// Draws a line across the bar and its frame at <paramref name="value"/>, in the current
    /// <see cref="GUI.color"/>. Call it after <see cref="Draw"/>, once for each mark.
    /// </summary>
    [SinceVersion(0, 38, 0)]
    public void DrawMark(float value)
    {
        var fill = FillRect(value);
        if (Direction is BarDirection.BottomToTop or BarDirection.TopToBottom)
        {
            var y = Direction == BarDirection.BottomToTop ? fill.yMin : fill.yMax;
            Widgets.DrawLineHorizontal(OuterRect.xMin, y, OuterRect.width);
        }
        else
        {
            var x = Direction == BarDirection.RightToLeft ? fill.xMin : fill.xMax;
            Widgets.DrawLineVertical(x, OuterRect.yMin, OuterRect.height);
        }
    }
}
