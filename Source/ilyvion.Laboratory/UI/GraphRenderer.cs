// GraphRenderer.cs
// Copyright (c) 2024–2027 Alexander Krivács Schrøder

// Parts of the code:
// Copyright Karel Kroeze, 2020-2020

using ilyvion.Laboratory.Extensions;
#if DEBUG && v1_5_OR_GREATER
using LudeonTK;
#endif

namespace ilyvion.Laboratory.UI;

[SinceVersion(0, 3, 0)]
[method: SinceVersion(0, 3, 0)]
public class GraphRenderer(GraphSeries[] series)
{
    private const float Spacing = 6f;

    /// <summary>
    /// The distance from the middle of a plot line to its edge. The line's texture fades out
    /// towards the edges, so the visible line is about a third as wide.
    /// </summary>
    private const float PlotLineExtent = 1.5f;

    /// <summary>The same as <see cref="PlotLineExtent"/>, for target lines.</summary>
    private const float TargetLineExtent = 2.25f;

    private const float TargetDashLength = 10f;

    /// <summary>How far outside the plot a line can be and still show.</summary>
    private const float PlotLineMargin = 2f;

    /// <summary>The lines of the graph being drawn; reused to not allocate on every repaint.</summary>
    private static readonly List<(Vector2 Start, Vector2 End, Color Color)> _plotLines = [];

    /// <summary>The dashes of its target lines; reused like <see cref="_plotLines"/>.</summary>
    private static readonly List<(Vector2 Start, Vector2 End, Color Color)> _targetLines = [];

    private static readonly int[] _xLabelStepFactors = [1, 2, 5];

    // Reused to not allocate on every GUI event.
    private readonly List<(int Index, GraphSeries Series, bool Shown)> _visibleSeries = [];
    private readonly ShownRows<int> _shownIntRows = new();
    private readonly ShownRows<float> _shownFloatRows = new();

    [SinceVersion(0, 3, 0)]
    public Color BackgroundColour { get; set; } = new(0f, 0f, 0f, .2f);

    /// <summary>Unless set, a text in the active language.</summary>
    [SinceVersion(0, 3, 0)]
    public string NoDataLabel
    {
        get => field ?? LanguageData.Graph.NoData;
        set;
    }

    /// <summary>Unless set, a text in the active language.</summary>
    [SinceVersion(0, 3, 0)]
    public string LegendLabel
    {
        get => field ?? LanguageData.Graph.Legend;
        set;
    }

    [SinceVersion(0, 3, 0)]
    public bool Interactive { get; set; } = true;

#pragma warning disable CA1819
    /// <summary>
    /// Setting this to an array of another length resizes <see cref="ShownSeries"/> to match, with
    /// any added series shown.
    /// </summary>
    [SinceVersion(0, 3, 0)]
    public GraphSeries[] Series
    {
        get;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;

            var shownSeries = ShownSeries;
            var oldLength = shownSeries.Length;
            if (oldLength != value.Length)
            {
                Array.Resize(ref shownSeries, value.Length);
                for (var i = oldLength; i < shownSeries.Length; i++)
                {
                    shownSeries[i] = true;
                }
                ShownSeries = shownSeries;
            }
        }
    } = series;

    [SinceVersion(0, 3, 0)]
    public bool[] ShownSeries { get; set; } = [.. series.Select(_ => true)];
