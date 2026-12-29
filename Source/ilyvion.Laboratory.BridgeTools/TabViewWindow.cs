// TabViewWindow.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.BridgeTools;

/// <summary>A window with a <see cref="TabView"/> of numbered tabs.</summary>
internal sealed class TabViewWindow : Window
{
    private readonly List<NumberedTab> _tabs;
    private readonly int _maxTabsPerRow;
    private Tab? _currentTab;

    public TabViewWindow(int tabCount, int maxTabsPerRow, int selectedTab)
    {
        doCloseX = true;
        _tabs = [.. Enumerable.Range(1, tabCount).Select(number => new NumberedTab(number))];
        _maxTabsPerRow = maxTabsPerRow;
        _currentTab = _tabs[selectedTab - 1];
    }

    public override Vector2 InitialSize => new(700f, 400f);

    public override void DoWindowContents(Rect inRect)
    {
        inRect.yMin += 30f;
        TabView.Draw(inRect, _tabs, ref _currentTab, _maxTabsPerRow);
    }

    private sealed class NumberedTab(int number) : Tab
    {
        public override string Title => $"Tab {number}";

        public override void DoTabContents(Rect inRect) =>
            Widgets.Label(inRect.ContractedBy(10f), $"Contents of tab {number}");
    }
}
