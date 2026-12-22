// GraphRendererTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class GraphRendererTests
{
    [Test]
    public static void ValidateTargetDataLengthAllowsNullTargetData()
    {
        int[][] data =
        [
            [1, 2],
            [3, 4],
        ];

        GraphRenderer.ValidateTargetDataLength(data, null);
    }

    [Test]
    public static void ValidateTargetDataLengthAllowsMatchingLengths()
    {
        int[][] data =
        [
            [1, 2],
            [3, 4],
        ];
        int[]?[] targetData =
        [
            [1, 2],
            null,
        ];

        GraphRenderer.ValidateTargetDataLength(data, targetData);
    }

    // Regression guard for commit 20d259d: the length check used to be gated behind
    // DrawTargetLine, so a mismatched targetData length went unvalidated whenever
    // DrawTargetLine was false, only to blow up later when the data was consumed.
    [Test]
    public static void ValidateTargetDataLengthThrowsOnMismatchRegardlessOfDrawTargetLine()
    {
        int[][] data =
        [
            [1, 2],
            [3, 4],
        ];
        int[]?[] targetData =
        [
            [1, 2],
        ];

        _ = Expect.Throws<Exception>(() =>
            GraphRenderer.ValidateTargetDataLength(data, targetData)
        );
    }

    // Regression guard for commit 20d259d: widthUnit used to divide by (entries - 1) with no
    // floor, so a single-entry graph divided by zero.
    [Test]
    public static void ComputeWidthUnitDoesNotDivideByZeroForSingleEntry()
    {
        var result = GraphRenderer.ComputeWidthUnit(100f, 1);

        Expect.AreEqual(100f, result);
    }

    [Test]
    public static void ComputeWidthUnitDividesEvenlyAcrossEntries()
    {
        var result = GraphRenderer.ComputeWidthUnit(100f, 5);

        Expect.AreEqual(25f, result);
    }

    // Regression guard for commit 20d259d: the mouse-over closest-series search used to filter
    // shownData down to only the series that had an entry at unitXPosition before indexing back
    // into it by position, which shifted indices whenever an earlier series was shorter than the
    // one actually closest to the cursor, misattributing the tooltip to the wrong series.
    [Test]
    public static void FindClosestSeriesAttributesCorrectSeriesWhenEarlierSeriesHasFewerEntries()
    {
        int[][] shownData =
        [
            [10, 10],
            [10, 10, 10, 10],
        ];
        int[]?[] shownTargetData = [null, null];

        var (seriesIndex, isTarget) = GraphRenderer.FindClosestSeries(
            shownData,
            shownTargetData,
            unitXPosition: 3,
            unitYPosition: 10,
            drawTargetLine: false
        );

        Expect.AreEqual(1, seriesIndex);
        Expect.IsFalse(isTarget);
    }

    [Test]
    public static void FindClosestSeriesPrefersValueOverTargetOnTie()
    {
        int[][] shownData =
        [
            [5],
        ];
        int[]?[] shownTargetData =
        [
            [5],
        ];

        var (seriesIndex, isTarget) = GraphRenderer.FindClosestSeries(
            shownData,
            shownTargetData,
            unitXPosition: 0,
            unitYPosition: 5,
            drawTargetLine: true
        );

        Expect.AreEqual(0, seriesIndex);
        Expect.IsFalse(isTarget);
    }

    [Test]
    public static void FindClosestSeriesPicksTargetWhenStrictlyCloserThanValue()
    {
        int[][] shownData =
        [
            [0],
        ];
        int[]?[] shownTargetData =
        [
            [10],
        ];

        var (seriesIndex, isTarget) = GraphRenderer.FindClosestSeries(
            shownData,
            shownTargetData,
            unitXPosition: 0,
            unitYPosition: 9,
            drawTargetLine: true
        );

        Expect.AreEqual(0, seriesIndex);
        Expect.IsTrue(isTarget);
    }

    [Test]
    public static void FindClosestSeriesIgnoresTargetWhenDrawTargetLineIsFalse()
    {
        int[][] shownData =
        [
            [0],
        ];
        int[]?[] shownTargetData =
        [
            [10],
        ];

        var (seriesIndex, isTarget) = GraphRenderer.FindClosestSeries(
            shownData,
            shownTargetData,
            unitXPosition: 0,
            unitYPosition: 9,
            drawTargetLine: false
        );

        Expect.AreEqual(0, seriesIndex);
        Expect.IsFalse(isTarget);
    }

    // Lines are only visible when drawn on repaint, and there is one per entry of every series.
    [Test]
    public static IEnumerator PlotLinesAreOnlyDrawnOnRepaint()
    {
        _plotLines.Clear();
        _batchEvents.Clear();
        _windowEvents.Clear();
        var renderer = new GraphRenderer([new GraphSeries { Label = "Series" }]);
        var window = new GraphWindow(rect =>
        {
            _ = _windowEvents.Add(Event.current.type);
            renderer.DrawGraph(
                rect,
                [
                    [1, 5, 2, 8],
                ],
                [
                    [4, 4, 4, 4],
                ]
            );
        });
        using (
            new ScopedMethodHook(
                AccessTools.Method(
                    typeof(Widgets),
                    nameof(Widgets.DrawLine),
                    [typeof(Vector2), typeof(Vector2), typeof(Color), typeof(float)]
                ),
                prefix: new HarmonyMethod(typeof(GraphRendererTests), nameof(RecordLine))
            )
        )
        using (
            new ScopedMethodHook(
                AccessTools.Method(typeof(GraphRenderer), nameof(GraphRenderer.DrawLines)),
                prefix: new HarmonyMethod(typeof(GraphRendererTests), nameof(RecordBatchEvent))
            )
        )
        {
            Find.WindowStack.Add(window);
            try
            {
                for (var frame = 0; frame < 300 && !HasSeenLayoutAndRepaint(); frame++)
                {
                    yield return null;
                }
            }
            finally
            {
                _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
            }
        }

        Expect.IsTrue(HasSeenLayoutAndRepaint(), "The window went through layout and repaint");
        Expect.AreEqual(1, _plotLines.Count, "Event types lines were drawn on");
        Expect.IsTrue(_plotLines.Contains(EventType.Repaint));
        Expect.AreEqual(1, _batchEvents.Count, "Event types series were drawn on");
        Expect.IsTrue(_batchEvents.Contains(EventType.Repaint));
    }

    // One Widgets.DrawLine call per pair of entries makes graphs with many changing series slow.
    [Test]
    public static IEnumerator ChangingSeriesAreDrawnInOneBatchWithoutDrawLineCalls()
    {
        int[] changing = [.. Enumerable.Range(0, 100).Select(i => i % 2 == 0 ? 1_000_000 : -1)];
        _plotLines.Clear();
        using (
            new ScopedMethodHook(
                AccessTools.Method(
                    typeof(Widgets),
                    nameof(Widgets.DrawLine),
                    [typeof(Vector2), typeof(Vector2), typeof(Color), typeof(float)]
                ),
                prefix: new HarmonyMethod(typeof(GraphRendererTests), nameof(RecordSeriesLine))
            )
        )
        {
            var record = RecordGraphLines(
                [
                    new() { Label = "Red", Color = Color.red },
                    new() { Label = "Green", Color = Color.green },
                ],
                [changing, changing],
                (lines, _) =>
                {
                    Expect.AreEqual(2 * 99, lines.Count, "Lines drawn");
                    Expect.IsTrue(
                        lines.Take(99).All(l => l.Color == Color.red),
                        "The first series has its own color"
                    );
                    Expect.IsTrue(
                        lines.Skip(99).All(l => l.Color == Color.green),
                        "The second series has its own color"
                    );
                }
            );
            while (record.MoveNext())
            {
                yield return record.Current;
            }
        }

        Expect.AreEqual(1, _recordedBatches, "Batches drawn");
        Expect.AreEqual(0, _plotLines.Count, "Event types Widgets.DrawLine was called on");
    }

    [Test]
    public static IEnumerator EqualNeighbouringValuesAreDrawnAsOneLine() =>
        RecordSeriesLines(
            [5, 5, 5, 5, 5],
            (lines, plotWidth) =>
            {
                Expect.AreEqual(1, lines.Count, "Lines drawn");
                Expect.AreEqual(0f, lines[0].Start.x);
                Expect.AreEqual(Mathf.Round(plotWidth), lines[0].End.x);
                Expect.AreEqual(lines[0].Start.y, lines[0].End.y);
            }
        );

    [Test]
    public static IEnumerator ValuesOnTheSamePixelRowAreDrawnAsOneLine() =>
        RecordSeriesLines(
            [1_000_000, 1_000_001, 1_000_002, 1_000_003],
            (lines, _) => Expect.AreEqual(1, lines.Count, "Lines drawn")
        );

    [Test]
    public static IEnumerator RunsOfEqualValuesStayConnectedToTheirNeighbours() =>
        RecordSeriesLines(
            [1, 1, 1, 8, 8, 8, 2],
            (lines, _) =>
            {
                Expect.AreEqual(4, lines.Count, "Lines drawn");
                for (var i = 1; i < lines.Count; i++)
                {
                    Expect.IsTrue(
                        lines[i].Start == lines[i - 1].End,
                        $"Line {i} starts where line {i - 1} ends"
                    );
                }
            }
        );

    [Test]
    public static IEnumerator ChangingValuesGetOneLineEach() =>
        RecordSeriesLines(
            [1, 5, 2, 8],
            (lines, _) => Expect.AreEqual(3, lines.Count, "Lines drawn")
        );

    [Test]
    public static IEnumerator LinesEntirelyBelowThePlotAreNotDrawn() =>
        RecordSeriesLines(
            [5, -5, -10, -20, 5],
            (lines, _) =>
            {
                Expect.AreEqual(2, lines.Count, "Lines drawn");
                Expect.IsTrue(
                    lines[0].Start.y < lines[0].End.y,
                    "The line leaving the plot is drawn"
                );
                Expect.IsTrue(
                    lines[1].Start.y > lines[1].End.y,
                    "The line entering the plot is drawn"
                );
                Expect.IsTrue(
                    lines[1].Start.y > lines[0].End.y,
                    "The line entering the plot starts at the last value outside it"
                );
            }
        );

    [Test]
    public static IEnumerator LinesAlongTheBottomOfThePlotAreDrawn() =>
        RecordSeriesLines([0, 0, 0], (lines, _) => Expect.AreEqual(1, lines.Count, "Lines drawn"));

    private static IEnumerator RecordSeriesLines(
        int[] data,
        Action<List<(Vector2 Start, Vector2 End, Color Color)>, float> verify
    ) => RecordGraphLines([new GraphSeries { Label = "Series" }], [data], verify);

    /// <summary>
    /// Draws a graph in a window and passes <paramref name="verify"/> the lines of a single
    /// repaint and the width of the plot.
    /// </summary>
    private static IEnumerator RecordGraphLines(
        GraphSeries[] series,
        int[][] data,
        Action<List<(Vector2 Start, Vector2 End, Color Color)>, float> verify
    )
    {
        List<(Vector2 Start, Vector2 End, Color Color)>? lines = null;
        var plotWidth = 0f;
        var renderer = new GraphRenderer(series)
        {
            DrawTargetLine = false,
            DrawInlineLegend = false,
            Interactive = false,
        };
        var window = new GraphWindow(rect =>
        {
            if (lines != null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            _recordedLines = [];
            _recordedBatches = 0;
            try
            {
                renderer.DrawGraph(rect, data, null);
                lines = _recordedLines;
                // The first draw has no axis label width yet, so only the spacing is taken off.
                plotWidth = rect.width - (3 * 6f);
            }
            finally
            {
                _recordedLines = null;
            }
        });
        using (
            new ScopedMethodHook(
                AccessTools.Method(typeof(GraphRenderer), nameof(GraphRenderer.DrawLines)),
                prefix: new HarmonyMethod(typeof(GraphRendererTests), nameof(RecordBatch))
            )
        )
        {
            Find.WindowStack.Add(window);
            try
            {
                for (var frame = 0; frame < 300 && lines == null; frame++)
                {
                    yield return null;
                }
            }
            finally
            {
                _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
            }
        }

        Expect.IsTrue(lines != null, "The graph was drawn on repaint");
        verify(lines!, plotWidth);
    }

    private static List<(Vector2 Start, Vector2 End, Color Color)>? _recordedLines;

    private static int _recordedBatches;

    private static void RecordBatch(List<(Vector2 Start, Vector2 End, Color Color)> lines)
    {
        if (_recordedLines != null)
        {
            _recordedLines.AddRange(lines);
            _recordedBatches++;
        }
    }

    private static readonly HashSet<EventType> _plotLines = [];
    private static readonly HashSet<EventType> _batchEvents = [];
    private static readonly HashSet<EventType> _windowEvents = [];

    private static bool HasSeenLayoutAndRepaint() =>
        _windowEvents.Contains(EventType.Layout) && _windowEvents.Contains(EventType.Repaint);

    private static void RecordLine() => _ = _plotLines.Add(Event.current.type);

    private static void RecordBatchEvent() => _ = _batchEvents.Add(Event.current.type);

    private static void RecordSeriesLine()
    {
        if (_recordedLines != null)
        {
            RecordLine();
        }
    }

    private sealed class GraphWindow(Action<Rect> draw) : Window
    {
        public override void DoWindowContents(Rect inRect) => draw(inRect);
    }
}
