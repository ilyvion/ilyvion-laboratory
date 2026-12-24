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
    private static Vector2 _updateScrollPosition;
    private static float _updateViewRectHeight;

    internal static List<UpdateEntry>? AllUpdatesCached { get; set; }

    /// <summary>
    /// Whether the update-notifications popup should be shown at all. Set by the hosting mod's
    /// settings - not for other mods to poke at directly, hence internal rather than public.
    /// </summary>
    internal static bool ShowModUpdates = true;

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
    /// Called after the player marks an entry as seen, so the hosting mod can persist
    /// <see cref="MarkedAsSeen"/>. Wired up by the hosting mod at startup.
    /// </summary>
    internal static Action? SaveSettings;

    /// <summary>
    /// Called when the player closes the popup with its close button, so the hosting mod can turn
    /// <see cref="ShowModUpdates"/> off and persist that. Wired up by the hosting mod at startup.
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
    public static void RegisterUpdateSource(Func<IEnumerable<UpdateEntry>> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ExternalSources.Add(new UpdateSource(source));
        InvalidateAllUpdatesCache();
    }

    public static List<UpdateEntry> AllUpdates =>
        AllUpdatesCached ??= ComputeAllUpdates(
            DefDatabase<UpdateDef>.AllDefsListForReading,
            ExternalSources.SelectMany(source => source.GetEntriesOrNone()),
            MarkedAsSeen,
            CutoffDate
        );

    /// <summary>
    /// Pure merge/filter/sort step, kept separate from <see cref="AllUpdates"/> so it's testable
    /// without <c>DefDatabase</c>/game state.
    /// </summary>
    internal static List<UpdateEntry> ComputeAllUpdates(
        IEnumerable<UpdateDef> defs,
        IEnumerable<UpdateEntry> externalEntries,
        ICollection<string> markedAsSeen,
        DateTime cutoffDate
    )
    {
        var entries = defs.SelectMany(def => def.ToUpdateEntriesOrNone()).Concat(externalEntries);

        var result = entries
            .Where(entry => !markedAsSeen.Contains(entry.Key))
            .Where(entry => entry.Date >= cutoffDate)
            .Where(entry => !entry.ContentList.NullOrEmpty())
            .OrderByDescending(entry => entry.Date)
            .ToList();

        return result;
    }

    public static void DoUpdateListing()
    {
        if (
            !ShowModUpdates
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
            DoLinkButton(
                CloseButtonRect(rect),
                TexButton.CloseXSmall,
                LanguageData.UpdateNotifications.TurnOff
            )
        )
        {
            _selectedUpdate = null;
            TurnOffModUpdates?.Invoke();
            return;
        }
        var inRect = rect.ContractedBy(16f);
        float curY = 0;
        var listing = new Listing_Standard();
        listing.Begin(inRect);

        _ = listing.Label(LanguageData.UpdateNotifications.ModUpdates);
        curY += Text.CalcHeight(LanguageData.UpdateNotifications.ModUpdates, inRect.width);

        listing.GapLine();
        curY += 12;

        DoUpdateSelections(new Rect(0, curY, inRect.width, inRect.height - curY));
        listing.End();

        MainMenuDrawer.DoExpansionIcons();

        if (_selectedUpdate != null)
        {
            DoSelectedUpdateInfo(_selectedUpdate);
        }
    }

    private static void RemoveSelection(string key)
    {
        MarkedAsSeen.Add(key);
        SaveSettings?.Invoke();
        InvalidateAllUpdatesCache();
    }

    /// <summary>
    /// Un-marks every entry the player has previously dismissed, so they show up in the popup
    /// again. Called from the hosting mod's settings window.
    /// </summary>
    internal static void UnmarkAllAsSeen()
    {
        MarkedAsSeen.Clear();
        InvalidateAllUpdatesCache();
    }

    /// <summary>
    /// Changes <see cref="CutoffDate"/>, and closes the details panel if the entry it shows is
    /// older than that. Called from the hosting mod's settings window.
    /// </summary>
    internal static void SetCutoffDate(DateTime cutoffDate)
    {
        CutoffDate = cutoffDate;
        if (_selectedUpdate?.Date < cutoffDate)
        {
            _selectedUpdate = null;
        }
        InvalidateAllUpdatesCache();
    }

    /// <summary>
    /// Forces <see cref="AllUpdates"/> to recompute on next access.
    /// </summary>
    internal static void InvalidateAllUpdatesCache() => AllUpdatesCached = null;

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
            if (highlight || _selectedUpdate == info)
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
            var currentIndex = AllUpdates.IndexOf(info);
            RemoveSelection(info.Key);
            _selectedUpdate =
                currentIndex >= 0 && currentIndex < AllUpdates.Count
                    ? AllUpdates[currentIndex]
                    : null;
        }
        var details = UpdateDetails.For(info);
        DoLinkIcons(rect, details);

        var flag = _updateViewRectHeight > inRect.height;
        var viewRect = new Rect(
            inRect.x,
            inRect.y,
            inRect.width - (flag ? 26f : 0f),
            _updateViewRectHeight
        );
        Widgets.BeginScrollView(inRect, ref _updateScrollPosition, viewRect);
        var listing = new Listing_Standard();
        var scrollRect = new Rect(viewRect.x, viewRect.y, viewRect.width, 999999f);
        listing.Begin(scrollRect);

        var bannerImage = details.Banner?.Get();
        if (bannerImage != null)
        {
            listing.DoImage(bannerImage);
            listing.GapLine();
        }
        DoUpdateContents(listing, details);

        _updateViewRectHeight = listing.CurHeight;
        listing.End();
        Widgets.EndScrollView();
    }

    private static void DoLinkIcons(Rect rect, UpdateDetails details)
    {
        foreach (var link in details.Links)
        {
            var icon = link.Icon == null ? Resources.UpdateHyperlink : link.Icon.Get();
            var iconRect = new Rect(
                rect.x + rect.width - (22f * (3 + link.Position)),
                rect.y + 4,
                18f,
                18f
            );
            if (DoLinkButton(iconRect, icon, link.Tooltip))
            {
                Application.OpenURL(link.Url);
            }
        }
    }

    private static bool DoLinkButton(Rect rect, Texture2D? icon, string? tooltip = null)
    {
        if (tooltip != null)
        {
            TooltipHandler.TipRegion(rect, tooltip);
        }
        return icon != null && Widgets.ButtonImage(rect, icon);
    }

    private static void DoUpdateContents(Listing_Standard listing, UpdateDetails details)
    {
        foreach (var item in details.Items)
        {
            if (item.Header is { } header)
            {
                listing.LabelBacked(header, Color.white, GameFont.Small);
            }
            if (item.Text != null)
            {
                listing.TextContent(item.Text);
            }
            var image = item.Image?.Get();
            if (image != null)
            {
                listing.DoImage(image);
            }
        }
    }

    private static Rect CloseButtonRect(Rect rect) =>
        new(rect.x + rect.width - 18f - 4f, rect.y + 4, 18f, 18f);

    private static bool CloseButtonFor(Rect rect) =>
        DoLinkButton(
            CloseButtonRect(rect),
            TexButton.CloseXSmall,
            LanguageData.UpdateNotifications.Close
        );

    private static bool MarkAsReadButtonFor(Rect rect) =>
        DoLinkButton(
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

    public static void DoImage(this Listing_Standard listing, Texture2D image)
    {
        var rect = listing.GetRect(image.height).Rounded();
        GUI.DrawTexture(rect, image);
        listing.Gap(4f);
    }
}
