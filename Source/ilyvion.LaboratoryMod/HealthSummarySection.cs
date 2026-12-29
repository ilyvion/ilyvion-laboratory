// HealthSummarySection.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The part of the settings page that sums up the mods' health, with buttons that open the
/// <see cref="HealthWindow"/>, copy the <see cref="HealthReport"/> and, with a
/// <see cref="LogPublisher"/>, share it.
/// </summary>
internal static class HealthSummarySection
{
    private const float ButtonHeight = 30f;

    // The vertical spacing of the listing that the rest of the settings page is in.
    private const float ButtonGap = 2f;

    /// <summary>
    /// Puts text on the clipboard. Tests substitute it, to leave the player's clipboard alone.
    /// </summary>
    internal static Action<string> CopyToClipboard { get; set; } =
        text => GUIUtility.systemCopyBuffer = text;

    internal static void Draw(Rect rect)
    {
        var mods = RunningModHealth.GetAll();

        HealthDisplay.DrawStatusText(
            ref rect,
            HealthDisplay.Worst(mods),
            HealthDisplay.Summarize(mods)
        );

        if (
            DoButton(
                ref rect,
                LanguageData.Health.Settings.Open.Self,
                LanguageData.Health.Settings.Open.Tip
            )
        )
        {
            HealthWindow.Open();
        }

        if (
            DoButton(
                ref rect,
                LanguageData.Health.Settings.Copy.Self,
                LanguageData.Health.Settings.Copy.Tip
            )
        )
        {
            CopyReport(RunningHealthReport.Create(mods));
        }

        if (
            LogPublisher.Current is { } publisher
            && DoButton(
                ref rect,
                LanguageData.Health.Settings.Share.Self,
                LanguageData.Health.Settings.Share.Tip(publisher.ModName)
            )
        )
        {
            publisher.Share(RunningHealthReport.Create(mods));
        }
    }

    /// <summary>Puts a health report on the clipboard and tells the player so.</summary>
    internal static void CopyReport(string report)
    {
        CopyToClipboard(report);
        Messages.Message(
            LanguageData.Health.Settings.Copy.Done,
            MessageTypeDefOf.TaskCompletion,
            historical: false
        );
    }

    private static bool DoButton(ref Rect rect, string label, string tooltip)
    {
        var buttonRect = new Rect(rect.x, rect.y, rect.width, ButtonHeight);
        rect.yMin += ButtonHeight + ButtonGap;
        TooltipHandler.TipRegion(buttonRect, tooltip);
        return Widgets.ButtonText(buttonRect, label);
    }
}
