// UpdateNotifications.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory;

/// <summary>
/// Drives the main menu's update-notifications popup: a small "what's new" listing box in the
/// bottom-left corner, and an expanded details panel for whichever entry is selected. Ported from
/// Tabula Rasa's <c>UpdateUtil</c>, generalized to work off <see cref="UpdateEntry"/> so entries
/// can come from more than one source (see <see cref="RegisterUpdateSource"/>).
/// </summary>
[SinceVersion(0, 23, 0)]
public static class UpdateNotifications
{
    internal static UpdateEntry? _selectedUpdate;
    private static readonly ScrollViewStatus _listScrollStatus = new();
    private static readonly UpdateDetailsView _detailsView = new();
    private static LoadedLanguage? _cachedForLanguage;
    private static List<UpdateEntry>? AllEntriesCached { get; set; }

    internal static List<UpdateEntry>? AllUpdatesCached { get; set; }

    /// <summary>
    /// Whether the update-notifications popup should be shown at all. Set by the hosting mod's
    /// settings - not for other mods to poke at directly, hence internal rather than public.
    /// </summary>
    internal static bool ShowModUpdates = true;

    /// <summary>
    /// Whether the player closed the popup, which hides it until the game restarts or the player
    /// makes updates show up in it again.
    /// </summary>
    internal static bool HiddenForNow;

    /// <summary>
    /// Keys (see <see cref="UpdateEntry.MuteKey"/>) of mods whose updates are left out of the
    /// popup. Persisted by the hosting mod's settings.
    /// </summary>
    internal static List<string> MutedMods = [];

    /// <summary>
    /// Keys (see <see cref="UpdateEntry.Key"/>) of entries the player has dismissed. Persisted by
    /// the hosting mod's settings.
    /// </summary>
    internal static List<string> MarkedAsSeen = [];

    /// <summary>
    /// Entries older than this are excluded from the popup. Set to "today" the first time this
    /// feature is ever loaded for a given install, so existing players aren't shown their entire
    /// update history at once; persisted by the hosting mod's settings from then on. Change it with
    /// <see cref="SetCutoffDate"/> once updates may have been shown.
    /// </summary>
    internal static DateTime CutoffDate = DateTime.MinValue;

    /// <summary>
    /// Called after the player marks an entry as seen or unseen, or mutes or unmutes a mod, so the
    /// hosting mod can persist <see cref="MarkedAsSeen"/> and <see cref="MutedMods"/>. Wired up by
    /// the hosting mod at startup.
    /// </summary>
    internal static Action? SaveSettings;

    /// <summary>
    /// Called when the player turns the popup off with its button for that, so the hosting mod can
    /// turn <see cref="ShowModUpdates"/> off and persist that. Wired up by the hosting mod at
    /// startup.
    /// </summary>
    internal static Action? TurnOffModUpdates;

    internal static readonly List<UpdateSource> ExternalSources = [];

    /// <summary>
    /// Registers an additional source of update entries, e.g. an adapter that reads another mod's
    /// own update-announcement defs. Called once per source by an integration, at any time. If the
    /// source throws, or returns null or a null entry, that is logged once and none of its entries
    /// are shown.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
    [SinceVersion(0, 23, 0)]
    public static void RegisterUpdateSource(Func<IEnumerable<UpdateEntry>> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ExternalSources.Add(new UpdateSource(source));
        InvalidateAllUpdatesCache();
    }

    /// <summary>
    /// The unread updates that the popup shows, newest first.
    /// </summary>
    [SinceVersion(0, 23, 0)]
    public static List<UpdateEntry> AllUpdates
    {
        get
        {
            InvalidateIfLanguageChanged();
            return AllUpdatesCached ??= FilterToShown(
                AllEntries,
                MarkedAsSeen,
                CutoffDate,
                MutedMods
            );
        }
    }

