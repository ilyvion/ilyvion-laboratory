// IlyvionsLaboratorySettings.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.UI;

namespace ilyvion.LaboratoryMod;

internal sealed class IlyvionsLaboratorySettings : ModSettings
{
    /// <summary>
    /// Package id of Mlie's "Show Mod Updates" mod. While it is active, update notifications
    /// default to off, since that mod already shows mod updates.
    /// </summary>
    internal const string ShowModUpdatesModPackageId = "Mlie.ShowModUpdates";

    private const string ShowModUpdatesLabel = "showModUpdates";

    internal bool HasInitializedUpdateCutoff;

    /// <summary>
    /// The player's own choice for <see cref="UpdateNotifications.ShowModUpdates"/>, or
    /// <see langword="null"/> if they never changed it, in which case the default applies.
    /// </summary>
    internal bool? ShowModUpdatesOverride;

    /// <summary>
    /// The version mismatches the player doesn't want to be warned about again.
    /// </summary>
    internal List<AcknowledgedVersionMismatch> AcknowledgedVersionMismatches = [];

    internal bool ShowModUpdatesModActive = ModsConfig.ActiveModsInLoadOrder.Any(
        IsShowModUpdatesMod
    );

    /// <summary>
    /// Matches on <see cref="ModMetaData.PackageIdNonUnique"/>, which lacks the <c>_steam</c>
    /// postfix a Workshop copy's package id gets when a local copy of the mod is also installed.
    /// </summary>
    internal static bool IsShowModUpdatesMod(ModMetaData mod) =>
        string.Equals(
            mod.PackageIdNonUnique,
            ShowModUpdatesModPackageId,
            StringComparison.OrdinalIgnoreCase
        );

    internal bool DefaultShowModUpdates => !ShowModUpdatesModActive;

    public override void ExposeData()
    {
        base.ExposeData();

        ExposeShowModUpdates();
        Scribe_Collections.Look(
            ref UpdateNotifications.MarkedAsSeen,
            "updateNotificationsMarkedAsSeen"
        );
        UpdateNotifications.MarkedAsSeen ??= [];
        Scribe_Collections.Look(ref UpdateNotifications.MutedMods, "updateNotificationsMutedMods");
        UpdateNotifications.MutedMods ??= [];

        Scribe_Collections.Look(
            ref AcknowledgedVersionMismatches,
            "acknowledgedVersionMismatches",
            LookMode.Deep
        );
        AcknowledgedVersionMismatches ??= [];
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            _ = AcknowledgedVersionMismatches.RemoveAll(entry => entry is not { IsValid: true });
        }

        // Verse's ParseHelper has no built-in DateTime parser, so Scribe_Values.Look can't
        // round-trip a DateTime directly - scribe its ticks instead.
        var cutoffDateTicks = UpdateNotifications.CutoffDate.Ticks;
        Scribe_Values.Look(ref cutoffDateTicks, "updateNotificationsCutoffDate", 0L);
        UpdateNotifications.CutoffDate = new DateTime(cutoffDateTicks);

