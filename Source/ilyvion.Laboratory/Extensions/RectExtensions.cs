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
}
