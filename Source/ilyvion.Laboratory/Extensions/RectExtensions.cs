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

    /// <summary>
    /// Divides <paramref name="rect"/> into a grid of cells of equal size, which fill it apart from
    /// the gaps between them. For columns and rows of different sizes, use
    /// <see cref="UI.IlyvionWidgets.BuildGridRects"/>.
    /// </summary>
    /// <param name="rect">The rect to divide.</param>
    /// <param name="columns">The number of columns.</param>
    /// <param name="rows">The number of rows.</param>
    /// <param name="columnGap">The space between two columns.</param>
    /// <param name="rowGap">The space between two rows.</param>
    /// <returns>
    /// The rects of the cells, as <c>[row, column]</c>. If the gaps leave no room for the cells,
    /// these have no width or height, and the grid is larger than <paramref name="rect"/>.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="columns"/> or <paramref name="rows"/> is less than 1.
    /// </exception>
#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional
    [SinceVersion(0, 40, 0)]
    public static Rect[,] DivideIntoGrid(
        this Rect rect,
        int columns,
        int rows,
        float columnGap = 0f,
        float rowGap = 0f
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);

        var width = Mathf.Max(0f, (rect.width - ((columns - 1) * columnGap)) / columns);
        var height = Mathf.Max(0f, (rect.height - ((rows - 1) * rowGap)) / rows);
        var cells = new Rect[rows, columns];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                cells[row, column] = new Rect(
                    rect.x + (column * (width + columnGap)),
                    rect.y + (row * (height + rowGap)),
                    width,
                    height
                );
            }
        }
        return cells;
    }
#pragma warning restore CA1814 // Prefer jagged arrays over multidimensional

    private static float LimitToSize(float amount, float size) =>
        Mathf.Clamp(amount, 0f, Mathf.Max(0f, size));
}
