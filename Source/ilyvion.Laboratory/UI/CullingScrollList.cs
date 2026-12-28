// CullingScrollList.cs
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UI;

/// <summary>
/// Draws the rows of a scrolling list whose rows differ in height, and skips those that are
/// off-screen. For rows of equal height, <see cref="ScrollViewScope.VisibleRange"/> is faster.
/// </summary>
/// <example>
/// <code>
/// using var scrollView = GUIScope.ScrollView(rect, _scrollViewStatus);
/// var cur = Vector2.zero;
/// foreach (var item in items)
/// {
///     var row = CullingScrollList.DrawRow(scrollView, ref cur, _rowHeights, item, item, DrawItem);
///     if (row is { } drawnRow)
///     {
///         Widgets.DrawHighlightIfMouseover(drawnRow);
///     }
/// }
/// scrollView.Height = cur.y;
/// </code>
/// </example>
[SinceVersion(0, 38, 0)]
public static class CullingScrollList
{
    /// <summary>
    /// Draws the content of a row at <paramref name="cur"/>, and moves it down by the row's height.
    /// </summary>
    /// <param name="item">The row's data.</param>
    /// <param name="cur">The top left corner of the row; its y must be the row's bottom afterwards.</param>
    /// <param name="width">The width of the row.</param>
#pragma warning disable CA1034 // A top-level RowDrawer could clash with other mods' types.
    [SinceVersion(0, 38, 0)]
    public delegate void RowDrawer<in T>(T item, ref Vector2 cur, float width);
#pragma warning restore CA1034

    /// <summary>
    /// Draws one row of a scroll view, or skips it if it is off-screen. Call it for every row of the
    /// list.
    /// </summary>
    /// <remarks>
    /// A row's height is only known once it has been drawn, so a row without a height in
    /// <paramref name="rowHeights"/> is always drawn. A row whose height changes while it is
    /// off-screen keeps its old height until it is drawn again; remove it from
    /// <paramref name="rowHeights"/> to have it measured.
    /// </remarks>
    /// <param name="scrollView">The scroll view that the row is in.</param>
    /// <param name="cur">
    /// The top left corner of the row, moved down by the row's height whether it is drawn or not.
    /// </param>
    /// <param name="rowHeights">
    /// The heights of the rows drawn so far. Keep it for as long as the list is shown.
    /// </param>
    /// <param name="key">The row's key in <paramref name="rowHeights"/>.</param>
    /// <param name="item">The row's data, passed to <paramref name="drawRow"/>.</param>
    /// <param name="drawRow">Draws the row. It gets the width of the scroll view's content.</param>
    /// <returns>
    /// The row's rect if it was drawn, such as to highlight it, or <see langword="null"/> if it was
    /// skipped.
    /// </returns>
    [SinceVersion(0, 38, 0)]
    public static Rect? DrawRow<T, TKey>(
        ScrollViewScope scrollView,
        ref Vector2 cur,
        Dictionary<TKey, float> rowHeights,
        TKey key,
        T item,
        RowDrawer<T> drawRow
    )
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(rowHeights);
        ArgumentNullException.ThrowIfNull(drawRow);

        if (
            rowHeights.TryGetValue(key, out var knownHeight)
            && scrollView.CanCull(knownHeight, cur.y)
        )
        {
            cur.y += knownHeight;
            return null;
        }

        var width = scrollView.ViewRect.width;
        var row = new Rect(cur.x, cur.y, width, 0f);
        drawRow(item, ref cur, width);
        row.height = cur.y - row.y;
        rowHeights[key] = row.height;
        return row;
    }
}
