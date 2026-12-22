// Parts of the code:
// Copyright Karel Kroeze, 2020-2020

using ilyvion.Laboratory.Extensions;
#if DEBUG && v1_5_OR_GREATER
using LudeonTK;
#endif

namespace ilyvion.Laboratory.UI;

[HotSwappable]
public class GraphRenderer(GraphSeries[] series)
{
    private const float Spacing = 6f;

    /// <summary>
    /// The distance from the middle of a plot line to its edge. The line's texture fades out
    /// towards the edges, so the visible line is about a third as wide.
    /// </summary>
    private const float PlotLineExtent = 1.5f;

    /// <summary>How far outside the plot a line can be and still show.</summary>
    private const float PlotLineMargin = 2f;

    /// <summary>The lines of the graph being drawn; reused to not allocate on every repaint.</summary>
    private static readonly List<(Vector2 Start, Vector2 End, Color Color)> _plotLines = [];

    public Color BackgroundColour { get; set; } = new(0f, 0f, 0f, .2f);

    public string NoDataLabel { get; set; } = "ilyvion.Laboratory.Graph.NoData".Translate();
    public string LegendLabel { get; set; } = "ilyvion.Laboratory.Graph.Legend".Translate();

    public bool Interactive { get; set; } = true;

#pragma warning disable CA1819
    public GraphSeries[] Series { get; set; } = series;
    public bool[] ShownSeries { get; set; } = [.. series.Select(_ => true)];
#pragma warning restore CA1819

    /// <summary>
    /// How many points should fit on the graph. If this is null,
    /// the size of the data parameter is used to decide instead.
    /// </summary>
    public int? MaxEntries { get; set; }

    public bool DrawInlineLegend { get; set; } = true;
    public float LegendLineLength { get; set; } = 30f;

    public bool DrawTargetLine { get; set; } = true;

    public int Breaks { get; set; } = 4;

    public string YAxisUnitLabel { get; set; } = string.Empty;

    public Texture2D MouseOverIndicatorTexture { get; set; } = Resources.GraphDot;

