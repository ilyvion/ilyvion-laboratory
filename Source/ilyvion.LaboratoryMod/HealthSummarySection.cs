// HealthSummarySection.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The part of the settings page that sums up the mods' health, with buttons that open the
/// <see cref="HealthWindow"/> and copy the problems.
/// </summary>
internal static class HealthSummarySection
{
    private const float ButtonHeight = 30f;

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
            mods.Any(health => health.Events.Count > 0)
            && DoButton(
                ref rect,
                LanguageData.Diagnostics.Settings.Copy.Self,
                LanguageData.Diagnostics.Settings.Copy.Tip
            )
        )
        {
            CopyToClipboard(DiagnosticsRegistry.FormatReport(mods, mod => mod.Name));
            Messages.Message(
                LanguageData.Diagnostics.Settings.Copy.Done,
                MessageTypeDefOf.TaskCompletion,
                historical: false
            );
        }
    }

    private static bool DoButton(ref Rect rect, string label, string tooltip)
    {
        var buttonRect = new Rect(rect.x, rect.y, rect.width, ButtonHeight);
        rect.yMin += ButtonHeight + HealthDisplay.Gap;
        TooltipHandler.TipRegion(buttonRect, tooltip);
        return Widgets.ButtonText(buttonRect, label);
    }
}
