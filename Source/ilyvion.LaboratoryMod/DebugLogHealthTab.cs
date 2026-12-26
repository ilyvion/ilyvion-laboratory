// DebugLogHealthTab.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.UI;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Switches for the <see cref="IlyvionDebugLogCategories"/>, in dev mode. The categories don't
/// belong to a mod, so they are only shown while all mods are selected.
/// </summary>
internal sealed class DebugLogHealthTab : HealthTab
{
    private const float RowHeight = 28f;

    public override string Title => LanguageData.Health.Tab.DebugLog;

    public override bool Show => Prefs.DevMode && ShowsAllMods;

    internal override HealthReportSection? ReportSection => null;

    public override void DoTabContents(Rect inRect)
    {
        using var scrollView = GUIScope.ScrollView(inRect.ContractedBy(10f), ScrollStatus);
        var remaining = scrollView.ViewRect;
        HealthDisplay.DrawText(ref remaining, LanguageData.Health.DebugLog.Description);
        foreach (var category in IlyvionDebugLogCategories.Known)
        {
            var row = remaining with { height = RowHeight };
            remaining.yMin += RowHeight;
            Widgets.DrawHighlightIfMouseover(row);

            var wasEnabled = IlyvionDebugLogCategories.IsEnabled(category);
            var isEnabled = wasEnabled;
            Widgets.CheckboxLabeled(row, category, ref isEnabled);
            if (isEnabled == wasEnabled)
            {
                continue;
            }
            if (isEnabled)
            {
                IlyvionDebugLogCategories.Enable(category);
            }
            else
            {
                IlyvionDebugLogCategories.Disable(category);
            }
        }
        scrollView.Height = remaining.y;
    }
}
