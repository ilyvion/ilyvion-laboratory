// UpdateHistoryWindow.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory;

/// <summary>The updates of one mod, newest first.</summary>
internal sealed record UpdateGroup(
    string MuteKey,
    string ModName,
    List<UpdateEntry> Entries,
    int UnreadCount,
    bool IsMuted
)
{
    /// <summary>
    /// Groups <paramref name="entries"/> by mod, sorted by the mods' names. The entries of a group
    /// keep their order.
    /// </summary>
    public static List<UpdateGroup> FromEntries(
        IEnumerable<UpdateEntry> entries,
        Func<UpdateEntry, bool> isUnread,
        ICollection<string> mutedMods
    ) =>
        [
            .. entries
                .GroupBy(entry => entry.MuteKey)
                .Select(group => new UpdateGroup(
                    group.Key,
                    group.First().SourceModName,
                    [.. group],
                    group.Count(isUnread),
                    mutedMods.Contains(group.Key)
                ))
                .OrderBy(group => group.ModName, StringComparer.CurrentCultureIgnoreCase),
        ];
}

/// <summary>
/// Lists every update of every mod, including read, old and muted ones, with the details of the
/// selected one.
/// </summary>
internal sealed class UpdateHistoryWindow : Window
{
    private const float TitleHeight = 40f;
    private const float DetailsWidth = 500f;
    private const float ColumnGap = 12f;
    private const float GroupHeight = 32f;
    private const float EntryHeight = 28f;
    private const float EntryIndent = 26f;
    private const float MuteButtonWidth = 80f;
    private const float MarkButtonWidth = 130f;
    private const float StatusWidth = 80f;

    private static readonly Color UnreadColor = new(0.55f, 0.85f, 0.55f);

    private readonly ScrollViewStatus _listScrollStatus = new();
    private readonly UpdateDetailsView _detailsView = new();
    private readonly HashSet<string> _expandedGroups = [];

    private List<UpdateEntry>? _groupsComputedFor;
    private UpdateEntry? _selected;

    public override Vector2 InitialSize =>
        new(Mathf.Min(960f, Verse.UI.screenWidth), Mathf.Min(700f, Verse.UI.screenHeight));

    public UpdateHistoryWindow()
    {
        doCloseX = true;
        forcePause = true;
        absorbInputAroundWindow = true;

        // Reads the changelogs again, so that authors can check an edit by reopening the window.
        UpdateNotifications.InvalidateAllUpdatesCache();

        _selected =
            UpdateNotifications._selectedUpdate ?? UpdateNotifications.AllUpdates.FirstOrDefault();
        foreach (var group in Groups)
        {
            if (Groups.Count == 1 || (group.UnreadCount > 0 && !group.IsMuted))
            {
                _ = _expandedGroups.Add(group.MuteKey);
            }
        }
    }

    public static void Open()
    {
        if (!Find.WindowStack.IsOpen<UpdateHistoryWindow>())
        {
            Find.WindowStack.Add(new UpdateHistoryWindow());
        }
    }

    internal List<UpdateGroup> Groups
    {
        get
        {
            // AllUpdates is a new list after every change to what is read, muted or available.
            var updates = UpdateNotifications.AllUpdates;
            if (!ReferenceEquals(_groupsComputedFor, updates))
            {
                _groupsComputedFor = updates;
                field = UpdateGroup.FromEntries(
                    UpdateNotifications.AllEntries,
                    UpdateNotifications.IsUnread,
                    UpdateNotifications.MutedMods
                );
            }
            return field;
        }
    } = [];

    public override void DoWindowContents(Rect inRect)
    {
        using var font = GUIScope.Font(GameFont.Small);
        using (GUIScope.Font(GameFont.Medium))
        {
            Widgets.Label(
                new Rect(inRect.x, inRect.y, inRect.width, TitleHeight),
                LanguageData.UpdateNotifications.ModUpdates.Self
            );
        }
        inRect.yMin += TitleHeight;

        if (Groups.Count == 0)
        {
            Widgets.Label(inRect, LanguageData.UpdateNotifications.History.Empty);
            return;
        }

        DoList(
            new Rect(inRect.x, inRect.y, inRect.width - DetailsWidth - ColumnGap, inRect.height)
        );
        DoDetails(new Rect(inRect.xMax - DetailsWidth, inRect.y, DetailsWidth, inRect.height));
    }

    private void DoList(Rect rect)
    {
        using var scrollView = GUIScope.ScrollView(rect, _listScrollStatus);
        var width = scrollView.ViewRect.width;
        var curY = 0f;
        foreach (var group in Groups)
        {
            var isExpanded = _expandedGroups.Contains(group.MuteKey);
            if (!scrollView.CanCull(GroupHeight, curY))
            {
                DoGroupHeader(new Rect(0f, curY, width, GroupHeight), group, isExpanded);
            }
            curY += GroupHeight;

            if (!isExpanded)
            {
                continue;
            }
            foreach (var entry in group.Entries)
            {
                if (!scrollView.CanCull(EntryHeight, curY))
                {
                    DoEntry(
                        new Rect(EntryIndent, curY, width - EntryIndent, EntryHeight),
                        entry,
                        group.IsMuted
                    );
                }
                curY += EntryHeight;
            }
        }
        scrollView.Height = curY;
    }