    /// <summary>
    /// Every update, newest first, including those that <see cref="AllUpdates"/> leaves out for
    /// being read, old or from a muted mod.
    /// </summary>
    internal static List<UpdateEntry> AllEntries
    {
        get
        {
            InvalidateIfLanguageChanged();
            return AllEntriesCached ??= ComputeAllEntries(
                DefDatabase<UpdateDef>.AllDefsListForReading,
                ExternalSources.SelectMany(source => source.GetEntriesOrNone())
            );
        }
    }

    /// <summary>
    /// Forgets the updates, and closes the details panel, if they were read in another language.
    /// The game creates new <see cref="LoadedLanguage"/>s each time it loads its languages.
    /// </summary>
    private static void InvalidateIfLanguageChanged()
    {
        var language = LanguageDatabase.activeLanguage;
        if (language == _cachedForLanguage)
        {
            return;
        }

        if (_cachedForLanguage != null)
        {
            _selectedUpdate = null;
            InvalidateAllUpdatesCache();
        }
        _cachedForLanguage = language;
    }

    /// <summary>
    /// Pure merge/sort step, kept separate from <see cref="AllEntries"/> so it's testable without
    /// <c>DefDatabase</c>/game state.
    /// </summary>
    internal static List<UpdateEntry> ComputeAllEntries(
        IEnumerable<UpdateDef> defs,
        IEnumerable<UpdateEntry> externalEntries
    ) =>
        [
            .. defs.SelectMany(def => def.ToUpdateEntriesOrNone())
                .Concat(externalEntries)
                .Where(entry => !entry.ContentList.NullOrEmpty())
                .OrderByDescending(entry => entry.Date),
        ];

    /// <summary>
    /// Pure filter step, kept separate from <see cref="AllUpdates"/> so it's testable without game
    /// state.
    /// </summary>
    internal static List<UpdateEntry> FilterToShown(
        IEnumerable<UpdateEntry> entries,
        ICollection<string> markedAsSeen,
        DateTime cutoffDate,
        ICollection<string> mutedMods
    ) =>
        [
            .. entries.Where(entry =>
                !markedAsSeen.Contains(entry.Key)
                && entry.Date >= cutoffDate
                && !mutedMods.Contains(entry.MuteKey)
            ),
        ];

    internal static bool IsSinceCutoff(UpdateEntry entry) => entry.Date >= CutoffDate;

    /// <summary>
    /// Whether the player has yet to read <paramref name="entry"/>, whether or not its mod is
    /// muted. Entries from before <see cref="CutoffDate"/> count as read.
    /// </summary>
    internal static bool IsUnread(UpdateEntry entry) =>
        IsSinceCutoff(entry) && !MarkedAsSeen.Contains(entry.Key);

    [SinceVersion(0, 23, 0)]
    public static void DoUpdateListing()
    {
        if (
            !ShowModUpdates
            || HiddenForNow
            || Verse.UI.screenHeight < 768
            || Verse.UI.screenWidth < 1366
            || AllUpdates.NullOrEmpty()
        )
        {
            return;
        }

        float height = 500;
        float width = 300;

        var rect = new Rect(8, Verse.UI.screenHeight - (height + 120), width, height);
        Widgets.DrawWindowBackground(rect);
        if (
            UpdateDetailsView.DoIconButton(
                CloseButtonRect(rect),
                TexButton.CloseXSmall,
                LanguageData.UpdateNotifications.HideForNow
            )
        )
        {
            _selectedUpdate = null;
            HiddenForNow = true;
            return;
        }
        var inRect = rect.ContractedBy(16f);
        float curY = 0;
        var listing = new Listing_Standard();
        listing.Begin(inRect);

        string title = LanguageData.UpdateNotifications.ModUpdates.WithUnread(AllUpdates.Count);
        _ = listing.Label(title);
        curY += Text.CalcHeight(title, inRect.width);

        listing.GapLine();
        curY += 12;

        const float ButtonHeight = 24f;
        const float ButtonGap = 4f;
        var listHeight = inRect.height - curY - ButtonHeight - ButtonGap;
        DoUpdateSelections(new Rect(0, curY, inRect.width, listHeight));
        DoPopupButtons(
            new Rect(0, inRect.height - ButtonHeight, inRect.width, ButtonHeight),
            ButtonGap
        );
        listing.End();

        MainMenuDrawer.DoExpansionIcons();

        if (_selectedUpdate != null)
        {
            DoSelectedUpdateInfo(_selectedUpdate);
        }
    }

