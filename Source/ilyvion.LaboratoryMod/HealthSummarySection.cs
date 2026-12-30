// HealthSummarySection.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.UI;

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
            OpenHealthWindow();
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

        if (LogPublisher.Current is { } publisher)
        {
            var canShare = LogPublisher.IsLogFileWritten();
            if (
                DoButton(
                    ref rect,
                    LanguageData.Health.Settings.Share.Self,
                    canShare
                        ? publisher.WithPreviousLogWarning(
                            LanguageData.Health.Settings.Share.Tip(publisher.ModName)
                        )
                        : LanguageData.Health.Settings.Share.NoLogFile(publisher.ModName),
                    enabled: canShare
                )
            )
            {
                publisher.Share(RunningHealthReport.Create(mods));
            }
        }
    }

    /// <summary>
    /// Opens the health window. During a game, it closes the options and mod settings, which save
    /// when they close: they keep the game paused, and some of what the window shows is measured
    /// while the game runs.
    /// </summary>
    internal static void OpenHealthWindow()
    {
        if (Current.ProgramState == ProgramState.Playing)
        {
            _ = Find.WindowStack.TryRemove(typeof(Dialog_ModSettings), doCloseSound: false);
            _ = Find.WindowStack.TryRemove(typeof(Dialog_Options), doCloseSound: false);
        }
        HealthWindow.Open();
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

    private static bool DoButton(ref Rect rect, string label, string tooltip, bool enabled = true)
    {
        var buttonRect = new Rect(rect.x, rect.y, rect.width, ButtonHeight);
        rect.yMin += ButtonHeight + ButtonGap;
        TooltipHandler.TipRegion(buttonRect, tooltip);
        // Widgets.ButtonText draws an inactive button like an active one.
        using (GUIScope.Color(enabled ? GUI.color : Color.gray))
        {
            return Widgets.ButtonText(buttonRect, label, active: enabled);
        }
    }
}
