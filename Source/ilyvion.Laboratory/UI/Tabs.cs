// Tabs.cs
// Copyright (c) 2022 bradson
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder
// Taken from
// <https://github.com/bbradson/Xenotype-Spawn-Control/blob/main/Source/ModSettingsWindow.cs>
// and adapted to my needs

namespace ilyvion.Laboratory.UI;

[SinceVersion(0, 10, 0)]
public abstract class Tab
{
    [SinceVersion(0, 10, 0)]
    public virtual string Title => GetType().Name;

    [SinceVersion(0, 10, 0)]
    public virtual bool Show => true;

    [SinceVersion(0, 10, 0)]
    public abstract void DoTabContents(Rect inRect);
}

[SinceVersion(0, 10, 0)]
public class TabRecord : Verse.TabRecord
{
    [SinceVersion(0, 10, 0)]
    public Tab Tab { get; }

    [SinceVersion(0, 10, 0)]
    public AccessTools.FieldRef<Tab> CurrentTab { get; }

    [SinceVersion(0, 10, 0)]
    public TabRecord(Tab tab, AccessTools.FieldRef<Tab> currentTab)
        : base(ValidateTabTitle(tab), null, null)
    {
        Tab = tab;
        CurrentTab = currentTab;
        clickedAction = () => CurrentTab() = Tab;
        selectedGetter = () => CurrentTab() == Tab;
    }

    private static string ValidateTabTitle(Tab tab) =>
        tab == null ? throw new ArgumentNullException(nameof(tab)) : tab.Title;
}