#pragma warning restore CA1819

    /// <summary>
    /// How many points should fit on the graph. If this is null,
    /// the size of the data parameter is used to decide instead.
    /// </summary>
    [SinceVersion(0, 3, 0)]
    public int? MaxEntries { get; set; }

    [SinceVersion(0, 3, 0)]
    public bool DrawInlineLegend { get; set; } = true;

    [SinceVersion(0, 3, 0)]
    public float LegendLineLength { get; set; } = 30f;

    [SinceVersion(0, 3, 0)]
    public bool DrawTargetLine { get; set; } = true;

    [SinceVersion(0, 3, 0)]
    public int Breaks { get; set; } = 4;

    [SinceVersion(0, 3, 0)]
    public string YAxisUnitLabel { get; set; } = string.Empty;

    /// <summary>
    /// Whether the y axis extends below zero when there are values below zero. If not, the parts
    /// of a line that are below zero are cut off.
    /// </summary>
    [SinceVersion(0, 33, 0)]
    public bool ShowNegativeValues { get; set; }

    /// <summary>
    /// Returns the text that says what an entry's index stands for, such as a day. If set, the
    /// graph has an x axis with these texts, and tooltips show the one of their entry. With
    /// <see cref="MaxEntries"/>, it is also called for indexes that have no data yet.
    /// </summary>
    [SinceVersion(0, 33, 0)]
    public Func<int, string>? XAxisLabelFormatter { get; set; }

    /// <summary>
    /// Marks the entry the tooltip is about. Unless set, a dot, which is only available when the
    /// companion mod is active; without a texture, only the tooltip is shown.
    /// </summary>
    [SinceVersion(0, 3, 0)]
    public Texture2D MouseOverIndicatorTexture
    {
        get => field ?? Resources.GraphDot;
        set;
    }

    private float yAxisLabelsMaxWidth;

    // Without the priority, a call with only number literals would be ambiguous.
    [SinceVersion(0, 3, 0)]
    [System.Runtime.CompilerServices.OverloadResolutionPriority(1)]
    public void DrawGraph(in Rect rect, in int[][] data, in int[]?[]? targetData) =>
        DrawGraph(rect, data, targetData, _shownIntRows, wholeNumbers: true);

    /// <remarks>An entry that is not a finite number leaves a gap in its line.</remarks>
    [SinceVersion(0, 33, 0)]
    public void DrawGraph(in Rect rect, in float[][] data, in float[]?[]? targetData) =>
        DrawGraph(rect, data, targetData, _shownFloatRows, wholeNumbers: false);

#pragma warning disable CA1502, CA1506
    private void DrawGraph<T>(
        Rect rect,
        T[][] data,
        T[]?[]? targetData,
        ShownRows<T> shownRows,
        bool wholeNumbers
    )
