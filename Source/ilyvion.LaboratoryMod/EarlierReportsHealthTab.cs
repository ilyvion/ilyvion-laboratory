// EarlierReportsHealthTab.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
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

        string label = LanguageData.Health.EarlierReports.SessionStart(Format(report.SessionStart));
        var (labelRect, copyRect, shareRect) = Arrange(
            rect,
            label,
            copyLabel,
            publisher == null ? null : shareLabel
        );
        var bottom = Mathf.Max(labelRect.yMax, copyRect.yMax, shareRect.yMax);
        Widgets.DrawHighlightIfMouseover(rect with { yMax = bottom });
        rect.yMin = bottom + HealthDisplay.Gap;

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

    /// <summary>
    /// Where the parts of a report go at the top of <paramref name="rect"/>: the buttons to the right
    /// of the label, or below it if a word of the label, such as the date, doesn't fit beside them.
    /// </summary>
    /// <param name="rect">The space for the report and what follows it.</param>
    /// <param name="label">The text of the label.</param>
    /// <param name="copyLabel">The text of the button to copy the report.</param>
    /// <param name="shareLabel">
    /// The text of the button to share the report, or <see langword="null"/> without one, which makes
    /// its rect empty.
    /// </param>
    internal static (Rect Label, Rect Copy, Rect Share) Arrange(
        Rect rect,
        string label,
        string copyLabel,
        string? shareLabel
    )
    {
        var copyWidth = ButtonWidth(copyLabel);
        var shareWidth = shareLabel == null ? 0f : ButtonWidth(shareLabel);
        var buttonsWidth = copyWidth + (shareLabel == null ? 0f : HealthDisplay.Gap + shareWidth);
        var widestWord = label.Split(' ').Max(word => TextCache.Size(word).x);

        var labelRect = rect;
        labelRect.width -= buttonsWidth + HealthDisplay.Gap;
        var isBeside = labelRect.width >= widestWord;
        if (!isBeside)
        {
            labelRect.width = rect.width;
        }
        var textHeight = TextCache.Height(label, labelRect.width);
        labelRect.height = isBeside ? Mathf.Max(ButtonHeight, textHeight) : textHeight;

        var copyRect = new Rect(
            isBeside ? labelRect.xMax + HealthDisplay.Gap : rect.x,
            isBeside ? rect.y : labelRect.yMax,
            Mathf.Min(copyWidth, rect.width),
            ButtonHeight
        );
        if (shareLabel == null)
        {
            return (labelRect, copyRect, Rect.zero);
        }

        var shareRect = copyRect with { width = Mathf.Min(shareWidth, rect.width) };
        if (buttonsWidth <= rect.width)
        {
            shareRect.x = copyRect.xMax + HealthDisplay.Gap;
        }
        else
        {
            shareRect.y = copyRect.yMax + HealthDisplay.Gap;
        }
        return (labelRect, copyRect, shareRect);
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