        Scribe_Values.Look(ref HasInitializedUpdateCutoff, "hasInitializedUpdateCutoff", false);
    }

    private void ExposeShowModUpdates()
    {
        // The value is only written when the player chose it, so an untouched setting keeps
        // following DefaultShowModUpdates as the Show Mod Updates mod is enabled or disabled.
        var hasOverride =
            Scribe.mode == LoadSaveMode.LoadingVars
                ? Scribe.loader.curXmlParent?[ShowModUpdatesLabel] != null
                : ShowModUpdatesOverride.HasValue;
        if (hasOverride)
        {
            var value = ShowModUpdatesOverride ?? DefaultShowModUpdates;
            Scribe_Values.Look(ref value, ShowModUpdatesLabel, forceSave: true);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                ShowModUpdatesOverride = value;
            }
        }
        else if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            ShowModUpdatesOverride = null;
        }

        UpdateNotifications.ShowModUpdates = ShowModUpdatesOverride ?? DefaultShowModUpdates;
    }

    internal bool IsAcknowledged(VersionMismatch mismatch) =>
        AcknowledgedVersionMismatches.Any(entry => entry.Matches(mismatch));

    internal void Acknowledge(IEnumerable<VersionMismatch> mismatches)
    {
        foreach (var mismatch in mismatches)
        {
            if (!IsAcknowledged(mismatch))
            {
                AcknowledgedVersionMismatches.Add(AcknowledgedVersionMismatch.From(mismatch));
            }
        }
    }

    internal void SetShowModUpdates(bool value)
    {
        ShowModUpdatesOverride = value;
        UpdateNotifications.SetShowModUpdates(value);
    }

    /// <summary>
    /// Forgets the player's own choice, so the default applies again.
    /// </summary>
    internal void ResetShowModUpdates()
    {
        ShowModUpdatesOverride = null;
        UpdateNotifications.SetShowModUpdates(DefaultShowModUpdates);
    }

    internal void DoWindowContents(Rect inRect)
    {
        var listing = new Listing_Standard();
        listing.Begin(inRect);

        if (
            ButtonWithTooltip(
                listing,
                LanguageData.UpdateNotifications.Settings.OpenHistory.Self,
                LanguageData.UpdateNotifications.Settings.OpenHistory.Tip
            )
        )
        {
            UpdateHistoryWindow.Open();
        }

        var showModUpdates = UpdateNotifications.ShowModUpdates;
        listing.CheckboxLabeled(
            LanguageData.UpdateNotifications.Settings.ShowModUpdates.Self,
            ref showModUpdates,
            LanguageData.UpdateNotifications.Settings.ShowModUpdates.Tip
        );
        if (showModUpdates != UpdateNotifications.ShowModUpdates)
        {
            SetShowModUpdates(showModUpdates);
        }

        if (
            ButtonWithTooltip(
                listing,
                LanguageData.UpdateNotifications.Settings.ResetShowModUpdates.Self,
                LanguageData.UpdateNotifications.Settings.ResetShowModUpdates.Tip
            )
        )
        {
            ResetShowModUpdates();
            Confirm(
                DefaultShowModUpdates
                    ? LanguageData.UpdateNotifications.Settings.ResetShowModUpdates.DoneOn
                    : LanguageData.UpdateNotifications.Settings.ResetShowModUpdates.DoneOff
            );
        }

        if (
            ButtonWithTooltip(
                listing,
                LanguageData.UpdateNotifications.Settings.ShowAllOldUpdates.Self,
                LanguageData.UpdateNotifications.Settings.ShowAllOldUpdates.Tip
            )
        )
        {
            UpdateNotifications.SetCutoffDate(DateTime.MinValue);
            Confirm(LanguageData.UpdateNotifications.Settings.ShowAllOldUpdates.Done);
        }

        if (
            ButtonWithTooltip(
                listing,
                LanguageData.UpdateNotifications.Settings.HideOldUpdates.Self,
                LanguageData.UpdateNotifications.Settings.HideOldUpdates.Tip
            )
        )
        {
            UpdateNotifications.SetCutoffDate(DateTime.Today);
            Confirm(LanguageData.UpdateNotifications.Settings.HideOldUpdates.Done);
        }

        if (
            ButtonWithTooltip(
                listing,
                LanguageData.UpdateNotifications.Settings.UnmarkAllAsSeen.Self,
                LanguageData.UpdateNotifications.Settings.UnmarkAllAsSeen.Tip
            )
        )
        {
            UpdateNotifications.UnmarkAllAsSeen();
            Confirm(LanguageData.UpdateNotifications.Settings.UnmarkAllAsSeen.Done);
        }

        listing.GapLine();

        if (
            ButtonWithTooltip(
                listing,
                LanguageData.VersionCheck.Settings.TurnedOffWarnings.Self,
                LanguageData.VersionCheck.Settings.TurnedOffWarnings.Tip,
                active: AcknowledgedVersionMismatches.Count > 0
            )
        )
        {
            Find.WindowStack.Add(new TurnedOffWarningsWindow(this));
        }

        listing.GapLine();
        listing.End();

        inRect.yMin += listing.CurHeight;
        HealthSummarySection.Draw(inRect);
    }

    private static bool ButtonWithTooltip(
        Listing_Standard listing,
        string label,
        string tooltip,
        bool active = true
    )
    {
        var rect = listing.GetRect(30f);
        TooltipHandler.TipRegion(rect, tooltip);
        bool clicked;
        // Widgets.ButtonText draws an inactive button like an active one.
        using (GUIScope.Color(active ? GUI.color : Color.gray))
        {
            clicked = Widgets.ButtonText(rect, label, active: active);
        }
        listing.Gap(listing.verticalSpacing);
        return clicked;
    }

    // Not historical, so the message stays out of the current game's history.
    private static void Confirm(string text) =>
        Messages.Message(text, MessageTypeDefOf.TaskCompletion, historical: false);
}
