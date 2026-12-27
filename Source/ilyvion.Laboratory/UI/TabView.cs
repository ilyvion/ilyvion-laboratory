// TabView.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UI;

/// <summary>
/// Draws one or more rows of <see cref="Tab"/>s with the contents of the selected one below them.
/// </summary>
[SinceVersion(0, 33, 0)]
public static class TabView
{
    /// <summary>
    /// The height of each row of tabs at the top of the rect given to <see cref="Draw"/>.
    /// </summary>
    [SinceVersion(0, 33, 0)]
    public const float TabRowHeight = 31f;

    private const float TabPadding = 10f;

    private static readonly Color UnselectedLabelColor = new(0.6f, 0.6f, 0.6f);

    /// <summary>
    /// Draws the tabs whose <see cref="Tab.Show"/> is <see langword="true"/> at the top of
    /// <paramref name="inRect"/>, and the selected tab's contents in the rest of it. Clicking a tab
    /// selects it.
    /// </summary>
    /// <remarks>
    /// <see cref="Tab.DoTabContents"/> is called inside a widget group, with a rect that starts at
    /// (0, 0).
    /// </remarks>
    /// <param name="inRect">The rect for the tab rows and the contents together.</param>
    /// <param name="tabs">The tabs, in the order they are drawn in.</param>
    /// <param name="currentTab">
    /// The selected tab. If it is <see langword="null"/>, hidden or not in <paramref name="tabs"/>,
    /// it is set to the first visible tab, or to <see langword="null"/> if there is none.
    /// </param>
    /// <param name="maxTabsPerRow">
    /// The most tabs a row may hold. The visible tabs are spread evenly over as few rows as that
    /// allows. If there is more than one row, they fill the width of <paramref name="inRect"/>, and
    /// the labels of the unselected tabs are dimmed. By default, all tabs are in a single row.
    /// </param>
    /// <param name="drawBackground">
    /// Whether to draw a menu section behind the selected tab's contents.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="tabs"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="maxTabsPerRow"/> is less than 1.
    /// </exception>
    [SinceVersion(0, 33, 0)]
    public static void Draw(
        Rect inRect,
        IReadOnlyList<Tab> tabs,
        ref Tab? currentTab,
        int maxTabsPerRow = int.MaxValue,
        bool drawBackground = false
    )
    {
        ArgumentNullException.ThrowIfNull(tabs);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxTabsPerRow, 1);

        List<Tab> visibleTabs = [.. tabs.Where(tab => tab.Show)];
        currentTab = SelectVisibleTab(visibleTabs, currentTab);
        if (currentTab == null)
        {
            return;
        }

        var rowSizes = GetRowSizes(visibleTabs.Count, maxTabsPerRow);
        inRect.yMin += rowSizes.Count * TabRowHeight;
        if (drawBackground)
        {
            Widgets.DrawMenuSection(inRect);
        }

        try
        {
            using (GUIScope.WidgetGroup(inRect))
            {
                currentTab.DoTabContents(inRect.AtZero());
            }
        }
        finally
        {
            // Drawn after the contents, so that the selected tab covers the contents' top border,
            // and even if they throw, so that another tab can still be selected.
            DrawTabRows(inRect, visibleTabs, rowSizes, ref currentTab);
        }
    }

    /// <summary>
    /// How many of the visible tabs fit next to each other in <paramref name="width"/> without
    /// cutting off a label.
    /// </summary>
    internal static int GetMaxTabsPerRow(IReadOnlyList<Tab> tabs, float width)
    {
        using var font = GUIScope.Font(GameFont.Small);
        var widestLabel = tabs.Where(tab => tab.Show)
            .Select(tab => Verse.Text.CalcSize(tab.Title).x)
            .DefaultIfEmpty(0f)
            .Max();
        // Each tab but the last one shares the overlap with the next.
        const float Overlap = TabDrawer.TabHoriztonalOverlap;
        var tabWidth = widestLabel + (2f * TabPadding);
        return Mathf.Max(1, Mathf.FloorToInt((width - Overlap) / (tabWidth - Overlap)));
    }

    internal static Tab? SelectVisibleTab(List<Tab> visibleTabs, Tab? currentTab) =>
        currentTab != null && visibleTabs.Contains(currentTab)
            ? currentTab
            : visibleTabs.FirstOrDefault();

    /// <summary>The number of tabs in each row, from the top row to the bottom one.</summary>
    internal static List<int> GetRowSizes(int tabCount, int maxTabsPerRow)
    {
        List<int> rowSizes = [];
        if (tabCount > 0)
        {
            var rowCount = ((tabCount - 1) / maxTabsPerRow) + 1;
            for (var row = 0; row < rowCount; row++)
            {
                rowSizes.Add((tabCount / rowCount) + (row < tabCount % rowCount ? 1 : 0));
            }
        }

        return rowSizes;
    }

    // Vanilla's DrawTabs overload with a rows parameter puts every leftover tab in the top row,
    // which can exceed the most tabs a row may hold, so each row is drawn separately.
    private static void DrawTabRows(
        Rect contentRect,
        List<Tab> visibleTabs,
        List<int> rowSizes,
        ref Tab? currentTab
    )
    {
        List<Verse.TabRecord> records = [];
        foreach (var tab in visibleTabs)
        {
            records.Add(new Verse.TabRecord(tab.Title, null, tab == currentTab));
        }

        if (rowSizes.Count == 1)
        {
            SelectClicked(TabDrawer.DrawTabs(contentRect, records), ref currentTab);
            return;
        }

        // Vanilla marks the selected tab only by leaving out its bottom edge, which the next row
        // covers in every row but the bottom one.
        foreach (var record in records)
        {
            if (!record.Selected)
            {
                record.labelColor = UnselectedLabelColor;
            }
        }

        var rowRect = contentRect;
        rowRect.yMin -= (rowSizes.Count - 1) * TabRowHeight;
        Widgets.DrawMenuSection(rowRect with { yMax = contentRect.yMin });

        var firstInRow = 0;
        foreach (var rowSize in rowSizes)
        {
            var row = records.GetRange(firstInRow, rowSize);
            SelectClicked(TabDrawer.DrawTabs(rowRect, row, rowRect.width), ref currentTab);
            rowRect.yMin += TabRowHeight;
            firstInRow += rowSize;
        }

        void SelectClicked(Verse.TabRecord? clicked, ref Tab? selected)
        {
            if (clicked != null)
            {
                selected = visibleTabs[records.IndexOf(clicked)];
            }
        }
    }
}