    private float yAxisLabelsMaxWidth;

#pragma warning disable CA1502
    public void DrawGraph(in Rect rect, in int[][] data, in int[]?[]? targetData)
#pragma warning restore CA1502
    {
        ArgumentNullException.ThrowIfNull(data);
        if (DrawTargetLine && targetData == null)
        {
            throw new ArgumentNullException(nameof(targetData));
        }

        var plotRect = rect.ContractedBy(Spacing);
        plotRect.xMin += yAxisLabelsMaxWidth;

        if (data.Length == 0)
        {
            Widgets.DrawRectFast(plotRect, BackgroundColour);
            using var _m = GUIScope.Multiple(
                textAnchor: TextAnchor.MiddleCenter,
                color: Color.grey
            );
            Widgets.Label(rect, NoDataLabel);
            return;
        }

        var entries = data[0].Length;
        if (MaxEntries.HasValue && entries > MaxEntries.Value)
        {
            throw new GraphException(
                $"{nameof(data)} has more entries ({entries}) than {nameof(MaxEntries)} allows ({MaxEntries})"
            );
        }

        ValidateTargetDataLength(data, targetData);

        var visibleSeries = Series
            .Select((series, index) => (index, series))
            .Where(t => !t.series.Hidden)
            .Select(t => (t.index, t.series, shown: ShownSeries[t.index]))
            .ToArray();
        var visibleIndexes = visibleSeries.Select(s => s.index).ToArray();

        if (visibleSeries.Length != data.Length)
        {
            throw new GraphException(
                $"{nameof(data)}'s length must match the number of non-hidden {nameof(Series)}"
            );
        }

        if (MaxEntries.HasValue)
        {
            entries = MaxEntries.Value;
        }

        plotRect.xMin += Spacing;

        Widgets.DrawRectFast(plotRect, BackgroundColour);

        using var plotLegendGroup = GUIScope.WidgetGroup(plotRect);
        plotRect = plotRect.AtZero();

        var rowHeight = Text.LineHeightOf(GameFont.Tiny);
        var legendRect = new Rect(Vector2.zero, new(plotRect.width, rowHeight));
        if (DrawInlineLegend)
        {
            using var _f = GUIScope.Font(GameFont.Tiny);

            Widgets.Label(legendRect, $"{LegendLabel}:");
            legendRect.y += rowHeight;

            for (var i = 0; i < visibleSeries.Length; i++)
            {
                var series = visibleSeries[i].series;
                var isShown = visibleSeries[i].shown;
                var index = visibleSeries[i].index;

                using (GUIScope.Color(isShown ? series.Color : series.MutedColor))
                {
                    Widgets.DrawLineHorizontal(
                        legendRect.x,
                        legendRect.y + (rowHeight / 2f),
                        LegendLineLength
                    );

                    legendRect.xMin += LegendLineLength + Spacing;
                    legendRect.y += 1f;
                }

                using (GUIScope.Color(isShown ? Color.white : Color.gray))
                {
                    Widgets.Label(legendRect, series.Label);

                    legendRect.xMin -= LegendLineLength + Spacing;
                }

                if (Interactive)
                {
                    var tooltip = "ilyvion.Laboratory.Graph.ClickToEnable".Translate(
                        isShown
                            ? "ilyvion.Laboratory.Graph.Hide".Translate()
                            : "ilyvion.Laboratory.Graph.Show".Translate(),
                        series.Label.UncapitalizeFirst()
                    );
                    TooltipHandler.TipRegion(legendRect, tooltip);
                    Widgets.DrawHighlightIfMouseover(legendRect);
                    if (Widgets.ButtonInvisible(legendRect))
                    {
                        if (Event.current.button == 0)
                        {
                            ShownSeries[index] = !ShownSeries[index];
                        }
                        else if (Event.current.button == 1)
                        {
                            for (var j = 0; j < ShownSeries.Length; j++)
                            {
                                ShownSeries[j] = false;
                            }
                            ShownSeries[index] = true;
                        }
                    }
                }

                legendRect.y += rowHeight - 1f;
            }
        }

        plotRect.yMin += legendRect.yMax;
        using var plotGroup = GUIScope.WidgetGroup(plotRect);
        plotRect = plotRect.AtZero();

        var shownSeries = visibleSeries
            .Where((_, i) => visibleSeries[i].shown)
            .Select(s => s.series)
            .ToArray();
        var shownData = data.Where((_, i) => visibleSeries[i].shown).ToArray();
        var shownTargetData =
            targetData != null
                ? targetData.Where((_, i) => visibleSeries[i].shown).ToArray()
                : new int[shownData.Length][];

        if (shownData.Length == 0)
        {
            return;
        }

        var max = DrawTargetLine
            ? Utils.CeilToPrecision(
                shownData.Concat(shownTargetData.OfType<int[]>()).Max(s => s.Max())
            )
            : Utils.CeilToPrecision(shownData.Max(s => s.Max()));

        var plotWidth = plotRect.width;
        var plotHeight = plotRect.height;
        var widthUnit = ComputeWidthUnit(plotWidth, entries);
        var heightUnit = plotHeight / Math.Max(max, 2);
        var breakInterval = (float)Math.Max(max, 2) / (Breaks + 1);
        var breakUnit = heightUnit * breakInterval;

        // Drawing the lines takes most of the graph's time, and they only show on repaint.
        if (Event.current.type == EventType.Repaint)
        {
            _plotLines.Clear();
            for (var i = 0; i < shownData.Length; i++)
            {
                AddDataLines(shownSeries[i], shownData[i], plotRect, widthUnit, heightUnit);
            }
            if (_plotLines.Count > 0)
            {
                DrawLines(_plotLines);
            }

            for (var i = 0; i < shownData.Length; i++)
            {
                var seriesTargetData = shownTargetData[i];
                if (DrawTargetLine && seriesTargetData != null)
                {
                    PlotTarget(shownSeries[i], seriesTargetData, plotRect, widthUnit, heightUnit);
                }
            }
        }

        if (Interactive && Mouse.IsOver(plotRect))
        {
            DoMouseOver(plotRect, shownSeries, shownData, shownTargetData, widthUnit, heightUnit);
        }

        plotGroup.Dispose();
        plotLegendGroup.Dispose();

        using var axisGroup = GUIScope.WidgetGroup(rect);

        using (GUIScope.Multiple(textAnchor: TextAnchor.MiddleRight, gameFont: GameFont.Tiny))
        {
            // draw ticks + labels
            var labelMaxWidth = 0f;
            for (var i = 0; i <= Breaks + 1; i++)
            {
                var label = Utils.FormatCount(i * breakInterval, YAxisUnitLabel);
                labelMaxWidth = Math.Max(labelMaxWidth, Text.CalcSize(label).x);
                if (i != 0)
                {
                    Widgets.DrawLineHorizontal(
                        yAxisLabelsMaxWidth + Spacing,
                        plotRect.height - (i * breakUnit) + legendRect.yMax + Spacing,
                        Spacing
                    );
                }
                else
                {
                    Widgets.DrawLineHorizontal(
                        yAxisLabelsMaxWidth + Spacing,
                        plotRect.height - (i * breakUnit) + legendRect.yMax + Spacing - 1f,
                        Spacing
                    );
                }
                var labRect =
                    i != 0
                        ? new Rect(
                            0f,
                            plotRect.height - (i * breakUnit) - 4f + legendRect.yMax + Spacing,
                            yAxisLabelsMaxWidth,
                            20f
                        )
                        : new Rect(
                            0f,
                            plotRect.height - (i * breakUnit) - 6f + legendRect.yMax,
                            yAxisLabelsMaxWidth,
                            20f
                        );

                Widgets.Label(labRect, label);
            }
            yAxisLabelsMaxWidth = labelMaxWidth + Spacing;
        }
    }