    private static void DoPopupButtons(Rect rect, float gap)
    {
        var width = (rect.width - gap) / 2f;
        if (
            Widgets.ButtonText(
                new Rect(rect.x, rect.y, width, rect.height),
                LanguageData.UpdateNotifications.AllUpdates
            )
        )
        {
            UpdateHistoryWindow.Open();
        }

        var turnOffRect = new Rect(rect.x + width + gap, rect.y, width, rect.height);
        TooltipHandler.TipRegion(turnOffRect, LanguageData.UpdateNotifications.TurnOff.Self);
        if (Widgets.ButtonText(turnOffRect, LanguageData.UpdateNotifications.TurnOff.Label))
        {
            _selectedUpdate = null;
            TurnOffModUpdates?.Invoke();
        }
    }

    /// <summary>
    /// Turns the popup on or off. Turning it on also shows it again if the player closed it.
    /// </summary>
    internal static void SetShowModUpdates(bool value)
    {
        ShowModUpdates = value;
        if (value)
        {
            HiddenForNow = false;
        }
    }

    /// <summary>
    /// Marks <paramref name="entry"/> as seen or unseen, and closes the popup's details panel if it
    /// shows an entry that is now seen.
    /// </summary>
    internal static void SetSeen(UpdateEntry entry, bool seen)
    {
        _ = MarkedAsSeen.RemoveAll(key => key == entry.Key);
        if (seen)
        {
            MarkedAsSeen.Add(entry.Key);
            if (_selectedUpdate?.Key == entry.Key)
            {
                _selectedUpdate = null;
            }
        }
        else
        {
            HiddenForNow = false;
        }
        AllUpdatesCached = null;
        SaveSettings?.Invoke();
    }

    /// <summary>
    /// Leaves the updates of the mod with the given <see cref="UpdateEntry.MuteKey"/> out of the
    /// popup, or includes them again.
    /// </summary>
    internal static void SetMuted(string muteKey, bool muted)
    {
        _ = MutedMods.RemoveAll(key => key == muteKey);
        if (muted)
        {
            MutedMods.Add(muteKey);
            if (_selectedUpdate?.MuteKey == muteKey)
            {
                _selectedUpdate = null;
            }
        }
        else
        {
            HiddenForNow = false;
        }
        AllUpdatesCached = null;
        SaveSettings?.Invoke();
    }

    /// <summary>
    /// Un-marks every entry the player has previously dismissed, so they show up in the popup
    /// again. Called from the hosting mod's settings window.
    /// </summary>
    internal static void UnmarkAllAsSeen()
    {
        MarkedAsSeen.Clear();
        HiddenForNow = false;
        AllUpdatesCached = null;
    }

    /// <summary>
    /// Changes <see cref="CutoffDate"/>, and closes the details panel if the entry it shows is
    /// older than that. Called from the hosting mod's settings window.
    /// </summary>
    internal static void SetCutoffDate(DateTime cutoffDate)
    {
        if (cutoffDate < CutoffDate)
        {
            HiddenForNow = false;
        }
        CutoffDate = cutoffDate;
        if (_selectedUpdate?.Date < cutoffDate)
        {
            _selectedUpdate = null;
        }
        AllUpdatesCached = null;
    }

    /// <summary>
    /// Forces <see cref="AllUpdates"/> and <see cref="AllEntries"/> to be read from their sources
    /// again on next access.
    /// </summary>
    internal static void InvalidateAllUpdatesCache()
    {
        AllEntriesCached = null;
        AllUpdatesCached = null;
    }

