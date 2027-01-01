// GraphRendererTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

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
        Expect.AreEqual(0, _plotLines.Count, "Event types Widgets.DrawLine was called on");
        Expect.AreEqual(1, _batchEvents.Count, "Event types lines were drawn on");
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

    // One Widgets.DrawLine call per dash makes wide graphs with several target lines slow.
    [Test]
    public static IEnumerator TargetLinesAreDrawnInOneBatchWithoutDrawLineCalls()
    {
        var series = new GraphSeries { Label = "Series", Color = Color.red };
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
            var record = RecordGraph(
                new([series, series]),
                (renderer, rect) =>
                {
                    renderer.DrawTargetLine = true;
                    renderer.DrawGraph(
                        rect,
                        [
                            [8, 8, 8],
                            [8, 8, 8],
                        ],
                        [
                            [4, 4, 4],
                            [6, 6, 6],
                        ]
                    );
                },
                (lines, plotWidth, _) =>
                {
                    var dashes = lines.Where(l => l.Color == series.MutedColor).ToList();
                    Expect.AreEqual(2, lines.Count - dashes.Count, "Data lines drawn");
                    Expect.GreaterThan(dashes.Count, 8, "Dashes drawn");
                    Expect.AreEqual(
                        2,
                        dashes.Select(d => d.Start.y).Distinct().Count(),
                        "Heights of the target lines"
                    );
                    Expect.All(dashes, d => d.Start.y == d.End.y);
                    Expect.All(dashes, d => d.Start.x >= 0f && d.End.x <= plotWidth);
                }
            );
            while (record.MoveNext())
            {
                yield return record.Current;
            }
        }

        Expect.AreEqual(2, _recordedBatches, "One batch of data lines and one of target lines");
        Expect.AreEqual(2.25f, _recordedExtent, "Extent of a target line of width 1.5");
        Expect.AreEqual(0, _plotLines.Count, "Event types Widgets.DrawLine was called on");
    }

    [Test]
    public static IEnumerator TargetStretchesOfEntriesNarrowerThanTwoPixelsAreAPixelLong() =>
        RecordAlternatingTarget(pixelsPerEntry: 1.6f);

    [Test]
    public static IEnumerator TargetStretchesOfEntriesNarrowerThanAPixelAreAPixelLong() =>
        RecordAlternatingTarget(pixelsPerEntry: 0.6f);

    /// <summary>
    /// Checks the lines of a target that changes on every entry. A line shorter than a pixel can
    /// fall between pixel centers, and then nothing is drawn.
    /// </summary>
    private static IEnumerator RecordAlternatingTarget(float pixelsPerEntry)
    {
        var series = new GraphSeries { Label = "Series", Color = Color.red };
        var entries = 0;
        return RecordGraph(
            new([series]),
            (renderer, rect) =>
            {
                entries = Mathf.CeilToInt(rect.width / pixelsPerEntry);
                renderer.DrawTargetLine = true;
                renderer.DrawGraph(
                    rect,
                    [
                        [.. Enumerable.Repeat(8, entries)],
                    ],
                    [
                        [.. Enumerable.Range(0, entries).Select(i => i % 2 == 0 ? 4 : 6)],
                    ]
                );
            },
            (lines, _, _) =>
            {
                var stretches = lines.Where(l => l.Color == series.MutedColor).ToList();
                Expect.AreEqual(entries - 1, stretches.Count, "Stretches drawn");
                // The tolerance is for the rounding of the coordinates.
                Expect.GreaterThan(
                    stretches.Min(s => s.End.x - s.Start.x),
                    0.999f,
                    "Length of the shortest stretch"
                );
            }
        );
    }

    [Test]
    public static void ReplacingSeriesKeepsShownSeriesTheSameLength()
    {
        var renderer = new GraphRenderer(NewSeries(2));
        renderer.ShownSeries[0] = false;

        renderer.Series = NewSeries(3);
        Expect.AreEqual("False,True,True", string.Join(",", renderer.ShownSeries));

        renderer.Series = NewSeries(1);
        Expect.AreEqual("False", string.Join(",", renderer.ShownSeries));
    }

    private static GraphSeries[] NewSeries(int count) =>
        [.. Enumerable.Range(0, count).Select(i => new GraphSeries { Label = $"{i}" })];

    [Test]
    public static void DefaultLabelsFollowTheLanguage()
    {
        var renderer = new GraphRenderer([]);
        var customized = new GraphRenderer([]) { NoDataLabel = "Nothing", LegendLabel = "Lines" };
        using var restorer = new StateRestorer();
        restorer.SetTranslation("ilyvion.Laboratory.Graph.NoData", "Translated no data");
        restorer.SetTranslation("ilyvion.Laboratory.Graph.Legend", "Translated legend");

        Expect.AreEqual("Translated no data", renderer.NoDataLabel);
        Expect.AreEqual("Translated legend", renderer.LegendLabel);
        Expect.AreEqual("Nothing", customized.NoDataLabel);
        Expect.AreEqual("Lines", customized.LegendLabel);
    }

    [Test]
    public static void RendererCreatedBeforeTheIndicatorIsLoadedUsesItAfterwards()
    {
        var graphDot = Resources.GraphDot;
        GraphRenderer renderer;
        using (var restorer = new StateRestorer())
        {
            restorer.Set(() => Resources.GraphDot, v => Resources.GraphDot = v, null!);
            renderer = new GraphRenderer([]);
        }

        Expect.IsTrue(graphDot != null, "The indicator is loaded");
        Expect.IsTrue(renderer.MouseOverIndicatorTexture == graphDot, "The indicator is used");
    }

    [Test]
    public static IEnumerator TooltipIsShownWithoutAnIndicatorTexture() =>
        RecordGraph(
            new([new GraphSeries { Label = "Series" }]),
            (renderer, _) =>
            {
                using var restorer = new StateRestorer();
                restorer.Set(() => Resources.GraphDot, v => Resources.GraphDot = v, null!);
                renderer.MouseOverIndicatorTexture = null!;
                var mapping = new GraphMapping(100f, WidthUnit: 50f, HeightUnit: 10f, Bottom: 0f);
                renderer.DoMouseOver(
                    new Rect(0f, 0f, 200f, 100f),
                    new Vector2(50f, mapping.Y(5)),
                    renderer.Series,
                    [
                        [1, 5, 2],
                    ],
                    [null],
                    mapping,
                    decimals: 0
                );
            },
            (_, _, labels) =>
                Expect.IsTrue(
                    labels.Any(l => l.StartsWith("Series: 5", StringComparison.Ordinal)),
                    "The tooltip is drawn"
                )
        );