    /// <summary>Adds the visible lines of a series to <see cref="_plotLines"/>.</summary>
    private static void AddDataLines(
        GraphSeries series,
        int[] data,
        Rect canvas,
        float widthUnit,
        float heightUnit
    )
    {
        if (data.Length < 2)
        {
            return;
        }

        var color = series.Color;
        var start = PointAt(0);
        var end = PointAt(1);
        for (var i = 2; i < data.Length; i++)
        {
            var next = PointAt(i);
            // Points on the same pixel row share one line, to have fewer lines to draw.
            if (start.y != end.y || end.y != next.y)
            {
                AddIfVisible(start, end);
                start = end;
            }
            end = next;
        }
        AddIfVisible(start, end);

        Vector2 PointAt(int index)
        {
            return new(
                Mathf.Round(widthUnit * index),
                Mathf.Round(canvas.height - (heightUnit * data[index]))
            );
        }

        void AddIfVisible(Vector2 from, Vector2 to)
        {
            var isAbove = Math.Max(from.y, to.y) < -PlotLineMargin;
            var isBelow = Math.Min(from.y, to.y) > canvas.height + PlotLineMargin;
            if (!isAbove && !isBelow)
            {
                _plotLines.Add((from, to, color));
            }
        }
    }

    /// <summary>
    /// Draws all <paramref name="lines"/> in one batch, which is much cheaper than a
    /// <see cref="Widgets.DrawLine"/> call per line. Only call this on repaint.
    /// </summary>
    internal static void DrawLines(List<(Vector2 Start, Vector2 End, Color Color)> lines)
    {
        _ = Resources.PlotLineMaterial.SetPass(0);
        GL.Begin(GL.QUADS);
        foreach (var (start, end, color) in lines)
        {
            var direction = end - start;
            var length = direction.magnitude;
            if (length < 0.01f)
            {
                continue;
            }

            var toEdge = new Vector2(-direction.y, direction.x) * (PlotLineExtent / length);
            GL.Color(color);
            GL.TexCoord2(0.5f, 0f);
            GL.Vertex3(start.x - toEdge.x, start.y - toEdge.y, 0f);
            GL.Vertex3(end.x - toEdge.x, end.y - toEdge.y, 0f);
            GL.TexCoord2(0.5f, 1f);
            GL.Vertex3(end.x + toEdge.x, end.y + toEdge.y, 0f);
            GL.Vertex3(start.x + toEdge.x, start.y + toEdge.y, 0f);
        }
        GL.End();
    }

