// RectExtensions.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

// Parts of the code:
// Copyright Karel Kroeze, 2020-2020

namespace ilyvion.Laboratory.Extensions;

[SinceVersion(0, 3, 0)]
public static class RectExtensions
{
    [SinceVersion(0, 3, 0)]
    public static Rect CenteredIn(this Rect inner, Rect outer, float x = 0f, float y = 0f)
    {
        inner = inner.CenteredOnXIn(outer).CenteredOnYIn(outer);
        inner.x += x;
        inner.y += y;
        return inner;
    }

    [SinceVersion(0, 3, 0)]
    public static Rect RoundToInt(this Rect rect) =>
        new(
            Mathf.RoundToInt(rect.xMin),
            Mathf.RoundToInt(rect.yMin),
            Mathf.RoundToInt(rect.width),
            Mathf.RoundToInt(rect.height)
        );

    [SinceVersion(0, 3, 0)]
    public static Rect TrimLeft(this Rect rect, float amount)
    {
        rect = new(rect);
        rect.xMin += amount;
        return rect;
    }

    [SinceVersion(0, 3, 0)]
    public static Rect TrimRight(this Rect rect, float amount)
    {
        rect = new(rect);
        rect.width -= amount;
        return rect;
    }

    /// <summary>
    /// Cuts a slice off the top of <paramref name="rect"/> and returns it.
    /// <paramref name="rect"/> keeps the rest.
    /// </summary>
    /// <param name="rect">The rect to cut the slice off.</param>
    /// <param name="height">
    /// The height of the slice. It is limited to what <paramref name="rect"/> has left.
    /// </param>
    [SinceVersion(0, 37, 0)]
    public static Rect TakeTopPart(this ref Rect rect, float height)
    {
        height = LimitToSize(height, rect.height);
        var part = new Rect(rect.x, rect.y, rect.width, height);
        rect = new(rect.x, rect.y + height, rect.width, rect.height - height);
        return part;
    }

    /// <summary>
    /// Cuts a slice off the bottom of <paramref name="rect"/> and returns it.
    /// <paramref name="rect"/> keeps the rest.
    /// </summary>
    /// <param name="rect">The rect to cut the slice off.</param>
    /// <param name="height">
    /// The height of the slice. It is limited to what <paramref name="rect"/> has left.
    /// </param>
    [SinceVersion(0, 37, 0)]
    public static Rect TakeBottomPart(this ref Rect rect, float height)
    {
        height = LimitToSize(height, rect.height);
        rect.height -= height;
        return new(rect.x, rect.y + rect.height, rect.width, height);
    }

    /// <summary>
    /// Cuts a slice off the left of <paramref name="rect"/> and returns it.
    /// <paramref name="rect"/> keeps the rest.
    /// </summary>
    /// <param name="rect">The rect to cut the slice off.</param>
    /// <param name="width">
    /// The width of the slice. It is limited to what <paramref name="rect"/> has left.
    /// </param>
    [SinceVersion(0, 37, 0)]
    public static Rect TakeLeftPart(this ref Rect rect, float width)
    {
        width = LimitToSize(width, rect.width);
        var part = new Rect(rect.x, rect.y, width, rect.height);
        rect = new(rect.x + width, rect.y, rect.width - width, rect.height);
        return part;
    }

    /// <summary>
    /// Cuts a slice off the right of <paramref name="rect"/> and returns it.
    /// <paramref name="rect"/> keeps the rest.
    /// </summary>
    /// <param name="rect">The rect to cut the slice off.</param>
    /// <param name="width">
    /// The width of the slice. It is limited to what <paramref name="rect"/> has left.
    /// </param>
    [SinceVersion(0, 37, 0)]
    public static Rect TakeRightPart(this ref Rect rect, float width)
    {
        width = LimitToSize(width, rect.width);
        rect.width -= width;
        return new(rect.x + rect.width, rect.y, width, rect.height);
    }

    private static float LimitToSize(float amount, float size) =>
        Mathf.Clamp(amount, 0f, Mathf.Max(0f, size));
}
