// WidgetsWindow.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.BridgeTools;

/// <summary>A window with sample toggles, bars and a list with rows of different heights.</summary>
[StaticConstructorOnStartup]
internal sealed class WidgetsWindow : Window
{
    private const int ListRows = 100;
    private const float RowHeight = 30f;
    private const float Gap = 8f;

    private readonly ScrollViewStatus _scrollStatus = new();
    private readonly Dictionary<int, float> _rowHeights = [];
    private readonly CullingScrollList.RowDrawer<int> _drawRow = DrawRow;

    private static readonly Texture2D FillTexture = SolidColorMaterials.NewSolidColorTexture(
        new Color(0.2f, 0.6f, 0.9f)
    );
    private static readonly Texture2D BackTexture = SolidColorMaterials.NewSolidColorTexture(
        new Color(0.15f, 0.15f, 0.15f)
    );
    private static readonly Texture2D ExpectedTexture = SolidColorMaterials.NewSolidColorTexture(
        new Color(0.2f, 0.6f, 0.9f, 0.4f)
    );

    private SampleChoice _choice = SampleChoice.Sometimes;
    private bool _on = true;
    private bool _off;
    private bool _wrapped;
    private bool _cut = true;
    private bool _icon;
    private MultiCheckboxState _partial = MultiCheckboxState.Partial;

    public WidgetsWindow()
    {
        doCloseX = true;
        draggable = true;
    }

    private enum SampleChoice
    {
        Never,
        Sometimes,
        Often,
        Always,
    }

    public override Vector2 InitialSize => new(900f, 640f);

    public override void DoWindowContents(Rect inRect)
    {
        inRect.yMin += 20f;
        var left = new Rect(inRect.x, inRect.y, 480f, inRect.height);
        var right = new Rect(
            left.xMax + 20f,
            inRect.y,
            inRect.xMax - left.xMax - 20f,
            inRect.height
        );

        var y = left.y;
        DrawToggles(left.x, ref y, left.width);
        DrawBars(left.x, y, left.width);
        DrawList(right);
    }

    private void DrawToggles(float x, ref float y, float width)
    {
        IlyvionWidgets.EnumRow<SampleChoice>(
            new Rect(x, y, width, RowHeight),
            (cell, value) =>
            {
                var on = _choice == value;
                IlyvionWidgets.DrawToggle(cell, value.ToString(), ref on);
                if (on)
                {
                    _choice = value;
                }
            }
        );
        y += RowHeight + Gap;

        IlyvionWidgets.DrawToggle(
            new Rect(x, y, width, RowHeight),
            "On, with a tooltip",
            ref _on,
            "Sample tooltip"
        );
        y += RowHeight;
        IlyvionWidgets.DrawToggle(new Rect(x, y, width, RowHeight), "Off", ref _off);
        y += RowHeight;
        IlyvionWidgets.DrawToggle(
            new Rect(x, y, width, RowHeight),
            "Partly on group",
            _partial,
            on => _partial = on ? MultiCheckboxState.On : MultiCheckboxState.Off
        );
        y += RowHeight;
        IlyvionWidgets.DrawToggle(
            new Rect(x, y, width, RowHeight * 1.5f),
            "A very long label that doesn't fit on one line, so that it has to continue on the next line",
            ref _wrapped
        );
        y += RowHeight * 1.5f;
        IlyvionWidgets.DrawToggle(
            new Rect(x, y, width, RowHeight),
            "A very long label without word wrap, which has to be cut off before the checkbox at the end",
            ref _cut,
            wordWrap: false
        );
        y += RowHeight;
        var iconRow = new Rect(x, y, width, RowHeight);
        GUI.DrawTexture(
            new Rect(iconRow.xMax - 6f - 24f - 24f, iconRow.y + 3f, 24f, 24f),
            TexButton.Info
        );
        IlyvionWidgets.DrawToggle(
            iconRow,
            "With space kept for an icon",
            ref _icon,
            iconSpace: 24f
        );
        y += RowHeight + Gap;
    }

    private static void DrawBars(float x, float y, float width)
    {
        var barWidth = width - 100f;
        void Label(string text)
        {
            Widgets.Label(new Rect(x, y, 100f, 22f), text);
        }

        Label("Outline");
        var outline = new FillableBar(new Rect(x + 100f, y, barWidth, 22f));
        outline.Draw(0.5f, FillTexture, BackTexture);
        outline.DrawMark(0.75f);
        y += 30f;

        Label("Border");
        var max = FillableBar.MaxForTarget(10f, 6f);
        var border = new FillableBar(
            new Rect(x + 100f, y, barWidth, 22f),
            max,
            frame: BarFrame.Border
        );
        border.Draw(4f, FillTexture, expected: 2f, expectedTexture: ExpectedTexture);
        border.DrawMark(10f);
        border.DrawMark(3f);
        y += 30f;

        Label("None, RTL");
        var reversed = new FillableBar(
            new Rect(x + 100f, y, barWidth, 22f),
            direction: BarDirection.RightToLeft,
            frame: BarFrame.None
        );
        reversed.Draw(0.3f, FillTexture, BackTexture, 0.2f, ExpectedTexture);
        reversed.DrawMark(0.8f);
        y += 30f;

        Label("Up, down");
        var up = new FillableBar(
            new Rect(x + 100f, y, 30f, 100f),
            direction: BarDirection.BottomToTop
        );
        up.Draw(0.6f, FillTexture, BackTexture, 0.2f, ExpectedTexture);
        up.DrawMark(0.9f);
        var down = new FillableBar(
            new Rect(x + 150f, y, 30f, 100f),
            direction: BarDirection.TopToBottom,
            frame: BarFrame.Border
        );
        down.Draw(0.25f, FillTexture);
        down.DrawMark(0.5f);
    }

    private void DrawList(Rect rect)
    {
        var drawn = 0;
        var header = new Rect(rect.x, rect.y, rect.width, 24f);
        rect.yMin += 28f;
        Widgets.DrawMenuSection(rect);
        using (var scrollView = GUIScope.ScrollView(rect.ContractedBy(4f), _scrollStatus))
        {
            var cur = Vector2.zero;
            for (var i = 1; i <= ListRows; i++)
            {
                var row = CullingScrollList.DrawRow(
                    scrollView,
                    ref cur,
                    _rowHeights,
                    i,
                    i,
                    _drawRow
                );
                if (row is { } drawnRow)
                {
                    drawn++;
                    Widgets.DrawHighlightIfMouseover(drawnRow);
                }
            }
            scrollView.Height = cur.y;
        }
        Widgets.Label(header, $"Rows drawn: {drawn} of {ListRows}");
    }

    private static void DrawRow(int item, ref Vector2 cur, float width)
    {
        var lines = 1 + (item % 4);
        var text = string.Join(
            "\n",
            Enumerable.Range(1, lines).Select(line => $"Row {item}, line {line} of {lines}")
        );
        var height = Text.CalcHeight(text, width);
        Widgets.Label(new Rect(cur.x, cur.y, width, height), text);
        cur.y += height;
        Widgets.DrawLineHorizontal(cur.x, cur.y, width);
        cur.y += 4f;
    }
}