    private static void DoUpdateSelections(Rect rect)
    {
        const float EntryHeight = 64f;
        const float EntryGap = 4f;

        using var scrollView = GUIScope.ScrollView(rect, _listScrollStatus);
        for (var i = 0; i < AllUpdates.Count; i++)
        {
            var entryRect = new Rect(
                0f,
                i * (EntryHeight + EntryGap),
                scrollView.ViewRect.width,
                EntryHeight
            );
            if (!scrollView.CanCull(entryRect.height, entryRect.y))
            {
                DoUpdateSelection(entryRect, AllUpdates[i], Mouse.IsOver(entryRect));
            }
            scrollView.Height = entryRect.yMax;
        }
    }

    private static void DoUpdateSelection(Rect rect, UpdateEntry info, bool highlight = false)
    {
        if (info.Important)
        {
            Widgets.DrawWindowBackgroundTutor(rect);
        }
        else
        {
            Widgets.DrawWindowBackground(rect);
            if (highlight || _selectedUpdate?.Key == info.Key)
            {
                GUI.DrawTexture(rect, TexUI.HighlightTex);
            }
        }
        if (Widgets.ButtonInvisible(rect))
        {
            _selectedUpdate = info;
        }
        var inRect = rect.ContractedBy(8);
        var listing = new Listing_Standard();

        listing.Begin(inRect);

        _ = listing.Label(info.SourceModName);
        _ = listing.Label(info.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        listing.End();
    }

    private static void DoSelectedUpdateInfo(UpdateEntry info)
    {
        float height = 500;
        float width = 500;

        var rect = new Rect(316, Verse.UI.screenHeight - (height + 120), width, height);
        Widgets.DrawWindowBackground(rect);
        var inRect = rect.ContractedBy(16);
        inRect.y += 12f;
        inRect.height -= 12f;
        if (CloseButtonFor(rect))
        {
            _selectedUpdate = null;
        }
        if (MarkAsReadButtonFor(rect))
        {
            var currentIndex = AllUpdates.FindIndex(entry => entry.Key == info.Key);
            SetSeen(info, seen: true);
            _selectedUpdate =
                currentIndex >= 0 && currentIndex < AllUpdates.Count
                    ? AllUpdates[currentIndex]
                    : null;
        }
        // The close and mark as read buttons are to the right of the links.
        _ = UpdateDetailsView.DoLinkIcons(rect.xMax - 44f, rect.y + 4, info);
        _detailsView.Draw(inRect, info);
    }

    private static Rect CloseButtonRect(Rect rect) =>
        new(rect.x + rect.width - 18f - 4f, rect.y + 4, 18f, 18f);

    private static bool CloseButtonFor(Rect rect) =>
        UpdateDetailsView.DoIconButton(
            CloseButtonRect(rect),
            TexButton.CloseXSmall,
            LanguageData.UpdateNotifications.Close
        );

    private static bool MarkAsReadButtonFor(Rect rect) =>
        UpdateDetailsView.DoIconButton(
            new Rect(rect.x + rect.width - 36f - 8f, rect.y + 4, 18f, 18f),
            Resources.UpdateMarkAsRead,
            LanguageData.UpdateNotifications.MarkAsRead
        );
}

/// <summary>
/// A source registered with <see cref="UpdateNotifications.RegisterUpdateSource"/>.
/// </summary>
internal sealed class UpdateSource(Func<IEnumerable<UpdateEntry>> getEntries)
{
    private bool _hasLoggedProblem;