    private static void PlotTarget(
        GraphSeries series,
        int[] targetData,
        Rect canvas,
        float widthUnit,
        float heightUnit
    )
    {
        int? currentValue = null;
        int? currentValueStartIndex = null;
        if (targetData.Length > 1)
        {
            for (var i = 0; i < targetData.Length; i++) // line segments, so up till n-1
            {
                if (currentValue == null)
                {
                    currentValue = targetData[i];
                    currentValueStartIndex = i;
                    continue;
                }
                else if (currentValue != targetData[i] || i == targetData.Length - 1)
                {
                    var start = new Vector2(
                        widthUnit * currentValueStartIndex!.Value,
                        canvas.height - (heightUnit * currentValue!.Value)
                    );
                    var end = new Vector2(
                        (widthUnit * i) - 1,
                        canvas.height - (heightUnit * currentValue!.Value)
                    );

                    IlyvionWidgets.DrawDashedLine(start, end, 10f, series.MutedColor, 1.5f);

                    currentValue = targetData[i];
                    currentValueStartIndex = i;
                }
            }
        }
    }

    private void DoMouseOver(
        Rect plot,
        GraphSeries[] shownSeries,
        int[][] shownData,
        int[]?[] shownTargetData,
        float widthUnit,
        float heightUnit
    )
    {
        var mousePosition = Event.current.mousePosition;
        var unitPosition = new Vector2(
            mousePosition.x / widthUnit,
            (plot.height - mousePosition.y) / heightUnit
        );

        var unitXPosition = (int)Mathf.Round(unitPosition.x);

        var (minSeriesIndex, minIsTarget) = FindClosestSeries(
            shownData,
            shownTargetData,
            unitXPosition,
            unitPosition.y,
            DrawTargetLine
        );

        var useValue = !minIsTarget;

        var closestSeries = shownSeries[minSeriesIndex];
        var closestData = shownData[minSeriesIndex];
        var closestTargetData = shownTargetData[minSeriesIndex];

        if (unitXPosition < closestData.Length)
        {
            var valueAt = useValue ? closestData[unitXPosition] : closestTargetData![unitXPosition];
            var realpos = new Vector2(
                unitXPosition * widthUnit,
                plot.height - (Math.Max(0, valueAt) * heightUnit)
            );
            var mouseOverIndicatorWidth = MouseOverIndicatorTexture.width;
            var mouseOverIndicatorHeight = MouseOverIndicatorTexture.height;
            var mouseOverIndicatorRect = new Rect(
                realpos.x - (mouseOverIndicatorWidth / 2f),
                realpos.y - (mouseOverIndicatorHeight / 2f),
                mouseOverIndicatorWidth,
                mouseOverIndicatorHeight
            );

            var distance = (realpos - mousePosition).magnitude;

            IlyvionDebugViewSettings.DrawIfUIHelpers(() =>
            {
                var mousePosRect = new Rect(
                    mousePosition.x - (Resources.GraphDot.width / 2f),
                    mousePosition.y - (Resources.GraphDot.height / 2f),
                    Resources.GraphDot.width,
                    Resources.GraphDot.height
                );
                GUI.DrawTexture(mousePosRect, Resources.GraphDot);

                var labelRect = new Rect()
                {
                    x = mousePosRect.xMax,
                    y = mousePosRect.yMax + 10f,
                    width = plot.width,
                    height = 2 * Text.LineHeight,
                };
                Widgets.Label(labelRect, $"{unitPosition}\n{distance}");

                Widgets.DrawLine(mousePosition, realpos, Color.white, 1f);
            });

            if (distance < 100)
            {
                using (GUIScope.Color(useValue ? closestSeries.Color : closestSeries.MutedColor))
                {
                    GUI.DrawTexture(mouseOverIndicatorRect, MouseOverIndicatorTexture);
                }

                var tippos = realpos + new Vector2(Spacing, Spacing);
                var tip = useValue
                    ? "ilyvion.Laboratory.Graph.ValueTooltip".Translate(
                        closestSeries.Label,
                        Utils.FormatCount(
                            closestData[unitXPosition],
                            closestSeries.UnitLabel.NullOrEmpty()
                                ? YAxisUnitLabel
                                : closestSeries.UnitLabel
                        )
                    )
                    : "ilyvion.Laboratory.Graph.TargetTooltip".Translate(
                        closestSeries.Label,
                        Utils.FormatCount(
                            closestTargetData![unitXPosition],
                            closestSeries.UnitLabel.NullOrEmpty()
                                ? YAxisUnitLabel
                                : closestSeries.UnitLabel
                        )
                    );
                var tipsize = Text.CalcSize(tip);
                bool up = false,
                    left = false;
                if (tippos.x + tipsize.x > plot.width)
                {
                    left = true;
                    tippos.x -= tipsize.x + (2 * Spacing);
                }

                if (tippos.y + tipsize.y > plot.height)
                {
                    up = true;
                    tippos.y -= tipsize.y + (2 * Spacing);
                }

                var anchor = TextAnchor.UpperLeft;
                if (up && left)
                {
                    anchor = TextAnchor.LowerRight;
                }

                if (up && !left)
                {
                    anchor = TextAnchor.LowerLeft;
                }

                if (!up && left)
                {
                    anchor = TextAnchor.UpperRight;
                }

                var tooltipRect = new Rect(tippos.x, tippos.y, tipsize.x, tipsize.y);
                using (GUIScope.Multiple(gameFont: GameFont.Tiny, textAnchor: anchor))
                {
                    Widgets.Label(tooltipRect, tip);
                }
            }
        }
    }