#if v1_7_OR_GREATER
    // A graph is drawn for every GUI event, so arrays per series add up to a lot of garbage.
    [Test]
    public static IEnumerator DrawingMoreSeriesDoesNotAllocateMore()
    {
        var few = -1L;
        var many = -1L;
        return RecordGraph(
            new([]),
            (_, rect) =>
            {
                few = AllocatedBytesPerDraw(rect, 1);
                many = AllocatedBytesPerDraw(rect, 200);
            },
            (_, _, _) =>
            {
                Expect.GreaterThan(few, -1L, "Allocations were measured");
                Expect.LessThan(many - few, 1000L, "Extra bytes for 199 more series");
            }
        );
    }

    private static long AllocatedBytesPerDraw(Rect rect, int seriesCount)
    {
        var renderer = new GraphRenderer([
            .. Enumerable.Range(0, seriesCount).Select(_ => new GraphSeries { Label = "Series" }),
        ])
        {
            DrawTargetLine = true,
            DrawInlineLegend = false,
            Interactive = false,
        };
        // Single entries have no lines, so that recording them doesn't allocate either.
        int[][] data = [.. Enumerable.Repeat<int[]>([5], seriesCount)];

        // The first draws measure the axis labels and may allocate for reuse.
        for (var i = 0; i < 3; i++)
        {
            renderer.DrawGraph(rect, data, data);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        renderer.DrawGraph(rect, data, data);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
#endif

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

    [Test]
    public static IEnumerator NegativeValuesAreInsideThePlotWhenShown()
    {
        var plotHeight = 0f;
        return RecordGraph(
            new([new GraphSeries { Label = "Series" }]) { ShowNegativeValues = true },
            (renderer, rect) =>
            {
                plotHeight = rect.height - (2 * 6f) - Text.LineHeightOf(GameFont.Tiny);
                renderer.DrawGraph(
                    rect,
                    [
                        [5, -5, -10, -20, 5],
                    ],
                    null
                );
            },
            (lines, _, _) =>
            {
                Expect.AreEqual(4, lines.Count, "Lines drawn");
                Expect.All(lines, l => l.Start.y >= 0f && l.Start.y <= plotHeight);
                Expect.All(lines, l => l.End.y >= 0f && l.End.y <= plotHeight);
                Expect.LessThan(lines[1].End.y, lines[2].End.y, "-20 is below -10");
            }
        );
    }

    [Test]
    public static IEnumerator FractionsAreDrawnAtDifferentHeights() =>
        RecordGraph(
            new([new GraphSeries { Label = "Series" }]),
            (renderer, rect) =>
                renderer.DrawGraph(
                    rect,
                    [
                        [0.1f, 0.4f, 0.2f],
                    ],
                    null
                ),
            (lines, _, labels) =>
            {
                Expect.AreEqual(2, lines.Count, "Lines drawn");
                Expect.LessThan(lines[0].End.y, lines[1].End.y, "0.4 is above 0.2");
                Expect.LessThan(lines[1].End.y, lines[0].Start.y, "0.2 is above 0.1");
                Expect.AreEqual(labels.Count, labels.Distinct().Count(), "Labels are distinct");
            }
        );

    [Test]
    public static IEnumerator ValuesThatAreNotFiniteLeaveAGap() =>
        RecordGraph(
            new([new GraphSeries { Label = "Series" }]),
            (renderer, rect) =>
                renderer.DrawGraph(
                    rect,
                    [
                        [1f, 2f, float.NaN, 3f, 1f, float.PositiveInfinity],
                    ],
                    null
                ),
            (lines, _, _) => Expect.AreEqual(2, lines.Count, "Lines drawn")
        );

    [Test]
    public static IEnumerator SeriesWithoutEntriesShowOnlyTheNoDataLabel() =>
        RecordGraph(
            new([new GraphSeries { Label = "First" }, new GraphSeries { Label = "Second" }])
            {
                NoDataLabel = "Nothing yet",
                MaxEntries = 10,
            },
            (renderer, rect) =>
            {
                renderer.DrawTargetLine = true;
                renderer.DrawInlineLegend = true;
                renderer.DrawGraph(
                    rect,
                    [
                        [],
                        [],
                    ],
                    [
                        [],
                        null,
                    ]
                );
            },
            (_, _, labels) => Expect.AreEqual("Nothing yet", string.Join(",", labels))
        );

    [Test]
    public static IEnumerator NoDataLabelIsNotShownWhenOnlySomeSeriesHaveNoEntries() =>
        RecordGraph(
            new([new GraphSeries { Label = "First" }, new GraphSeries { Label = "Second" }])
            {
                NoDataLabel = "Nothing yet",
            },
            (renderer, rect) =>
                renderer.DrawGraph(
                    rect,
                    [
                        [],
                        [1, 5, 2],
                    ],
                    null
                ),
            (_, _, labels) => Expect.IsFalse(labels.Contains("Nothing yet"))
        );

    [Test]
    public static IEnumerator NoDataLabelIsNotShownWhenThereIsATargetLineToDraw() =>
        RecordGraph(
            new([new GraphSeries { Label = "Series" }]) { NoDataLabel = "Nothing yet" },
            (renderer, rect) =>
            {
                renderer.DrawTargetLine = true;
                renderer.DrawGraph(
                    rect,
                    [
                        [],
                    ],
                    [
                        [4, 4, 4],
                    ]
                );
            },
            (_, _, labels) => Expect.IsFalse(labels.Contains("Nothing yet"))
        );

    [Test]
    public static IEnumerator XAxisLabelsAreOnlyDrawnWithAFormatter()
    {
        foreach (var formatter in new Func<int, string>?[] { null, i => $"Day {i}" })
        {
            var record = RecordGraph(
                new([new GraphSeries { Label = "Series" }]) { XAxisLabelFormatter = formatter },
                (renderer, rect) =>
                    renderer.DrawGraph(
                        rect,
                        [
                            [1, 5, 2],
                        ],
                        null
                    ),
                (_, _, labels) =>
                    Expect.AreEqual(
                        formatter == null ? "" : "Day 0,Day 1,Day 2",
                        string.Join(
                            ",",
                            labels.Where(l => l.StartsWith("Day", StringComparison.Ordinal))
                        )
                    )
            );
            while (record.MoveNext())
            {
                yield return record.Current;
            }
        }
    }

    [Test]
    public static IEnumerator TooltipShowsTheXAxisLabelAndNegativeFraction() =>
        RecordGraph(
            new([new GraphSeries { Label = "Series" }]) { XAxisLabelFormatter = i => $"Day {i}" },
            (renderer, _) =>
            {
                var mapping = new GraphMapping(100f, WidthUnit: 50f, HeightUnit: 100f, Bottom: -1f);
                renderer.DoMouseOver(
                    new Rect(0f, 0f, 200f, 100f),
                    new Vector2(50f, mapping.Y(-0.25f)),
                    renderer.Series,
                    [
                        [0f, -0.25f, 0f],
                    ],
                    [null],
                    mapping,
                    decimals: 2
                );
            },
            (_, _, labels) =>
            {
                Expect.AreEqual(1, labels.Count, "Labels drawn");
                Expect.AreEqual(
                    $"Day 1\nSeries: {-0.25f:0.##}",
                    labels.FirstOrDefault()?.TrimEnd()
                );
            }
        );

    // The game used to capitalize what comes after a colon in these, and to remove what is in angle
    // brackets.
    private const string UnusualLabel = "Author: lowerCase.Name<Item>";
    private const string UnusualUnit = "unit: lowerCase<Item>";
    private static readonly int[] _valueAndTarget = [5, 9];

    [Test]
    public static IEnumerator TooltipsShowLabelsAndUnitsUnchanged() =>
        RecordGraph(
            new([new GraphSeries { Label = UnusualLabel, UnitLabel = UnusualUnit }]),
            (renderer, _) =>
            {
                renderer.DrawTargetLine = true;
                var mapping = new GraphMapping(100f, WidthUnit: 50f, HeightUnit: 10f, Bottom: 0f);
                foreach (var value in _valueAndTarget)
                {
                    renderer.DoMouseOver(
                        new Rect(0f, 0f, 200f, 100f),
                        new Vector2(50f, mapping.Y(value)),
                        renderer.Series,
                        [
                            [5, 5, 5],
                        ],
                        [
                            [9, 9, 9],
                        ],
                        mapping,
                        decimals: 0
                    );
                }
            },
            (_, _, labels) =>
            {
                Expect.AreEqual(2, labels.Count, "Labels drawn");
                ExpectTooltip("ValueTooltip", 5, labels[0]);
                ExpectTooltip("TargetTooltip", 9, labels[1]);
            }
        );

    private static void ExpectTooltip(string key, int value, string tooltip) =>
        Expect.AreEqual(
            HealthWindowTests.Translated(
                $"ilyvion.Laboratory.Graph.{key}",
                UnusualLabel,
                Utils.FormatCount(value, UnusualUnit, 0, threshold: 1000, unitSuffixes: null)
            ),
            tooltip
        );

    private static readonly List<string> _recordedTooltips = [];

    private static void RecordTooltip(TipSignal tip) => _recordedTooltips.Add(tip.text);

    [Test]
    public static IEnumerator LegendTooltipOnlyChangesTheFirstLetterOfTheLabel() =>
        RecordGraph(
            new([new GraphSeries { Label = UnusualLabel }]),
            (renderer, rect) =>
            {
                renderer.DrawInlineLegend = true;
                renderer.Interactive = true;
                _recordedTooltips.Clear();
                using var hook = new ScopedMethodHook(
                    AccessTools.Method(
                        typeof(TooltipHandler),
                        nameof(TooltipHandler.TipRegion),
                        [typeof(Rect), typeof(TipSignal)]
                    ),
                    prefix: new HarmonyMethod(typeof(GraphRendererTests), nameof(RecordTooltip))
                );
                renderer.DrawGraph(
                    rect,
                    [
                        [1, 5, 2],
                    ],
                    null
                );
            },
            (_, _, _) =>
                Expect.AreEqual(
                    HealthWindowTests.Translated(
                        "ilyvion.Laboratory.Graph.ClickToEnable",
                        HealthWindowTests.Translated("ilyvion.Laboratory.Graph.Hide"),
                        "author: lowerCase.Name<Item>"
                    ),
                    string.Join("\n---\n", _recordedTooltips)
                )
        );

    [TestCase(10, 50f, ExpectedResult = 1)]
    [TestCase(10, 25f, ExpectedResult = 2)]
    [TestCase(100, 5f, ExpectedResult = 10)]
    [TestCase(1000, 0.1f, ExpectedResult = 500)]
    [TestCase(1, 100f, ExpectedResult = 1)]
    public static int XLabelStepKeepsLabelsApart(int entries, float widthUnit) =>
        GraphRenderer.ComputeXLabelStep(entries, widthUnit, widthUnit * (entries - 1), _ => 20f);

    [TestCase(0f, ExpectedResult = 0f)]
    [TestCase(50f, ExpectedResult = 40f)]
    [TestCase(100f, ExpectedResult = 80f)]
    public static float XLabelsStayWithinThePlot(float x) =>
        GraphRenderer.XLabelStart(x, labelWidth: 20f, plotWidth: 100f);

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
    ) =>
        RecordGraph(
            new(series),
            (renderer, rect) => renderer.DrawGraph(rect, data, null),
            (lines, plotWidth, _) => verify(lines, plotWidth)
        );

    /// <summary>
    /// Runs <paramref name="draw"/> on a single repaint of a window and passes
    /// <paramref name="verify"/> the lines, the width of the plot and the texts of the labels.
    /// </summary>
    private static IEnumerator RecordGraph(
        GraphRenderer renderer,
        Action<GraphRenderer, Rect> draw,
        Action<List<(Vector2 Start, Vector2 End, Color Color)>, float, List<string>> verify
    )
    {
        List<(Vector2 Start, Vector2 End, Color Color)>? lines = null;
        List<string> labels = [];
        var plotWidth = 0f;
        renderer.DrawTargetLine = false;
        renderer.DrawInlineLegend = false;
        renderer.Interactive = false;
        var window = new GraphWindow(rect =>
        {
            if (lines != null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            _recordedLines = [];
            _recordedLabels = labels;
            _recordedBatches = 0;
            try
            {
                draw(renderer, rect);
                lines = _recordedLines;
                // The first draw has no axis label width yet, so only the spacing is taken off.
                plotWidth = rect.width - (3 * 6f);
            }
            finally
            {
                _recordedLines = null;
                _recordedLabels = null;
            }
        });
        using (
            new ScopedMethodHook(
                AccessTools.Method(
                    typeof(Widgets),
                    nameof(Widgets.Label),
                    [typeof(Rect), typeof(string)]
                ),
                prefix: new HarmonyMethod(typeof(GraphRendererTests), nameof(RecordLabel))
            )
        )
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
        verify(lines!, plotWidth, labels);
    }

    private static List<string>? _recordedLabels;

    private static void RecordLabel(string label) => _recordedLabels?.Add(label);

    private static List<(Vector2 Start, Vector2 End, Color Color)>? _recordedLines;

    private static int _recordedBatches;

    /// <summary>The extent of the lines of the last batch.</summary>
    private static float _recordedExtent;

    private static void RecordBatch(
        List<(Vector2 Start, Vector2 End, Color Color)> lines,
        float extent
    )
    {
        if (_recordedLines != null)
        {
            _recordedExtent = extent;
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
