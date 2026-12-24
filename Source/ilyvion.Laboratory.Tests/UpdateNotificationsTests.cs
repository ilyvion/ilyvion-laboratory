// UpdateNotificationsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class UpdateNotificationsTests
{
    [Test]
    public static void ConfigErrorsFlagsMissingDate()
    {
        var def = new UpdateDef { defName = "Test" };

        var errors = def.ConfigErrors().ToList();

        Expect.IsNotEmpty(errors);
        Expect.IsTrue(def.hasErrors);
    }

    [Test]
    public static void ConfigErrorsFlagsUnparseableDate()
    {
        var def = new UpdateDef { defName = "Test", date = "not-a-date" };

        var errors = def.ConfigErrors().ToList();

        Expect.IsNotEmpty(errors);
        Expect.IsTrue(def.hasErrors);
    }

    [Test]
    public static void ConfigErrorsAcceptsValidDate()
    {
        var def = new UpdateDef { defName = "Test", date = "2024-03-14" };

        var errors = def.ConfigErrors().ToList();

        Expect.IsEmpty(errors);
        Expect.IsFalse(def.hasErrors);
    }

    [Test]
    public static void ConfigErrorsSkipsDateValidationInChangeLogMode()
    {
        var def = new UpdateDef { defName = "Test", mode = UpdateMode.ChangeLog };

        var errors = def.ConfigErrors().ToList();

        Expect.IsEmpty(errors);
        Expect.IsFalse(def.hasErrors);
    }

    private static UpdateEntry MakeEntry(string key, DateTime date, bool withContent = true) =>
        new(
            key,
            "Test mod",
            date,
            null,
            withContent ? [new UpdateContentItem { text = "Something happened" }] : [],
            null,
            null,
            false
        );

    [Test]
    public static void ComputeAllUpdatesFiltersOutEntriesMarkedAsSeen()
    {
        var seen = MakeEntry("seen", new DateTime(2024, 1, 1));
        var unseen = MakeEntry("unseen", new DateTime(2024, 1, 2));

        var result = UpdateNotifications.ComputeAllUpdates(
            [],
            [seen, unseen],
            ["seen"],
            DateTime.MinValue
        );

        Expect.AreEqual(1, result.Count);
        Expect.AreEqual("unseen", result[0].Key);
    }

    [Test]
    public static void ComputeAllUpdatesFiltersOutEntriesOlderThanCutoff()
    {
        var old = MakeEntry("old", new DateTime(2020, 1, 1));
        var recent = MakeEntry("recent", new DateTime(2024, 1, 1));

        var result = UpdateNotifications.ComputeAllUpdates(
            [],
            [old, recent],
            [],
            new DateTime(2023, 1, 1)
        );

        Expect.AreEqual(1, result.Count);
        Expect.AreEqual("recent", result[0].Key);
    }

    [Test]
    public static void ComputeAllUpdatesFiltersOutEntriesWithNoContent()
    {
        var empty = MakeEntry("empty", new DateTime(2024, 1, 1), withContent: false);
        var withContent = MakeEntry("withContent", new DateTime(2024, 1, 2));

        var result = UpdateNotifications.ComputeAllUpdates(
            [],
            [empty, withContent],
            [],
            DateTime.MinValue
        );

        Expect.AreEqual(1, result.Count);
        Expect.AreEqual("withContent", result[0].Key);
    }

    [Test]
    public static void ComputeAllUpdatesSortsByDateDescending()
    {
        var oldest = MakeEntry("oldest", new DateTime(2022, 1, 1));
        var newest = MakeEntry("newest", new DateTime(2024, 1, 1));
        var middle = MakeEntry("middle", new DateTime(2023, 1, 1));

        var result = UpdateNotifications.ComputeAllUpdates(
            [],
            [oldest, newest, middle],
            [],
            DateTime.MinValue
        );

        Expect.IsTrue(result.Select(entry => entry.Key).ToList().Contains("newest"));
        Expect.AreEqual("newest", result[0].Key);
        Expect.AreEqual("middle", result[1].Key);
        Expect.AreEqual("oldest", result[2].Key);
    }

    private static bool _drawingListing;
    private static bool _scrollToEnd;
    private static bool _listOverflows;
    private static readonly HashSet<string> _drawnKeys = [];

    private static void RecordDrawnEntry(UpdateEntry info)
    {
        if (_drawingListing)
        {
            _ = _drawnKeys.Add(info.Key);
        }
    }

    private static void ScrollToEnd(Rect outRect, ref Vector2 scrollPosition, Rect viewRect)
    {
        if (!_drawingListing || viewRect.height <= outRect.height)
        {
            return;
        }

        _listOverflows = true;
        if (_scrollToEnd)
        {
            scrollPosition.y = viewRect.height - outRect.height;
        }
    }

    /// <summary>
    /// Draws the popup in a window for a few frames with <paramref name="entryCount"/> entries,
    /// whose keys are their indices, on a screen large enough to show it.
    /// </summary>
    private static IEnumerator DrawListing(int entryCount, bool scrollToEnd)
    {
        _drawnKeys.Clear();
        _scrollToEnd = scrollToEnd;

        using var restorer = new StateRestorer();
        restorer.OnDispose(UpdateNotifications.InvalidateAllUpdatesCache);
        restorer.Set(
            () => UpdateNotifications.ShowModUpdates,
            v => UpdateNotifications.ShowModUpdates = v,
            true
        );
        restorer.Set(
            () => UpdateNotifications._selectedUpdate,
            v => UpdateNotifications._selectedUpdate = v,
            null
        );
        UpdateNotifications.AllUpdatesCached =
        [
            .. Enumerable
                .Range(0, entryCount)
                .Select(i =>
                    MakeEntry(
                        i.ToString(CultureInfo.InvariantCulture),
                        new DateTime(2024, 1, 31).AddDays(-i)
                    )
                ),
        ];

        var repaints = 0;
        var window = new ListingWindow(() =>
        {
            var (screenWidth, screenHeight) = (Verse.UI.screenWidth, Verse.UI.screenHeight);
            (Verse.UI.screenWidth, Verse.UI.screenHeight) = (1920, 1080);
            _drawingListing = true;
            // The scroll view uses the height of the previous draw, so only the last draw counts.
            _listOverflows = false;
            try
            {
                UpdateNotifications.DoUpdateListing();
            }
            finally
            {
                _drawingListing = false;
                (Verse.UI.screenWidth, Verse.UI.screenHeight) = (screenWidth, screenHeight);
            }
            if (Event.current.type == EventType.Repaint)
            {
                repaints++;
            }
        });
        using (
            new ScopedMethodHook(
                AccessTools.Method(typeof(UpdateNotifications), "DoUpdateSelection"),
                prefix: new HarmonyMethod(
                    typeof(UpdateNotificationsTests),
                    nameof(RecordDrawnEntry)
                )
            )
        )
        using (
            new ScopedMethodHook(
                AccessTools.Method(typeof(Widgets), nameof(Widgets.BeginScrollView)),
                prefix: new HarmonyMethod(typeof(UpdateNotificationsTests), nameof(ScrollToEnd))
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

        Expect.IsTrue(repaints >= 3, "The popup was drawn");
    }

    // The popup used to show only the newest six entries, with nothing hinting at the rest.
    [Test]
    public static IEnumerator EveryEntryCanBeReachedByScrolling()
    {
        yield return DrawListing(entryCount: 20, scrollToEnd: false);

        Expect.IsTrue(_drawnKeys.Contains("0"), "The newest entry is shown first");

        yield return DrawListing(entryCount: 20, scrollToEnd: true);

        Expect.IsTrue(_drawnKeys.Contains("19"), "The oldest entry is shown at the end");
    }

    [Test]
    public static IEnumerator EntriesThatFitAreShownWithoutScrolling()
    {
        yield return DrawListing(entryCount: 6, scrollToEnd: false);

        Expect.AreEqual(6, _drawnKeys.Count, "Entries drawn");
        Expect.IsFalse(_listOverflows, "The list needs scrolling");
    }

    private sealed class ListingWindow(Action draw) : Window
    {
        public override void DoWindowContents(Rect inRect) => draw();
    }
}
