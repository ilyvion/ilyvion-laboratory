// EarlierReportsHealthTab.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.Extensions;
using ilyvion.Laboratory.UI;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The health reports that were saved in earlier sessions of the game, to copy them. They cover all
/// mods, so they are only shown while all mods are selected.
/// </summary>
internal sealed class EarlierReportsHealthTab : HealthTab
{
    private const float RowHeight = 30f;
    private const float ButtonWidth = 120f;

    // The reports of earlier sessions don't change, so reading them once is enough.
    private IReadOnlyList<EarlierHealthReport> Reports =>
        field ??= SavedHealthReports.Current?.ReadEarlier() ?? [];

    public override string Title => LanguageData.Health.Tab.EarlierReports;

    public override bool Show => ShowsAllMods && Reports.Count > 0;

    internal override HealthReportSection? ReportSection => null;

    /// <summary>The time as it is shown, in the player's time zone.</summary>
    internal static string Format(DateTime sessionStart) =>
        sessionStart.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    public override void DoTabContents(Rect inRect)
    {
        using var scrollView = GUIScope.ScrollView(inRect.ContractedBy(10f), ScrollStatus);
        var remaining = scrollView.ViewRect;
        HealthDisplay.DrawText(ref remaining, LanguageData.Health.EarlierReports.Description);
        foreach (var report in Reports)
        {
            var row = remaining with { height = RowHeight };
            remaining.yMin += RowHeight + HealthDisplay.Gap;
            Widgets.DrawHighlightIfMouseover(row);

            var buttonRect = row.TakeRightPart(ButtonWidth);
            using (GUIScope.TextAnchor(TextAnchor.MiddleLeft))
            {
                Widgets.Label(
                    row,
                    (string)
                        LanguageData.Health.EarlierReports.SessionStart(Format(report.SessionStart))
                );
            }
            if (Widgets.ButtonText(buttonRect, LanguageData.Health.EarlierReports.Copy))
            {
                HealthSummarySection.CopyReport(report.Text);
            }
        }
        scrollView.Height = remaining.y;
    }
}