    /// <summary>
    /// Gets the source's entries, or none if it throws, or returns null or a null entry. Logs the
    /// problem once.
    /// </summary>
    public List<UpdateEntry> GetEntriesOrNone()
    {
        try
        {
            var entries =
                getEntries() ?? throw new InvalidOperationException("The source returned null.");
            return
            [
                .. entries.Select(entry =>
                    entry
                    ?? throw new InvalidOperationException("The source returned a null entry.")
                ),
            ];
        }
#pragma warning disable CA1031 // Do not catch general exception types - one mod's source must not hide every other mod's updates
        catch (Exception e)
#pragma warning restore CA1031
        {
            if (!_hasLoggedProblem)
            {
                _hasLoggedProblem = true;
                var method = getEntries.Method;
                Logger.LogError(
                    $"Could not get the updates from {method.DeclaringType?.FullName}.{method.Name}:\n{e}"
                );
            }
            return [];
        }
    }
}

internal static class ListingStandardUpdateExtensions
{
    // GitHub's admonition types (https://github.com/orgs/community/discussions/16925), each with
    // an icon/color echoing the colored side-bar GitHub itself renders. AdmonitionKind.None (a
    // plain blockquote with no marker) uses GitHub's own muted quote-bar gray and no icon/label.
    private static readonly Dictionary<
        AdmonitionKind,
        (Texture2D? Icon, Color Color)
    > AdmonitionStyles = new()
    {
        [AdmonitionKind.None] = (null, new Color(0.545f, 0.576f, 0.62f)),
        [AdmonitionKind.Note] = (Resources.AdmonitionNote, new Color(0.345f, 0.651f, 1f)),
        [AdmonitionKind.Tip] = (Resources.AdmonitionTip, new Color(0.247f, 0.725f, 0.314f)),
        [AdmonitionKind.Important] = (Resources.AdmonitionImportant, new Color(0.737f, 0.549f, 1f)),
        [AdmonitionKind.Warning] = (Resources.AdmonitionWarning, new Color(0.824f, 0.6f, 0.133f)),
        [AdmonitionKind.Caution] = (Resources.AdmonitionCaution, new Color(0.973f, 0.318f, 0.286f)),
    };

    // The same color as MarkdownLite.CodeColorHex.
    private static readonly Color LinkColor = new Color32(0x8c, 0xaa, 0xee, 0xff);

    private const float BlockquoteBarWidth = 4f;
    private const float BlockquoteContentPadding = 8f;
    private const float BlockquoteIconSize = 16f;
    private const float BlockquoteIconGap = 6f;
    private const float BlockquoteTrailingGap = 8f;

    public static void TextContent(
        this Listing_Standard listing,
        List<MarkdownBlock> blocks,
        GameFont font = GameFont.Small
    )
    {
        Text.Font = font;
        foreach (var block in blocks)
        {
            if (block.IsBlockquote)
            {
                listing.Blockquote(block.Admonition, block.Text);
            }
            else
            {
                GUI.color = Color.white;
                var height = Text.CalcHeight(block.RichText, listing.ColumnWidth);
                LabelWithLinks(listing.GetRect(height), block.Text);
                listing.Gap(listing.verticalSpacing);
            }
        }
        Text.Font = GameFont.Small;
    }

    /// <summary>
    /// Draws <paramref name="text"/> with its links underlined. Clicking a link opens its URL.
    /// </summary>
    private static void LabelWithLinks(Rect rect, MarkdownText text)
    {
        Widgets.Label(rect, text.RichText);

        foreach (var link in text.Links)
        {
            var clicked = false;
            foreach (
                var linkRect in RichTextLayout.GetSpanRects(
                    rect,
                    text.RichText,
                    link.Start,
                    link.End
                )
            )
            {
                using (GUIScope.Color(LinkColor))
                {
                    Widgets.DrawLineHorizontal(linkRect.x, linkRect.yMax - 2f, linkRect.width);
                }
                TooltipHandler.TipRegion(linkRect, link.Url);
                clicked |= Widgets.ButtonInvisible(linkRect);
            }

            if (clicked)
            {
                Application.OpenURL(link.Url);
            }
        }
    }