    internal static void ValidateTargetDataLength(int[][] data, int[]?[]? targetData)
    {
        if (targetData != null && targetData.Length != data.Length)
        {
            throw new GraphException(
                $"{nameof(data)}'s length must match {nameof(targetData)}'s length"
            );
        }
    }

    internal static float ComputeWidthUnit(float plotWidth, int entries) =>
        plotWidth / Math.Max(entries - 1, 1);

    /// <summary>Finds the shown series/target line closest to (unitXPosition, unitYPosition).</summary>
    internal static (int SeriesIndex, bool IsTarget) FindClosestSeries(
        int[][] shownData,
        int[]?[] shownTargetData,
        int unitXPosition,
        float unitYPosition,
        bool drawTargetLine
    )
    {
        var minSeriesIndex = 0;
        var minIsTarget = false;
        float min = int.MaxValue;
        for (var i = shownData.Length - 1; i >= 0; i--)
        {
            var data = shownData[i];
            if (unitXPosition < data.Length)
            {
                var distance = Math.Abs(data[unitXPosition] - unitYPosition);
                if (distance < min)
                {
                    minSeriesIndex = i;
                    minIsTarget = false;
                    min = distance;
                }
            }

            if (drawTargetLine)
            {
                var target = shownTargetData[i];
                if (target != null && unitXPosition < target.Length)
                {
                    var distance = Math.Abs(target[unitXPosition] - unitYPosition);
                    if (distance < min)
                    {
                        minSeriesIndex = i;
                        minIsTarget = true;
                        min = distance;
                    }
                }
            }
        }

        return (minSeriesIndex, minIsTarget);
    }
}

public class GraphSeries
{
    public bool Hidden { get; set; }
    public string Label { get; set; } = string.Empty;
    public string UnitLabel { get; set; } = string.Empty;

    private Color _color = Color.white;
    public Color Color
    {
        get => _color;
        set
        {
            _color = value;
            _mutedColor = null;
        }
    }

    private Color? _mutedColor;
    public Color MutedColor
    {
        get
        {
            _mutedColor ??= Color.Muted();
            return _mutedColor.Value;
        }
    }
}

[Serializable]
public class GraphException : Exception
{
    public GraphException() { }

    public GraphException(string message)
        : base(message) { }

    public GraphException(string message, Exception inner)
        : base(message, inner) { }

#if !v1_7_OR_GREATER
    protected GraphException(
        System.Runtime.Serialization.SerializationInfo info,
        System.Runtime.Serialization.StreamingContext context
    )
        : base(info, context) { }
#endif
}

#if DEBUG
[HotSwappable]
internal class GraphTest_Dialog : Window
{
    private readonly GraphRenderer _emptyGraphRenderer = new([]);
    private readonly GraphRenderer _singleGraphRenderer = new([new() { Label = "Series 1" }]);
    private readonly GraphRenderer _multipleGraphRenderer = new([
        new() { Label = "Series 1", Color = ColorLibrary.BrickRed },
        new() { Label = "Series 2", Color = ColorLibrary.Mustard },
        new() { Label = "Series 3", Color = ColorLibrary.GrassGreen },
    ])
    {
        DrawTargetLine = true,
    };
    private readonly GraphRenderer _multipleWithHiddenGraphRenderer = new([
        new()
        {
            Label = "Series 1",
            Color = ColorLibrary.BrickRed,
            Hidden = true,
        },
        new() { Label = "Series 2", Color = ColorLibrary.Mustard },
        new() { Label = "Series 3", Color = ColorLibrary.GrassGreen },
    ])
    {
        DrawTargetLine = true,
    };

