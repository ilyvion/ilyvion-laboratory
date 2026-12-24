// TabView.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UI;

/// <summary>
/// Draws a row of <see cref="Tab"/>s with the contents of the selected one below it.
/// </summary>
[SinceVersion(0, 33, 0)]
public static class TabView
{
    /// <summary>The height of the tab row at the top of the rect given to <see cref="Draw"/>.</summary>
    public const float TabRowHeight = 31f;

    /// <summary>
    /// Draws the tabs whose <see cref="Tab.Show"/> is <see langword="true"/> at the top of
    /// <paramref name="inRect"/>, and the selected tab's contents in the rest of it. Clicking a tab
    /// selects it.
    /// </summary>
    /// <remarks>
    /// <see cref="Tab.DoTabContents"/> is called inside a widget group, with a rect that starts at
    /// (0, 0). No background is drawn behind the contents.
    /// </remarks>
    /// <param name="inRect">The rect for the tab row and the contents together.</param>
    /// <param name="tabs">The tabs, in the order they are drawn in.</param>
    /// <param name="currentTab">
    /// The selected tab. If it is <see langword="null"/>, hidden or not in <paramref name="tabs"/>,
    /// it is set to the first visible tab, or to <see langword="null"/> if there is none.
    /// </param>
    public static void Draw(Rect inRect, IReadOnlyList<Tab> tabs, ref Tab? currentTab)
    {
        if (tabs == null)
        {
            throw new ArgumentNullException(nameof(tabs));
        }

        List<Tab> visibleTabs = [.. tabs.Where(tab => tab.Show)];
        currentTab = SelectVisibleTab(visibleTabs, currentTab);
        if (currentTab == null)
        {
            return;
        }

        inRect.yMin += TabRowHeight;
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
            DrawTabRow(inRect, visibleTabs, ref currentTab);
        }
    }

    internal static Tab? SelectVisibleTab(List<Tab> visibleTabs, Tab? currentTab) =>
        currentTab != null && visibleTabs.Contains(currentTab)
            ? currentTab
            : visibleTabs.FirstOrDefault();

    private static void DrawTabRow(Rect contentRect, List<Tab> visibleTabs, ref Tab? currentTab)
    {
        List<Verse.TabRecord> records = [];
        foreach (var tab in visibleTabs)
        {
            records.Add(new Verse.TabRecord(tab.Title, null, tab == currentTab));
        }

        var clicked = TabDrawer.DrawTabs(contentRect, records);
        if (clicked != null)
        {
            currentTab = visibleTabs[records.IndexOf(clicked)];
        }
    }
}