    private static void Blockquote(
        this Listing_Standard listing,
        AdmonitionKind kind,
        MarkdownText body
    )
    {
        var (icon, color) = AdmonitionStyles[kind];
        var hasHeader = kind != AdmonitionKind.None;

        var contentWidth =
            listing.ColumnWidth - BlockquoteBarWidth - (BlockquoteContentPadding * 2);
        var headerHeight = hasHeader ? BlockquoteIconSize + BlockquoteContentPadding : 0f;
        var bodyText = hasHeader ? body : body.Italicized();
        var bodyHeight = Text.CalcHeight(bodyText.RichText, contentWidth);
        var totalHeight = headerHeight + bodyHeight + (BlockquoteContentPadding * 2);

        var outerRect = listing.GetRect(totalHeight).Rounded();

        GUI.color = new Color(color.r, color.g, color.b, 0.08f);
        GUI.DrawTexture(outerRect, BaseContent.WhiteTex);

        GUI.color = color;
        GUI.DrawTexture(
            new Rect(outerRect.x, outerRect.y, BlockquoteBarWidth, outerRect.height),
            BaseContent.WhiteTex
        );
        GUI.color = Color.white;

        var contentX = outerRect.x + BlockquoteBarWidth + BlockquoteContentPadding;
        var curY = outerRect.y + BlockquoteContentPadding;

        if (hasHeader)
        {
            var anchor = Text.Anchor;
            Text.Anchor = TextAnchor.MiddleLeft;
            var labelX = contentX;
            if (icon != null)
            {
                GUI.color = color;
                GUI.DrawTexture(
                    new Rect(contentX, curY, BlockquoteIconSize, BlockquoteIconSize),
                    icon
                );
                GUI.color = Color.white;
                labelX += BlockquoteIconSize + BlockquoteIconGap;
            }
            GUI.color = color;
            Widgets.Label(
                new Rect(labelX, curY, contentX + contentWidth - labelX, BlockquoteIconSize),
                $"<b>{LanguageData.UpdateNotifications.Admonition(kind)}</b>"
            );
            GUI.color = Color.white;
            Text.Anchor = anchor;
            curY += headerHeight;
        }

        LabelWithLinks(new Rect(contentX, curY, contentWidth, bodyHeight), bodyText);

        listing.Gap(BlockquoteTrailingGap);
    }

    public static void LabelBacked(
        this Listing_Standard list,
        MarkdownText text,
        Color color,
        GameFont font = GameFont.Medium
    )
    {
        Text.Font = font;
        var anchor = Text.Anchor;
        Text.Anchor = TextAnchor.MiddleLeft;
        var height = Text.CalcHeight(text.RichText, list.ColumnWidth - 3f - 6f) + 6f;
        var rect = list.GetRect(height).Rounded();
        var backgroundColor = color;
        backgroundColor.r *= 0.25f;
        backgroundColor.g *= 0.25f;
        backgroundColor.b *= 0.25f;
        backgroundColor.a *= 0.2f;
        GUI.color = backgroundColor;
        var position = rect.ContractedBy(1f);
        position.yMax -= 2f;
        GUI.DrawTexture(position, BaseContent.WhiteTex);
        GUI.color = color;
        rect.xMin += 6f;
        LabelWithLinks(rect, text);
        GUI.color = Color.white;
        Text.Anchor = anchor;
        Text.Font = GameFont.Small;
    }

    /// <summary>
    /// Draws <paramref name="image"/> centered at its own size, or scaled down in proportion if it
    /// is wider than <paramref name="maxWidth"/>.
    /// </summary>
    public static void DoImage(this Listing_Standard listing, Texture2D image, float maxWidth)
    {
        var width = Mathf.Min(image.width, maxWidth);
        var row = listing.GetRect(image.height * (width / image.width));
        var rect = new Rect(row.x + ((row.width - width) / 2f), row.y, width, row.height);
        GUI.DrawTexture(rect.Rounded(), image);
        listing.Gap(4f);
    }
}