    private void DoGroupHeader(Rect rect, UpdateGroup group, bool isExpanded)
    {
        Widgets.DrawHighlightIfMouseover(rect);

        var muteRect = new Rect(rect.xMax - MuteButtonWidth, rect.y + 3f, MuteButtonWidth, 26f);
        TooltipHandler.TipRegion(
            muteRect,
            group.IsMuted
                ? LanguageData.UpdateNotifications.History.Unmute.Tip
                : LanguageData.UpdateNotifications.History.Mute.Tip
        );
        if (
            Widgets.ButtonText(
                muteRect,
                group.IsMuted
                    ? LanguageData.UpdateNotifications.History.Unmute.Self
                    : LanguageData.UpdateNotifications.History.Mute.Self
            )
        )
        {
            UpdateNotifications.SetMuted(group.MuteKey, !group.IsMuted);
        }

        var iconRect = new Rect(rect.x + 2f, rect.y + 7f, 18f, 18f);
        GUI.DrawTexture(iconRect, isExpanded ? TexButton.Collapse : TexButton.Reveal);

        var statusRect = new Rect(muteRect.x - StatusWidth - 4f, rect.y, StatusWidth, rect.height);
        if (group.UnreadCount > 0 && !group.IsMuted)
        {
            DoStatus(
                statusRect,
                LanguageData.UpdateNotifications.History.UnreadCount(group.UnreadCount)
            );
        }

        var nameRect = new Rect(
            rect.x + EntryIndent,
            rect.y,
            statusRect.x - rect.x - EntryIndent,
            rect.height
        );
        using (
            GUIScope.Multiple(
                color: group.IsMuted ? Color.gray : Color.white,
                wordWrap: false,
                textAnchor: TextAnchor.MiddleLeft
            )
        )
        {
            Widgets.Label(nameRect, group.ModName.Truncate(nameRect.width));
        }

        if (Widgets.ButtonInvisible(new Rect(rect.x, rect.y, muteRect.x - rect.x, rect.height)))
        {
            _ = isExpanded
                ? _expandedGroups.Remove(group.MuteKey)
                : _expandedGroups.Add(group.MuteKey);
        }
    }

    private void DoEntry(Rect rect, UpdateEntry entry, bool isMuted)
    {
        if (entry.Important)
        {
            Widgets.DrawWindowBackgroundTutor(rect);
        }
        if (_selected?.Key == entry.Key)
        {
            Widgets.DrawHighlightSelected(rect);
        }
        else
        {
            Widgets.DrawHighlightIfMouseover(rect);
        }

        var labelRect = new Rect(rect.x + 6f, rect.y, rect.width - StatusWidth - 12f, rect.height);
        using (GUIScope.Multiple(wordWrap: false, textAnchor: TextAnchor.MiddleLeft))
        {
            Widgets.Label(labelRect, DescribeEntry(entry).Truncate(labelRect.width));
        }
        if (!isMuted && UpdateNotifications.IsUnread(entry))
        {
            DoStatus(
                new Rect(rect.xMax - StatusWidth - 6f, rect.y, StatusWidth, rect.height),
                LanguageData.UpdateNotifications.History.Unread
            );
        }

        if (Widgets.ButtonInvisible(rect))
        {
            _selected = entry;
        }
    }

    private static void DoStatus(Rect rect, string text)
    {
        using (
            GUIScope.Multiple(
                color: UnreadColor,
                wordWrap: false,
                textAnchor: TextAnchor.MiddleRight
            )
        )
        {
            Widgets.Label(rect, text);
        }
    }

    private void DoDetails(Rect rect)
    {
        Widgets.DrawMenuSection(rect);
        if (_selected is not { } entry)
        {
            using (GUIScope.TextAnchor(TextAnchor.MiddleCenter))
            {
                Widgets.Label(rect, LanguageData.UpdateNotifications.History.SelectUpdate);
            }
            return;
        }

        var inRect = rect.ContractedBy(16f);
        var headerRect = new Rect(inRect.x, inRect.y, inRect.width, 28f);
        var right = headerRect.xMax;
        // Updates from before the cutoff are never shown as unread, so marking them does nothing.
        if (UpdateNotifications.IsSinceCutoff(entry))
        {
            var isUnread = UpdateNotifications.IsUnread(entry);
            right -= MarkButtonWidth;
            if (
                Widgets.ButtonText(
                    new Rect(right, headerRect.y, MarkButtonWidth, headerRect.height),
                    isUnread
                        ? LanguageData.UpdateNotifications.MarkAsRead
                        : LanguageData.UpdateNotifications.History.MarkAsUnread
                )
            )
            {
                UpdateNotifications.SetSeen(entry, isUnread);
            }
        }
        right = UpdateDetailsView.DoLinkIcons(right, headerRect.y + 5f, entry);

        var titleRect = new Rect(
            headerRect.x,
            headerRect.y,
            right - headerRect.x - 4f,
            headerRect.height
        );
        using (GUIScope.Multiple(wordWrap: false, textAnchor: TextAnchor.MiddleLeft))
        {
            Widgets.Label(
                titleRect,
                $"{entry.SourceModName} {DescribeEntry(entry)}".Truncate(titleRect.width)
            );
        }

        inRect.yMin = headerRect.yMax + 8f;
        _detailsView.Draw(inRect, entry);
    }

    internal static string DescribeEntry(UpdateEntry entry)
    {
        var date = entry.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return entry.Version == null ? date : $"{entry.Version} ({date})";
    }
}
