using ilyvion.Laboratory;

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

    internal void SetShowModUpdates(bool value)
    {
        ShowModUpdatesOverride = value;
        UpdateNotifications.ShowModUpdates = value;
    }

    /// <summary>
    /// Forgets the player's own choice, so the default applies again.
    /// </summary>
    internal void ResetShowModUpdates()
    {
        ShowModUpdatesOverride = null;
        UpdateNotifications.ShowModUpdates = DefaultShowModUpdates;
    }

    internal void DoWindowContents(Rect inRect)
    {
        var listing = new Listing_Standard();
        listing.Begin(inRect);

        var showModUpdates = UpdateNotifications.ShowModUpdates;
        listing.CheckboxLabeled(
            "ilyvion.Laboratory.UpdateNotifications.Settings.ShowModUpdates".Translate(),
            ref showModUpdates,
            "ilyvion.Laboratory.UpdateNotifications.Settings.ShowModUpdates.Tip".Translate()
        );
        if (showModUpdates != UpdateNotifications.ShowModUpdates)
        {
            SetShowModUpdates(showModUpdates);
        }

        if (
            ButtonWithTooltip(
                listing,
                "ilyvion.Laboratory.UpdateNotifications.Settings.ResetShowModUpdates".Translate(),
                "ilyvion.Laboratory.UpdateNotifications.Settings.ResetShowModUpdates.Tip".Translate()
            )
        )
        {
            ResetShowModUpdates();
            Confirm(
                DefaultShowModUpdates
                    ? "ilyvion.Laboratory.UpdateNotifications.Settings.ResetShowModUpdates.DoneOn".Translate()
                    : "ilyvion.Laboratory.UpdateNotifications.Settings.ResetShowModUpdates.DoneOff".Translate()
            );
        }

        if (
            ButtonWithTooltip(
                listing,
                "ilyvion.Laboratory.UpdateNotifications.Settings.ShowAllOldUpdates".Translate(),
                "ilyvion.Laboratory.UpdateNotifications.Settings.ShowAllOldUpdates.Tip".Translate()
            )
        )
        {
            UpdateNotifications.SetCutoffDate(DateTime.MinValue);
            Confirm(
                "ilyvion.Laboratory.UpdateNotifications.Settings.ShowAllOldUpdates.Done".Translate()
            );
        }

        if (
            ButtonWithTooltip(
                listing,
                "ilyvion.Laboratory.UpdateNotifications.Settings.HideOldUpdates".Translate(),
                "ilyvion.Laboratory.UpdateNotifications.Settings.HideOldUpdates.Tip".Translate()
            )
        )
        {
            UpdateNotifications.SetCutoffDate(DateTime.Today);
            Confirm(
                "ilyvion.Laboratory.UpdateNotifications.Settings.HideOldUpdates.Done".Translate()
            );
        }

        if (
            ButtonWithTooltip(
                listing,
                "ilyvion.Laboratory.UpdateNotifications.Settings.UnmarkAllAsSeen".Translate(),
                "ilyvion.Laboratory.UpdateNotifications.Settings.UnmarkAllAsSeen.Tip".Translate()
            )
        )
        {
            UpdateNotifications.UnmarkAllAsSeen();
            Confirm(
                "ilyvion.Laboratory.UpdateNotifications.Settings.UnmarkAllAsSeen.Done".Translate()
            );
        }

        listing.End();
    }

    private static bool ButtonWithTooltip(Listing_Standard listing, string label, string tooltip)
    {
        var rect = listing.GetRect(30f);
        TooltipHandler.TipRegion(rect, tooltip);
        var clicked = Widgets.ButtonText(rect, label);
        listing.Gap(listing.verticalSpacing);
        return clicked;
    }

    // Not historical, so the message stays out of the current game's history.
    private static void Confirm(string text) =>
        Messages.Message(text, MessageTypeDefOf.TaskCompletion, historical: false);
}
