// EarlierReportsHealthTab.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.Extensions;
using ilyvion.Laboratory.UI;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The health reports that were saved in earlier sessions of the game, to copy them or, with a
/// <see cref="LogPublisher"/>, share them. They cover all mods, so they are only shown while all
/// mods are selected.
/// </summary>
internal sealed class EarlierReportsHealthTab : HealthTab
{
    private const float ButtonHeight = 30f;
    private const float ButtonPadding = 16f;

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
            DrawReport(ref remaining, report);
        }
        scrollView.Height = remaining.y;
    }

    private static void DrawReport(ref Rect rect, EarlierHealthReport report)
    {
        string copyLabel = LanguageData.Health.EarlierReports.Copy;
        string shareLabel = LanguageData.Health.EarlierReports.Share.Self;
        var publisher = LogPublisher.Current;

        var labelRect = rect;
        var shareRect = Rect.zero;
        if (publisher != null)
        {
            shareRect = labelRect.TakeRightPart(ButtonWidth(shareLabel));
            _ = labelRect.TakeRightPart(HealthDisplay.Gap);
        }
        var copyRect = labelRect.TakeRightPart(ButtonWidth(copyLabel));
        _ = labelRect.TakeRightPart(HealthDisplay.Gap);

        string label = LanguageData.Health.EarlierReports.SessionStart(Format(report.SessionStart));
        // In a narrow window, the text beside the buttons needs more than one line.
        labelRect.height = Mathf.Max(ButtonHeight, TextCache.Height(label, labelRect.width));
        copyRect.height = shareRect.height = ButtonHeight;
        Widgets.DrawHighlightIfMouseover(rect with { height = labelRect.height });
        rect.yMin += labelRect.height + HealthDisplay.Gap;

        using (GUIScope.TextAnchor(TextAnchor.MiddleLeft))
        {
            Widgets.Label(labelRect, label);
        }
        if (Widgets.ButtonText(copyRect, copyLabel))
        {
            HealthSummarySection.CopyReport(report.Text);
        }
        if (publisher != null)
        {
            var canShare = LogPublisher.IsLogFileWritten();
            TooltipHandler.TipRegion(
                shareRect,
                canShare
                    ? DescribeSharing(publisher)
                    : LanguageData.Health.EarlierReports.Share.NoLogFile(publisher.ModName)
            );
            if (IlyvionWidgets.DisableableButtonText(shareRect, shareLabel, enabled: canShare))
            {
                publisher.Share(report);
            }
        }
    }

    private static string DescribeSharing(LogPublisher publisher)
    {
        string text = LanguageData.Health.EarlierReports.Share.Tip(publisher.ModName);
        if (publisher.PreviousLogOptionKey is { } key && key.CanTranslate())
        {
            text +=
                "\n\n"
                + LanguageData.Health.EarlierReports.Share.TipPreviousLog((string)key.Translate());
        }
        return text;
    }

    private static float ButtonWidth(string label) =>
        TextCache.Size(label).x + (2f * ButtonPadding);
}
