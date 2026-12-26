// HealthWindow.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;
using ilyvion.Laboratory;
using ilyvion.Laboratory.Coroutines;
using ilyvion.Laboratory.UI;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Shows how the mods that use the Laboratory are doing: a list of the mods with their status, and
/// a tab for each subsystem that has something about the selected one. The game keeps running
/// behind it.
/// </summary>
internal sealed class HealthWindow : Window
{
    private const float TitleHeight = 40f;
    private const float ListWidth = 280f;
    private const float ColumnGap = 12f;
    private const float RowHeight = 30f;
    private const float RowPadding = 6f;
    private const float TabPadding = 10f;

    private readonly ScrollViewStatus _listScrollStatus = new();
    private IReadOnlyList<HealthTab> _tabs = HealthTab.CreateAll();
    private Tab? _currentTab;
    private readonly CacheMeter _cacheMeter = new(() => Environment.TickCount);

    // Tells when the game has loaded the mods again, which makes the selected one and what the tabs
    // know outdated.
    private List<ModContentPack> _knownMods = RunningModHealth.LaboratoryMods;

    private bool _allSelected = true;

    // Null for the events of no known mod. Only used while _allSelected is false.
    private ModContentPack? _selectedMod;

    public override Vector2 InitialSize =>
        new(Mathf.Min(960f, Verse.UI.screenWidth), Mathf.Min(700f, Verse.UI.screenHeight));

    public HealthWindow()
    {
        doCloseX = true;
        draggable = true;
        resizeable = true;
    }

    /// <summary>Opens the window, in place of one that is already open.</summary>
    internal static void Open() => Find.WindowStack.Add(new HealthWindow());

    // Measures coroutines and counts the use of caches while the window is open. If the player leaves
    // the game with it open, the measuring ends together with the game, and the counting soon after.
    public override void WindowUpdate()
    {
        base.WindowUpdate();
        _cacheMeter.KeepCurrent();
        if (CoroutineScheduler.GetCurrentScheduler() is { } scheduler)
        {
            scheduler.CostMeter ??= new CoroutineCostMeter(Stopwatch.GetTimestamp);
        }
    }

    public override void PostClose()
    {
        base.PostClose();
        _cacheMeter.Stop();
        if (CoroutineScheduler.GetCurrentScheduler() is { } scheduler)
        {
            scheduler.CostMeter = null;
        }
    }

    public override void DoWindowContents(Rect inRect)
    {
        using (GUIScope.Font(GameFont.Medium))
        {
            Widgets.Label(
                new Rect(inRect.x, inRect.y, inRect.width, TitleHeight),
                (string)LanguageData.Health.Title
            );
        }
        inRect.yMin += TitleHeight;

        if (_knownMods != RunningModHealth.LaboratoryMods)
        {
            _knownMods = RunningModHealth.LaboratoryMods;
            _tabs = HealthTab.CreateAll();
            _currentTab = null;
            Select(all: true, mod: null);
        }

        var mods = RunningModHealth.GetAll();
        DoList(inRect with { width = ListWidth }, mods);
        inRect.xMin += ListWidth + ColumnGap;
        DoDetails(inRect, mods);
    }

    private void DoList(Rect rect, List<ModHealth<ModContentPack>> mods)
    {
        Widgets.DrawMenuSection(rect);
        using var scrollView = GUIScope.ScrollView(rect.ContractedBy(1f), _listScrollStatus);
        var row = new Rect(0f, 0f, scrollView.ViewRect.width, RowHeight);
        if (
            DoRow(
                row,
                LanguageData.Health.AllMods,
                HealthDisplay.Worst(mods),
                selected: _allSelected
            )
        )
        {
            Select(all: true, mod: null);
        }
        row.y += RowHeight;

        foreach (var health in mods)
        {
            if (
                !scrollView.CanCull(RowHeight, row.y)
                && DoRow(
                    row,
                    health.Mod?.Name ?? LanguageData.Diagnostics.UnknownMod,
                    health.Status,
                    selected: !_allSelected && _selectedMod == health.Mod
                )
            )
            {
                Select(all: false, health.Mod);
            }
            row.y += RowHeight;
        }
        scrollView.Height = row.y;
    }

    /// <summary>
    /// Draws a row of the list and returns whether it was clicked.
    /// </summary>
    private static bool DoRow(Rect rect, string name, HealthStatus status, bool selected)
    {
        if (selected)
        {
            Widgets.DrawHighlightSelected(rect);
        }
        else
        {
            Widgets.DrawHighlightIfMouseover(rect);
        }
        TooltipHandler.TipRegion(rect, $"{name}\n\n{LanguageData.Health.Status(status)}");

        var iconRect = new Rect(
            rect.x + RowPadding,
            rect.y + ((rect.height - HealthDisplay.IconSize) / 2f),
            HealthDisplay.IconSize,
            HealthDisplay.IconSize
        );
        HealthDisplay.DrawIcon(iconRect, status);

        var labelRect = rect;
        labelRect.xMin = iconRect.xMax + RowPadding;
        labelRect.xMax -= RowPadding;
        using (GUIScope.Multiple(wordWrap: false, textAnchor: TextAnchor.MiddleLeft))
        {
            Widgets.Label(labelRect, name.Truncate(labelRect.width));
        }
        return Widgets.ButtonInvisible(rect);
    }

    internal void Select(bool all, ModContentPack? mod)
    {
        _allSelected = all;
        _selectedMod = mod;
        foreach (var tab in _tabs)
        {
            tab.ScrollToTop();
        }
    }

    private void DoDetails(Rect rect, List<ModHealth<ModContentPack>> mods)
    {
        var selected = _allSelected ? mods : mods.FindAll(health => health.Mod == _selectedMod);
        if (selected.Count == 0)
        {
            // The problems of no known mod are gone.
            Select(all: true, mod: null);
            selected = mods;
        }

        var status = HealthDisplay.Worst(selected);
        HealthDisplay.DrawStatusText(
            ref rect,
            status,
            _allSelected ? HealthDisplay.Summarize(selected) : LanguageData.Health.Status(status)
        );

        foreach (var tab in _tabs)
        {
            tab.SetMods(selected, _allSelected);
        }
        TabView.Draw(
            rect,
            _tabs,
            ref _currentTab,
            maxTabsPerRow: GetMaxTabsPerRow(rect.width),
            drawBackground: true
        );
    }

    /// <summary>How many tabs fit next to each other without cutting off a label.</summary>
    private int GetMaxTabsPerRow(float width)
    {
        using var font = GUIScope.Font(GameFont.Small);
        var widestLabel = _tabs
            .Where(tab => tab.Show)
            .Select(tab => Verse.Text.CalcSize(tab.Title).x)
            .DefaultIfEmpty(0f)
            .Max();
        // Each tab but the last one shares the overlap with the next.
        const float Overlap = TabDrawer.TabHoriztonalOverlap;
        var tabWidth = widestLabel + (2f * TabPadding);
        return Mathf.Max(1, Mathf.FloorToInt((width - Overlap) / (tabWidth - Overlap)));
    }
}
