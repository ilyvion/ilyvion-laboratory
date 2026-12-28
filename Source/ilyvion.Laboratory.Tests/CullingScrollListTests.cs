// CullingScrollListTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class CullingScrollListTests
{
    private const float ContentHeight = 1000f;

    // Rows at 0, 50, 80, 200 and 210, the last of which ends at 300.
    private static readonly float[] _heights = [50f, 30f, 120f, 10f, 90f];

    /// <summary>
    /// Draws all rows in a viewport 60 high, and returns the rows drawn, the rects returned and
    /// where the list ended.
    /// </summary>
    private static (List<int> Drawn, List<Rect?> Rects, float End) DrawList(
        float scrollY,
        Dictionary<int, float> rowHeights,
        float[] heights
    )
    {
        List<int> drawn = [];
        List<Rect?> rects = [];
        var status = new ScrollViewStatus { Height = ContentHeight };
        status.Position.y = scrollY;
        using var scrollView = GUIScope.ScrollView(new Rect(0f, 0f, 116f, 60f), status);
        var cur = Vector2.zero;
        for (var i = 0; i < heights.Length; i++)
        {
            rects.Add(
                CullingScrollList.DrawRow(
                    scrollView,
                    ref cur,
                    rowHeights,
                    i,
                    heights[i],
                    (height, ref position, width) =>
                    {
                        Expect.AreEqual(100f, width, "Width beside the scroll bar");
                        drawn.Add(rects.Count);
                        position.y += height;
                    }
                )
            );
        }
        scrollView.Height = ContentHeight;
        return (drawn, rects, cur.y);
    }

    [Test]
    public static IEnumerator RowsWithoutAKnownHeightAreDrawnEvenOffScreen() =>
        DrawingWindow.RunOnce(() =>
        {
            Dictionary<int, float> rowHeights = [];

            var (drawn, _, end) = DrawList(0f, rowHeights, _heights);

            Expect.IsTrue(drawn.SequenceEqual([0, 1, 2, 3, 4]), "All rows are drawn");
            Expect.AreEqual(300f, end, "End of the list");
            for (var i = 0; i < _heights.Length; i++)
            {
                Expect.AreEqual(_heights[i], rowHeights[i], $"Height of row {i}");
            }
        });

    [Test]
    public static IEnumerator OffScreenRowsAreSkippedButKeepTheirRoom() =>
        DrawingWindow.RunOnce(() =>
        {
            Dictionary<int, float> rowHeights = [];
            _ = DrawList(0f, rowHeights, _heights);

            // Shows 85 to 145, which only the third row is in.
            var (drawn, rects, end) = DrawList(85f, rowHeights, _heights);

            Expect.IsTrue(drawn.SequenceEqual([2]), $"Rows drawn: {string.Join(", ", drawn)}");
            Expect.AreEqual(300f, end, "End of the list");
            Expect.IsTrue(
                rects.SequenceEqual([null, null, new Rect(0f, 80f, 100f, 120f), null, null]),
                $"Only the drawn row has a rect: {string.Join("; ", rects)}"
            );
        });

    [Test]
    public static IEnumerator AVisibleRowThatChangesItsHeightIsMeasuredAgain() =>
        DrawingWindow.RunOnce(() =>
        {
            Dictionary<int, float> rowHeights = [];
            _ = DrawList(0f, rowHeights, _heights);

            var (_, rects, end) = DrawList(0f, rowHeights, [70f, .. _heights.Skip(1)]);

            Expect.AreEqual(70f, rowHeights[0]);
            Expect.AreEqual(new Rect(0f, 0f, 100f, 70f), rects[0]);
            Expect.AreEqual(320f, end, "End of the list");
        });
}