    public override Vector2 InitialSize => new(1024, 768);

    private int _currentTab;

    public override void DoWindowContents(Rect inRect)
    {
        var listing = new Listing_Standard { ColumnWidth = (int)(inRect.width / 3.2) };

        listing.Begin(inRect);

        DoSetting(
            g => g.DrawInlineLegend,
            (g, v) => g.DrawInlineLegend = v,
            (ref r) => listing.CheckboxLabeled("Draw inline legend", ref r)
        );

        DoSetting(
            g => g.LegendLineLength,
            (g, v) => g.LegendLineLength = v,
            (ref r) => r = listing.SliderLabeled("Legend line length", r, 1, inRect.width / 3)
        );

        listing.NewColumn();

        DoSetting(
            g => g.DrawTargetLine,
            (g, v) => g.DrawTargetLine = v,
            (ref r) => listing.CheckboxLabeled("Draw target line", ref r)
        );

        listing.NewColumn();

        DoSetting(
            g => g.Interactive,
            (g, v) => g.Interactive = v,
            (ref r) => listing.CheckboxLabeled("Interactive", ref r)
        );

        listing.End();

        inRect.yMin += 32f + listing.MaxColumnHeightSeen;

        var tabs = new List<Verse.TabRecord>()
        {
            new(
                "Empty",
                () =>
                {
                    _currentTab = 0;
                },
                _currentTab == 0
            ),
            new(
                "Single",
                () =>
                {
                    _currentTab = 1;
                },
                _currentTab == 1
            ),
            new(
                "Multiple",
                () =>
                {
                    _currentTab = 2;
                },
                _currentTab == 2
            ),
            new(
                "Multiple (w/Hidden)",
                () =>
                {
                    _currentTab = 3;
                },
                _currentTab == 3
            ),
        };
        Widgets.DrawMenuSection(inRect);
        _ = TabDrawer.DrawTabs(inRect, tabs);
        switch (_currentTab)
        {
            case 0:
                _emptyGraphRenderer.DrawGraph(inRect, [], []);
                break;

            case 1:
                _singleGraphRenderer.DrawGraph(
                    inRect,
                    [
                        [2, 4, 6, 8],
                    ],
                    [
                        [5, 5, 5, 5],
                    ]
                );
                break;

            case 2:
                _multipleGraphRenderer.DrawGraph(
                    inRect,
                    [
                        [2, 4, 6, 8],
                        [1, 2, 3, 4],
                        [5, 15, 2, 7],
                    ],
                    [
                        [10, 10, 10, 10],
                        null,
                        [8, 20, 8, 8],
                    ]
                );
                break;

            case 3:
                _multipleWithHiddenGraphRenderer.DrawGraph(
                    inRect,
                    [
                        [1, 2, 3, 4],
                        [5, 15, 2, 7],
                    ],
                    [null, [8, 20, 8, 8]]
                );
                break;

            default:
                break;
        }
    }

    private delegate void ModifyValue<T>(ref T value);

    private void DoSetting<T>(
        Func<GraphRenderer, T> getValue,
        Action<GraphRenderer, T> setValue,
        ModifyValue<T> modifyValue
    )
    {
        var value = getValue(_emptyGraphRenderer);
        modifyValue(ref value);
        setValue(_emptyGraphRenderer, value);
        setValue(_singleGraphRenderer, value);
        setValue(_multipleGraphRenderer, value);
        setValue(_multipleWithHiddenGraphRenderer, value);
    }
}

internal static class GraphTestDebugAction
{
    [IlyvionDebugAction(
        IlyvionDebugActionAttribute.IlyvionLaboratoryCategory,
        "Show graph test dialog",
        allowedGameStates = AllowedGameStates.Playing
    )]
#pragma warning disable IDE0051 // Used by reflection
    private static void ShowGraphTestDialog() => Find.WindowStack.Add(new GraphTest_Dialog());
#pragma warning restore IDE0051
}
#endif