#pragma warning restore CA1502, CA1506
        where T : struct, IConvertible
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
            DrawNoData(rect, plotRect);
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

        var visibleSeries = _visibleSeries;
        visibleSeries.Clear();
        for (var i = 0; i < Series.Length; i++)
        {
            if (!Series[i].Hidden)
            {
                visibleSeries.Add((i, Series[i], ShownSeries[i]));
            }
        }

        if (visibleSeries.Count != data.Length)
        {
            throw new GraphException(
                $"{nameof(data)}'s length must match the number of non-hidden {nameof(Series)}"
            );
        }

        var hasEntries =
            data.Any(d => d.Length > 0)
            || (DrawTargetLine && targetData?.Any(d => d is { Length: > 0 }) == true);
        if (!hasEntries)
        {
            DrawNoData(rect, plotRect);
            return;
        }

        if (MaxEntries.HasValue)
        {
            entries = MaxEntries.Value;
        }

        plotRect.xMin += Spacing;

        var rowHeight = Text.LineHeightOf(GameFont.Tiny);
        var xAxisLabelHeight = Mathf.Ceil(rowHeight) + 2f;
        if (XAxisLabelFormatter != null)
        {
            plotRect.yMax -= Spacing + xAxisLabelHeight;
        }

        Widgets.DrawRectFast(plotRect, BackgroundColour);

        using var plotLegendGroup = GUIScope.WidgetGroup(plotRect);
        plotRect = plotRect.AtZero();

        var legendRect = new Rect(Vector2.zero, new(plotRect.width, rowHeight));
        if (DrawInlineLegend)
        {
            using var _f = GUIScope.Font(GameFont.Tiny);

            Widgets.Label(legendRect, $"{LegendLabel}:");
            legendRect.y += rowHeight;

            for (var i = 0; i < visibleSeries.Count; i++)
            {
                var (index, series, isShown) = visibleSeries[i];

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
                    VerbatimDetails details = new();
                    var tooltip = details.InsertInto(
                        LanguageData.Graph.ClickToEnable(
                            isShown ? LanguageData.Graph.Hide : LanguageData.Graph.Show,
                            details.Add(series.Label.UncapitalizeFirst())
                        )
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

        shownRows.Fill(visibleSeries, data, targetData);
        var shownSeries = shownRows.Series;
        var shownData = shownRows.Data;
        var shownTargetData = shownRows.TargetData;

        if (shownData.Count == 0)
        {
            return;
        }

        var (min, max) = FindRange(
            DrawTargetLine ? shownData.Concat(shownTargetData.OfType<T[]>()) : shownData
        );
        var scale = GraphScale.For(ShowNegativeValues ? min : 0f, max, Breaks, wholeNumbers);

        var plotWidth = plotRect.width;
        var plotHeight = plotRect.height;
        var widthUnit = ComputeWidthUnit(plotWidth, entries);
        var heightUnit = plotHeight / (scale.Top - scale.Bottom);
        var breakUnit = heightUnit * scale.Interval;
        var mapping = new GraphMapping(plotHeight, widthUnit, heightUnit, scale.Bottom);

        // Drawing the lines takes most of the graph's time, and they only show on repaint.
        if (Event.current.type == EventType.Repaint)
        {
            _plotLines.Clear();
            _targetLines.Clear();
            for (var i = 0; i < shownData.Count; i++)
            {
                AddDataLines(shownSeries[i], shownData[i], mapping);
                if (DrawTargetLine && shownTargetData[i] is { } seriesTargetData)
                {
                    AddTargetLines(shownSeries[i], seriesTargetData, mapping);
                }
            }
            if (_plotLines.Count > 0)
            {
                DrawLines(_plotLines, PlotLineExtent);
            }
            if (_targetLines.Count > 0)
            {
                DrawLines(_targetLines, TargetLineExtent);
            }
        }

        if (Interactive && Mouse.IsOver(plotRect))
        {
            DoMouseOver(
                plotRect,
                Event.current.mousePosition,
                shownSeries,
                shownData,
                shownTargetData,
                mapping,
                scale.Decimals
            );
        }

        plotGroup.Dispose();
        plotLegendGroup.Dispose();

        using var axisGroup = GUIScope.WidgetGroup(rect);

        if (XAxisLabelFormatter != null && Event.current.type == EventType.Repaint)
        {
            var axisPosition = new Vector2(
                yAxisLabelsMaxWidth + (2 * Spacing),
                plotRect.height + legendRect.yMax + Spacing
            );
            DrawXAxis(
                axisPosition,
                plotWidth,
                xAxisLabelHeight,
                entries,
                widthUnit,
                XAxisLabelFormatter
            );
        }

        using (GUIScope.Multiple(textAnchor: TextAnchor.MiddleRight, gameFont: GameFont.Tiny))
        {
            // draw ticks + labels
            var labelMaxWidth = 0f;
            for (var i = 0; i <= Breaks + 1; i++)
            {
                var label = FormatValue(scale.ValueAtTick(i), YAxisUnitLabel, scale.Decimals);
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

    private void DrawNoData(Rect rect, Rect plotRect)
    {
        Widgets.DrawRectFast(plotRect, BackgroundColour);
        using var _ = GUIScope.Multiple(textAnchor: TextAnchor.MiddleCenter, color: Color.grey);
        Widgets.Label(rect, NoDataLabel);
    }

    /// <summary>
    /// Draws the ticks and labels of the x axis.<paramref name="position"/> is the bottom left
    /// corner of the plot.
    /// </summary>
    private static void DrawXAxis(
        Vector2 position,
        float plotWidth,
        float labelHeight,
        int entries,
        float widthUnit,
        Func<int, string> formatter
    )
    {
        using var _ = GUIScope.Multiple(
            textAnchor: TextAnchor.UpperCenter,
            gameFont: GameFont.Tiny
        );

        var step = ComputeXLabelStep(entries, widthUnit, plotWidth, LabelWidth);
        for (var i = 0; i < entries; i += step)
        {
            var x = widthUnit * i;
            // The last tick would otherwise be just outside the plot.
            Widgets.DrawLineVertical(position.x + Math.Min(x, plotWidth - 1f), position.y, Spacing);

            var width = LabelWidth(i);
            var labelRect = new Rect(
                position.x + XLabelStart(x, width, plotWidth),
                position.y + Spacing,
                width,
                labelHeight
            );
            Widgets.Label(labelRect, formatter(i));
        }

        float LabelWidth(int index)
        {
            return Mathf.Ceil(Text.CalcSize(formatter(index)).x);
        }
    }

    /// <summary>
    /// The smallest of 1, 2, 5, 10, 20, 50, ... that keeps the labels of every such entry from
    /// overlapping.
    /// </summary>
    internal static int ComputeXLabelStep(
        int entries,
        float widthUnit,
        float plotWidth,
        Func<int, float> labelWidth
    )
    {
        for (var magnitude = 1; ; magnitude *= 10)
        {
            foreach (var factor in _xLabelStepFactors)
            {
                var step = magnitude * factor;
                if (step >= entries || LabelsFit(step))
                {
                    return step;
                }
            }
        }

        bool LabelsFit(int step)
        {
            // Not even empty labels fit; this avoids measuring the labels of every entry.
            if (step * widthUnit < Spacing)
            {
                return false;
            }

            var previousEnd = float.NegativeInfinity;
            for (var i = 0; i < entries; i += step)
            {
                var width = labelWidth(i);
                var start = XLabelStart(widthUnit * i, width, plotWidth);
                if (start < previousEnd + Spacing)
                {
                    return false;
                }
                previousEnd = start + width;
            }
            return true;
        }
    }

    /// <summary>Where a label starts that is centered on x, but kept within the plot.</summary>
    internal static float XLabelStart(float x, float labelWidth, float plotWidth) =>
        Mathf.Clamp(x - (labelWidth / 2f), 0f, Math.Max(plotWidth - labelWidth, 0f));

    private static string FormatValue(float value, string unitLabel, int decimals) =>
        Utils.FormatCount(value, unitLabel, decimals, threshold: 1000, unitSuffixes: null);

    private static float ToFloat<T>(T value)
        where T : struct, IConvertible =>
        value.ToSingle(System.Globalization.CultureInfo.InvariantCulture);

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    /// <summary>The lowest and highest finite value, or zeros if there is none.</summary>
    internal static (float Min, float Max) FindRange<T>(IEnumerable<T[]> data)
        where T : struct, IConvertible
    {
        var min = float.PositiveInfinity;
        var max = float.NegativeInfinity;
        foreach (var values in data)
        {
            foreach (var entry in values)
            {
                var value = ToFloat(entry);
                if (IsFinite(value))
                {
                    min = Math.Min(min, value);
                    max = Math.Max(max, value);
                }
            }
        }
        return min <= max ? (min, max) : (0f, 0f);
    }

    /// <summary>Adds the visible lines of a series to <see cref="_plotLines"/>.</summary>
    private static void AddDataLines<T>(GraphSeries series, T[] data, GraphMapping mapping)
        where T : struct, IConvertible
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
            return new(Mathf.Round(mapping.X(index)), Mathf.Round(mapping.Y(ToFloat(data[index]))));
        }

        void AddIfVisible(Vector2 from, Vector2 to)
        {
            if (!IsFinite(from.y) || !IsFinite(to.y))
            {
                return;
            }

            var isAbove = Math.Max(from.y, to.y) < -PlotLineMargin;
            var isBelow = Math.Min(from.y, to.y) > mapping.PlotHeight + PlotLineMargin;
            if (!isAbove && !isBelow)
            {
                _plotLines.Add((from, to, color));
            }
        }
    }

    /// <summary>
    /// Draws all <paramref name="lines"/> in one batch, which is much cheaper than a
    /// <see cref="Widgets.DrawLine"/> call per line. Only call this on repaint.
    /// <paramref name="extent"/> is the distance from the middle of a line to its edge, 1.5 times
    /// the width that <see cref="Widgets.DrawLine"/> takes.
    /// </summary>
    internal static void DrawLines(
        List<(Vector2 Start, Vector2 End, Color Color)> lines,
        float extent
    )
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

            var toEdge = new Vector2(-direction.y, direction.x) * (extent / length);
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

    /// <summary>Adds the dashes of a series' target line to <see cref="_targetLines"/>.</summary>
    private static void AddTargetLines<T>(GraphSeries series, T[] targetData, GraphMapping mapping)
        where T : struct, IConvertible
    {
        float? currentValue = null;
        int? currentValueStartIndex = null;
        if (targetData.Length > 1)
        {
            for (var i = 0; i < targetData.Length; i++) // line segments, so up till n-1
            {
                var value = ToFloat(targetData[i]);
                if (currentValue == null)
                {
                    currentValue = value;
                    currentValueStartIndex = i;
                    continue;
                }
                else if (currentValue != value || i == targetData.Length - 1)
                {
                    if (IsFinite(currentValue.Value))
                    {
                        var y = mapping.Y(currentValue.Value);
                        var start = new Vector2(mapping.X(currentValueStartIndex!.Value), y);
                        // A line shorter than a pixel can fall between pixel centers and not show.
                        var end = new Vector2(Mathf.Max(mapping.X(i) - 1, start.x + 1), y);

                        IlyvionWidgets.AddDashes(
                            _targetLines,
                            start,
                            end,
                            TargetDashLength,
                            series.MutedColor
                        );
                    }

                    currentValue = value;
                    currentValueStartIndex = i;
                }
            }
        }
    }

    internal void DoMouseOver<T>(
        Rect plot,
        Vector2 mousePosition,
        IReadOnlyList<GraphSeries> shownSeries,
        IReadOnlyList<T[]> shownData,
        IReadOnlyList<T[]?> shownTargetData,
        GraphMapping mapping,
        int decimals
    )
        where T : struct, IConvertible
    {
        var unitPosition = mapping.ToUnits(mousePosition);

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
            var valueAt = ToFloat(
                useValue ? closestData[unitXPosition] : closestTargetData![unitXPosition]
            );
            var realpos = new Vector2(
                mapping.X(unitXPosition),
                mapping.Y(Math.Max(mapping.Bottom, valueAt))
            );

            var distance = (realpos - mousePosition).magnitude;

            IlyvionDebugViewSettings.DrawIfUIHelpers(() =>
            {
                var mousePosRect = DrawCentered(Resources.GraphDot, mousePosition);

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
                    _ = DrawCentered(MouseOverIndicatorTexture, realpos);
                }

                var tippos = realpos + new Vector2(Spacing, Spacing);
                var formattedValue = FormatValue(
                    valueAt,
                    closestSeries.UnitLabel.NullOrEmpty()
                        ? YAxisUnitLabel
                        : closestSeries.UnitLabel,
                    decimals
                );
                VerbatimDetails details = new();
                var label = details.Add(closestSeries.Label);
                var shownValue = details.Add(formattedValue);
                var tip = details.InsertInto(
                    useValue
                        ? LanguageData.Graph.ValueTooltip(label, shownValue)
                        : LanguageData.Graph.TargetTooltip(label, shownValue)
                );
                if (XAxisLabelFormatter != null)
                {
                    tip = $"{XAxisLabelFormatter(unitXPosition)}\n{tip}";
                }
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

    /// <summary>
    /// Draws a texture at its own size and returns where. Without a texture, the area is empty.
    /// </summary>
    private static Rect DrawCentered(Texture2D? texture, Vector2 center)
    {
        if (texture == null)
        {
            return new Rect(center, Vector2.zero);
        }

        var size = new Vector2(texture.width, texture.height);
        var rect = new Rect(center - (size / 2f), size);
        GUI.DrawTexture(rect, texture);
        return rect;
    }

    internal static void ValidateTargetDataLength<T>(T[][] data, T[]?[]? targetData)
        where T : struct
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
    internal static (int SeriesIndex, bool IsTarget) FindClosestSeries<T>(
        IReadOnlyList<T[]> shownData,
        IReadOnlyList<T[]?> shownTargetData,
        int unitXPosition,
        float unitYPosition,
        bool drawTargetLine
    )
        where T : struct, IConvertible
    {
        var minSeriesIndex = 0;
        var minIsTarget = false;
        var min = float.PositiveInfinity;
        for (var i = shownData.Count - 1; i >= 0; i--)
        {
            var data = shownData[i];
            if (unitXPosition < data.Length)
            {
                var distance = Math.Abs(ToFloat(data[unitXPosition]) - unitYPosition);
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
                    var distance = Math.Abs(ToFloat(target[unitXPosition]) - unitYPosition);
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

    /// <summary>The series that are shown, with their data and target data at the same index.</summary>
    private sealed class ShownRows<T>
        where T : struct
    {
        public List<GraphSeries> Series { get; } = [];

        public List<T[]> Data { get; } = [];

        public List<T[]?> TargetData { get; } = [];

        public void Fill(
            List<(int Index, GraphSeries Series, bool Shown)> visibleSeries,
            T[][] data,
            T[]?[]? targetData
        )
        {
            Series.Clear();
            Data.Clear();
            TargetData.Clear();
            for (var i = 0; i < visibleSeries.Count; i++)
            {
                if (visibleSeries[i].Shown)
                {
                    Series.Add(visibleSeries[i].Series);
                    Data.Add(data[i]);
                    TargetData.Add(targetData?[i]);
                }
            }
        }
    }
}

[SinceVersion(0, 3, 0)]
public class GraphSeries
{
    [SinceVersion(0, 3, 0)]
    public bool Hidden { get; set; }

    [SinceVersion(0, 3, 0)]
    public string Label { get; set; } = string.Empty;

    [SinceVersion(0, 3, 0)]
    public string UnitLabel { get; set; } = string.Empty;

    private Color _color = Color.white;

    [SinceVersion(0, 3, 0)]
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

    [SinceVersion(0, 3, 0)]
    public Color MutedColor
    {
        get
        {
            _mutedColor ??= Color.Muted();
            return _mutedColor.Value;
        }
    }
}

[SinceVersion(0, 3, 0)]
[Serializable]
public class GraphException : Exception
{
    [SinceVersion(0, 3, 0)]
    public GraphException() { }

    [SinceVersion(0, 3, 0)]
    public GraphException(string message)
        : base(message) { }

    [SinceVersion(0, 3, 0)]
    public GraphException(string message, Exception inner)
        : base(message, inner) { }

#if !v1_7_OR_GREATER
    [SinceVersion(0, 3, 0)]
    protected GraphException(
        System.Runtime.Serialization.SerializationInfo info,
        System.Runtime.Serialization.StreamingContext context
    )
        : base(info, context) { }
#endif
}

#if DEBUG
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

    private readonly GraphRenderer _xAxisGraphRenderer = new([
        new() { Label = "Series 1", Color = ColorLibrary.BrickRed },
        new() { Label = "Series 2", Color = ColorLibrary.Mustard },
    ])
    {
        ShowNegativeValues = true,
        XAxisLabelFormatter = i => $"Day {i + 1}",
    };
    private readonly float[][] _xAxisData =
    [
        [.. Enumerable.Range(0, 60).Select(i => 0.4f * Mathf.Sin(i / 6f))],
        [.. Enumerable.Range(0, 60).Select(i => 0.2f * Mathf.Cos(i / 9f))],
    ];
    private readonly float[]?[] _xAxisTargetData =
    [
        [.. Enumerable.Repeat(-0.25f, 60)],
        null,
    ];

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
            new(
                "X axis (w/negative floats)",
                () =>
                {
                    _currentTab = 4;
                },
                _currentTab == 4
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

            case 4:
                _xAxisGraphRenderer.DrawGraph(inRect, _xAxisData, _xAxisTargetData);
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
        setValue(_xAxisGraphRenderer, value);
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
