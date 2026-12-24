// UpdateHistoryWindowTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class UpdateHistoryWindowTests
{
    private const string Keys = "ilyvion.Laboratory.UpdateNotifications.";

    private static readonly DateTime _cutoff = new(2024, 1, 1);

    private static readonly UpdateEntry _unread = MakeEntry("unread", "Beta", 2024);
    private static readonly UpdateEntry _seen = MakeEntry("seen", "alpha", 2025);
    private static readonly UpdateEntry _old = MakeEntry("old", "Beta", 2020);

    private static int _timesSaved;

    private static UpdateEntry MakeEntry(string key, string mod, int year) =>
        new(
            key,
            mod,
            new DateTime(year, 6, 1),
            null,
            [new UpdateContentItem { text = $"Text of {key}" }],
            null,
            null,
            false
        );

    /// <summary>
    /// Pins the updates to <see cref="_unread"/>, <see cref="_seen"/> and <see cref="_old"/>, which
    /// is from before the cutoff, with no mod muted.
    /// </summary>
    private static StateRestorer PinUpdates()
    {
        var restorer = new StateRestorer();
        restorer.OnDispose(UpdateNotifications.InvalidateAllUpdatesCache);
        restorer.Set(
            () => UpdateNotifications.MarkedAsSeen,
            v => UpdateNotifications.MarkedAsSeen = v,
            [_seen.Key]
        );
        restorer.Set(
            () => UpdateNotifications.MutedMods,
            v => UpdateNotifications.MutedMods = v,
            []
        );
        restorer.Set(
            () => UpdateNotifications.CutoffDate,
            v => UpdateNotifications.CutoffDate = v,
            _cutoff
        );
        restorer.Set(
            () => UpdateNotifications.HiddenForNow,
            v => UpdateNotifications.HiddenForNow = v,
            true
        );
        restorer.Set(
            () => UpdateNotifications._selectedUpdate,
            v => UpdateNotifications._selectedUpdate = v,
            null
        );
        _timesSaved = 0;
        restorer.Set(
            () => UpdateNotifications.SaveSettings,
            v => UpdateNotifications.SaveSettings = v,
            () => _timesSaved++
        );
        var sources = UpdateNotifications.ExternalSources;
        var count = sources.Count;
        restorer.OnDispose(() => sources.RemoveRange(count, sources.Count - count));
        UpdateNotifications.RegisterUpdateSource(() => [_unread, _seen, _old]);
        return restorer;
    }

    private static bool IsShown(UpdateEntry entry) =>
        UpdateNotifications.AllUpdates.Any(other => other.Key == entry.Key);

    [Test]
    public static void GroupsAreSortedByModAndCountTheirUnreadEntries()
    {
        var groups = UpdateGroup.FromEntries(
            [_seen, _unread, _old],
            entry => entry == _unread,
            [_seen.MuteKey]
        );

        Expect.AreEqual("alpha,Beta", string.Join(",", groups.Select(group => group.ModName)));
        Expect.AreEqual(
            "unread,old",
            string.Join(",", groups[1].Entries.Select(entry => entry.Key))
        );
        Expect.AreEqual(0, groups[0].UnreadCount);
        Expect.AreEqual(1, groups[1].UnreadCount);
        Expect.IsTrue(groups[0].IsMuted, "alpha is muted");
        Expect.IsFalse(groups[1].IsMuted, "Beta is muted");
    }

    [Test]
    public static void TheWindowIncludesReadOldAndMutedUpdates()
    {
        using var restorer = PinUpdates();
        UpdateNotifications.SetMuted(_unread.MuteKey, muted: true);

        var keys = new UpdateHistoryWindow()
            .Groups.SelectMany(group => group.Entries)
            .Select(entry => entry.Key)
            .ToList();

        foreach (var entry in new[] { _unread, _seen, _old })
        {
            Expect.IsTrue(keys.Contains(entry.Key), $"{entry.Key} is listed");
            Expect.IsFalse(IsShown(entry), $"{entry.Key} is in the popup");
        }
    }

    [Test]
    public static void MutingHidesAModsUpdatesUntilItIsUnmuted()
    {
        using var restorer = PinUpdates();
        UpdateNotifications._selectedUpdate = _unread;
        Expect.IsTrue(IsShown(_unread), "Shown before");

        UpdateNotifications.SetMuted(_unread.MuteKey, muted: true);

        Expect.IsFalse(IsShown(_unread), "Shown while muted");
        Expect.IsTrue(UpdateNotifications._selectedUpdate == null, "The details are closed");
        Expect.IsTrue(UpdateNotifications.HiddenForNow, "Muting leaves the popup closed");
        Expect.AreEqual(1, _timesSaved, "Times saved");

        UpdateNotifications.SetMuted(_unread.MuteKey, muted: false);

        Expect.IsTrue(IsShown(_unread), "Shown after");
        Expect.IsFalse(UpdateNotifications.HiddenForNow, "Unmuting brings the popup back");
        Expect.AreEqual(2, _timesSaved, "Times saved");
    }

    [Test]
    public static void AReadUpdateCanBeMarkedAsUnread()
    {
        using var restorer = PinUpdates();
        Expect.IsFalse(IsShown(_seen), "Shown before");

        UpdateNotifications.SetSeen(_seen, seen: false);

        Expect.IsTrue(IsShown(_seen), "Shown after");
        Expect.IsFalse(UpdateNotifications.HiddenForNow, "The popup is back");
        Expect.AreEqual(1, _timesSaved, "Times saved");
    }

    [Test]
    public static void AnUpdateFromBeforeTheCutoffCountsAsRead()
    {
        using var restorer = PinUpdates();

        Expect.IsTrue(UpdateNotifications.IsUnread(_unread), "unread");
        Expect.IsFalse(UpdateNotifications.IsUnread(_seen), "seen");
        Expect.IsFalse(UpdateNotifications.IsUnread(_old), "old");
    }

    private static bool _drawing;
    private static string? _buttonToClick;
    private static readonly HashSet<string> _labels = [];

    private static void RecordLabel(string label)
    {
        if (_drawing)
        {
            _ = _labels.Add(label);
        }
    }

    private static void ClickButton(string label, ref bool __result)
    {
        if (_drawing && label == _buttonToClick)
        {
            _buttonToClick = null;
            __result = true;
        }
    }

    /// <summary>
    /// Draws the window's contents for a few frames with <paramref name="selected"/> selected,
    /// clicking the first button with the label <paramref name="buttonKey"/>, if any.
    /// </summary>
    private static IEnumerator Draw(UpdateEntry selected, string? buttonKey)
    {
        _labels.Clear();
        _buttonToClick = buttonKey == null ? null : (string)(Keys + buttonKey).Translate();
        UpdateNotifications._selectedUpdate = selected;
        var history = new UpdateHistoryWindow();
        var repaints = 0;
        var window = new DrawingWindow(
            history.InitialSize,
            rect =>
            {
                _drawing = true;
                try
                {
                    history.DoWindowContents(rect);
                }
                finally
                {
                    _drawing = false;
                }
                if (Event.current.type == EventType.Repaint)
                {
                    repaints++;
                }
            }
        );
        using (
            new ScopedMethodHook(
                AccessTools.Method(
                    typeof(Widgets),
                    nameof(Widgets.Label),
                    [typeof(Rect), typeof(string)]
                ),
                prefix: new HarmonyMethod(typeof(UpdateHistoryWindowTests), nameof(RecordLabel))
            )
        )
        using (
            new ScopedMethodHook(
                AccessTools.Method(
                    typeof(Widgets),
                    nameof(Widgets.ButtonText),
                    [
                        typeof(Rect),
                        typeof(string),
                        typeof(bool),
                        typeof(bool),
                        typeof(bool),
                        typeof(TextAnchor?),
                    ]
                ),
                postfix: new HarmonyMethod(typeof(UpdateHistoryWindowTests), nameof(ClickButton))
            )
        )
        {
            Find.WindowStack.Add(window);
            try
            {
                for (var frame = 0; frame < 300 && repaints < 3; frame++)
                {
                    yield return null;
                }
            }
            finally
            {
                _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
            }
        }

        Expect.IsTrue(repaints >= 3, "The window was drawn");
        Expect.IsTrue(_buttonToClick == null, "The button was found and clicked");
    }

    [Test]
    public static IEnumerator TheDetailsOfAReadUpdateCanBeReadAgain()
    {
        using var restorer = PinUpdates();
        yield return Draw(_seen, buttonKey: null);

        Expect.IsTrue(_labels.Contains("Text of seen"), "The text was drawn");
    }

    [Test]
    public static IEnumerator TheWindowsButtonMarksTheSelectedUpdateAsRead()
    {
        using var restorer = PinUpdates();
        yield return Draw(_unread, "MarkAsRead");

        Expect.IsTrue(UpdateNotifications.MarkedAsSeen.Contains(_unread.Key), "Marked");
        Expect.AreEqual(1, _timesSaved, "Times saved");
        Expect.IsTrue(_labels.Contains("Text of unread"), "The text stays open");
    }

    [Test]
    public static IEnumerator TheWindowsButtonMarksTheSelectedUpdateAsUnread()
    {
        using var restorer = PinUpdates();
        yield return Draw(_seen, "History.MarkAsUnread");

        Expect.IsFalse(UpdateNotifications.MarkedAsSeen.Contains(_seen.Key), "Marked");
    }

    // The groups are sorted by name, so alpha's button is the first.
    [Test]
    public static IEnumerator TheMuteButtonMutesItsMod()
    {
        using var restorer = PinUpdates();
        yield return Draw(_unread, "History.Mute");

        Expect.AreEqual("alpha", string.Join(",", UpdateNotifications.MutedMods));
    }

    private sealed class DrawingWindow(Vector2 size, Action<Rect> draw) : Window
    {
        public override Vector2 InitialSize => size;

        public override void DoWindowContents(Rect inRect) => draw(inRect);
    }
}
