// UpdateNotificationsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

// The game warns at startup about a class with a static texture field that lacks the attribute.
[StaticConstructorOnStartup]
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

    private static List<UpdateEntry> ComputeAllUpdates(
        IEnumerable<UpdateDef> defs,
        IEnumerable<UpdateEntry> externalEntries,
        ICollection<string> markedAsSeen,
        DateTime cutoffDate
    ) =>
        UpdateNotifications.FilterToShown(
            UpdateNotifications.ComputeAllEntries(defs, externalEntries),
            markedAsSeen,
            cutoffDate,
            mutedMods: []
        );

    [Test]
    public static void FilterToShownLeavesOutTheEntriesOfMutedMods()
    {
        var muted = MakeEntry("muted", new DateTime(2024, 1, 2)) with
        {
            SourcePackageId = "Author.Muted",
        };
        var other = MakeEntry("other", new DateTime(2024, 1, 1)) with
        {
            SourcePackageId = "Author.Other",
        };

        var result = UpdateNotifications.FilterToShown(
            [muted, other],
            [],
            DateTime.MinValue,
            [muted.MuteKey]
        );

        Expect.AreEqual("other", string.Join(",", result.Select(entry => entry.Key)));
    }

    [Test]
    public static void MuteKeyFollowsThePackageIdOverTheModName()
    {
        var entry = MakeEntry("a", new DateTime(2024, 1, 1));
        var withId = entry with { SourcePackageId = "Author.Mod" };

        Expect.AreEqual(entry.SourceModName, entry.MuteKey);
        Expect.AreEqual(
            withId.MuteKey,
            (withId with { SourcePackageId = "author.mod", SourceModName = "Renamed" }).MuteKey
        );
        Expect.IsTrue(withId.MuteKey != entry.MuteKey, "The package id is used");
    }

    [Test]
    public static void EntriesOfAChangeLogDefHaveItsPackageIdAndTheirVersion() =>
        WithChangeLogDef(
            "## [1.0.0] - 2025-01-01\n\n- Good.\n",
            (def, _) =>
            {
                var entry = UpdateNotifications.ComputeAllEntries([def], []).Single();

                Expect.AreEqual("ilyvion.laboratory", entry.SourcePackageId);
                Expect.AreEqual("1.0.0", entry.Version);
            }
        );

    [Test]
    public static void ComputeAllUpdatesFiltersOutEntriesMarkedAsSeen()
    {
        var seen = MakeEntry("seen", new DateTime(2024, 1, 1));
        var unseen = MakeEntry("unseen", new DateTime(2024, 1, 2));

        var result = ComputeAllUpdates([], [seen, unseen], ["seen"], DateTime.MinValue);

        Expect.AreEqual(1, result.Count);
        Expect.AreEqual("unseen", result[0].Key);
    }

    [Test]
    public static void ComputeAllUpdatesFiltersOutEntriesOlderThanCutoff()
    {
        var old = MakeEntry("old", new DateTime(2020, 1, 1));
        var recent = MakeEntry("recent", new DateTime(2024, 1, 1));

        var result = ComputeAllUpdates([], [old, recent], [], new DateTime(2023, 1, 1));

        Expect.AreEqual(1, result.Count);
        Expect.AreEqual("recent", result[0].Key);
    }

    [Test]
    public static void ComputeAllUpdatesFiltersOutEntriesWithNoContent()
    {
        var empty = MakeEntry("empty", new DateTime(2024, 1, 1), withContent: false);
        var withContent = MakeEntry("withContent", new DateTime(2024, 1, 2));

        var result = ComputeAllUpdates([], [empty, withContent], [], DateTime.MinValue);

        Expect.AreEqual(1, result.Count);
        Expect.AreEqual("withContent", result[0].Key);
    }

    [Test]
    public static void ComputeAllUpdatesSortsByDateDescending()
    {
        var oldest = MakeEntry("oldest", new DateTime(2022, 1, 1));
        var newest = MakeEntry("newest", new DateTime(2024, 1, 1));
        var middle = MakeEntry("middle", new DateTime(2023, 1, 1));

        var result = ComputeAllUpdates([], [oldest, newest, middle], [], DateTime.MinValue);

        Expect.IsTrue(result.Select(entry => entry.Key).ToList().Contains("newest"));
        Expect.AreEqual("newest", result[0].Key);
        Expect.AreEqual("middle", result[1].Key);
        Expect.AreEqual("oldest", result[2].Key);
    }

    /// <summary>
    /// Runs <paramref name="action"/> with a changelog-mode def that reads a temporary file holding
    /// <paramref name="changeLog"/>.
    /// </summary>
    private static void WithChangeLogDef(string changeLog, Action<UpdateDef, string> action)
    {
        var path = Path.Combine(Path.GetTempPath(), $"ilyvion-changelog-{Guid.NewGuid():N}.md");
        File.WriteAllText(path, changeLog);
        try
        {
            action(
                new UpdateDef
                {
                    defName = $"Test{Guid.NewGuid():N}",
                    mode = UpdateMode.ChangeLog,
                    changeLogPath = path,
                    modContentPack = LoadedModManager.RunningModsListForReading.First(m =>
                        m.PackageId == "ilyvion.laboratory"
                    ),
                },
                path
            );
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static int TimesLogged(LogMessageType type, string text) =>
        Log
            .Messages.Where(message =>
                message.type == type && message.text.Contains(text, StringComparison.Ordinal)
            )
            .Sum(message => message.repeats);

    // An invalid date used to throw on every GUI event of the main menu, hiding every mod's updates.
    [Test]
    [WarningsAllowed("'2025-02-30' isn't a valid yyyy-MM-dd date")]
    public static void AChangeLogSectionWithAnInvalidDateIsSkippedWithASingleWarning() =>
        WithChangeLogDef(
            "## [1.1.0] - 2025-02-30\n\n- Bad.\n\n## [1.0.0] - 2025-01-01\n\n- Good.\n",
            (def, _) =>
            {
                var other = MakeEntry("other", new DateTime(2024, 1, 1));

                for (var i = 0; i < 2; i++)
                {
                    var result = ComputeAllUpdates([def], [other], [], DateTime.MinValue);

                    Expect.AreEqual(2, result.Count);
                    Expect.AreEqual($"{def.defName}:1.0.0", result[0].Key);
                    Expect.AreEqual("other", result[1].Key);
                }

                Expect.AreEqual(1, TimesLogged(LogMessageType.Warning, def.defName));
            }
        );

    // A mistyped path used to leave the updates out without a trace in the log.
    [Test]
    [WarningsAllowed("there is no changelog file at")]
    public static void AMissingChangeLogIsLoggedWithItsPathAsASingleWarning() =>
        WithChangeLogDef(
            "",
            (def, path) =>
            {
                File.Delete(path);

                for (var i = 0; i < 2; i++)
                {
                    Expect.IsEmpty(UpdateNotifications.ComputeAllEntries([def], []));
                }

                Expect.AreEqual(1, TimesLogged(LogMessageType.Warning, def.defName));
                Expect.AreEqual(1, TimesLogged(LogMessageType.Warning, path));
            }
        );

    // An unreadable file used to throw on every GUI event of the main menu, hiding every mod's
    // updates.
    [Test]
    [ErrorsAllowed("Could not get the updates of")]
    public static void AnUnreadableChangeLogOnlyLosesItsOwnUpdatesWithASingleError() =>
        WithChangeLogDef(
            "## [1.0.0] - 2025-01-01\n\n- Good.\n",
            (def, path) =>
            {
                var other = MakeEntry("other", new DateTime(2024, 1, 1));

                using var exclusive = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.ReadWrite,
                    FileShare.None
                );
                _ = Expect.Throws<IOException>(
                    () => File.ReadAllText(path),
                    "The file can't be read"
                );

                for (var i = 0; i < 2; i++)
                {
                    List<UpdateEntry>? result = null;
                    try
                    {
                        result = ComputeAllUpdates([def], [other], [], DateTime.MinValue);
                    }
                    catch (IOException) { }

                    Expect.IsNotNull(result, "The other updates are still returned");
                    Expect.AreEqual(1, result!.Count);
                    Expect.AreEqual("other", result[0].Key);
                }

                Expect.AreEqual(1, TimesLogged(LogMessageType.Error, def.defName));
            }
        );

    /// <summary>
    /// Shows entries of any date, seen or not, and on dispose removes the sources registered since.
    /// </summary>
    private static StateRestorer IsolateUpdateSources()
    {
        var restorer = new StateRestorer();
        restorer.OnDispose(UpdateNotifications.InvalidateAllUpdatesCache);
        restorer.Set(
            () => UpdateNotifications.MarkedAsSeen,
            v => UpdateNotifications.MarkedAsSeen = v,
            []
        );
        restorer.Set(
            () => UpdateNotifications.CutoffDate,
            v => UpdateNotifications.CutoffDate = v,
            DateTime.MinValue
        );
        var sources = UpdateNotifications.ExternalSources;
        var count = sources.Count;
        restorer.OnDispose(() => sources.RemoveRange(count, sources.Count - count));
        UpdateNotifications.InvalidateAllUpdatesCache();
        return restorer;
    }

    private static List<UpdateEntry>? AllUpdatesOrNullIfItThrows()
    {
        try
        {
            return UpdateNotifications.AllUpdates;
        }
        catch (Exception e) when (e is InvalidOperationException or NullReferenceException)
        {
            return null;
        }
    }

    private static IEnumerable<UpdateEntry> ThrowingSource() =>
        throw new InvalidOperationException("Test exception");

    private static IEnumerable<UpdateEntry> SourceThrowingWhileEnumerated()
    {
        yield return MakeEntry("partial", new DateTime(2024, 1, 1));
        throw new InvalidOperationException("Test exception");
    }

    private static IEnumerable<UpdateEntry> NullSource() => null!;

    private static IEnumerable<UpdateEntry> SourceWithNullEntry() => [null!];

    private static void ExpectOnlyLosesItsOwnUpdates(Func<IEnumerable<UpdateEntry>> source)
    {
        using var restorer = IsolateUpdateSources();
        var name = $"{nameof(UpdateNotificationsTests)}.{source.Method.Name}";
        var timesLoggedBefore = TimesLogged(LogMessageType.Error, name);
        UpdateNotifications.RegisterUpdateSource(source);
        UpdateNotifications.RegisterUpdateSource(() =>
            [MakeEntry("other", new DateTime(2024, 1, 1))]
        );

        for (var i = 0; i < 2; i++)
        {
            UpdateNotifications.InvalidateAllUpdatesCache();
            var result = AllUpdatesOrNullIfItThrows();

            Expect.IsNotNull(result, "The other updates are still returned");
            Expect.IsTrue(result.Any(entry => entry.Key == "other"), "The other source is shown");
            Expect.IsFalse(result.Any(entry => entry.Key == "partial"), "The source is left out");
        }

        Expect.AreEqual(1, TimesLogged(LogMessageType.Error, name) - timesLoggedBefore);
    }

    // A source that failed used to throw on every GUI event of the main menu, hiding every mod's
    // updates.
    [Test]
    [ErrorsAllowed("Could not get the updates from")]
    public static void ASourceThatThrowsOnlyLosesItsOwnUpdatesWithASingleError() =>
        ExpectOnlyLosesItsOwnUpdates(ThrowingSource);

    [Test]
    [ErrorsAllowed("Could not get the updates from")]
    public static void ASourceThatThrowsWhileEnumeratedOnlyLosesItsOwnUpdatesWithASingleError() =>
        ExpectOnlyLosesItsOwnUpdates(SourceThrowingWhileEnumerated);

    [Test]
    [ErrorsAllowed("Could not get the updates from")]
    public static void ASourceThatReturnsNullOnlyLosesItsOwnUpdatesWithASingleError() =>
        ExpectOnlyLosesItsOwnUpdates(NullSource);

    [Test]
    [ErrorsAllowed("Could not get the updates from")]
    public static void ASourceWithANullEntryOnlyLosesItsOwnUpdatesWithASingleError() =>
        ExpectOnlyLosesItsOwnUpdates(SourceWithNullEntry);

    // The compiler's name for a lambda used to be logged, such as 'MyMod+<>c.<.ctor>b__0_0'.
    [Test]
    [ErrorsAllowed("Could not get the updates from")]
    public static void ALambdaThatThrowsIsNamedAfterTheMethodItIsWrittenIn()
    {
        const string message =
            $"Could not get the updates from {nameof(UpdateNotificationsTests)}.{nameof(ALambdaThatThrowsIsNamedAfterTheMethodItIsWrittenIn)}:";
        var timesLoggedBefore = TimesLogged(LogMessageType.Error, message);

        _ = new UpdateSource(() =>
            throw new InvalidOperationException("Test exception")
        ).GetEntriesOrNone();

        Expect.AreEqual(1, TimesLogged(LogMessageType.Error, message) - timesLoggedBefore);
    }

    // A source registered after the updates were first shown used to be ignored.
    [Test]
    public static void ASourceRegisteredAfterTheUpdatesWereReadIsIncluded()
    {
        using var restorer = IsolateUpdateSources();
        Expect.IsFalse(UpdateNotifications.AllUpdates.Any(entry => entry.Key == "late"));

        UpdateNotifications.RegisterUpdateSource(() =>
            [MakeEntry("late", new DateTime(2024, 1, 1))]
        );

        Expect.IsTrue(UpdateNotifications.AllUpdates.Any(entry => entry.Key == "late"));
    }

    // The updates used to stay in the previous language until the game was restarted.
    [Test]
    public static void UpdatesAreReadAgainWhenTheLanguageChanges()
    {
        using var restorer = IsolateUpdateSources();
        restorer.Set(
            () => UpdateNotifications._selectedUpdate,
            v => UpdateNotifications._selectedUpdate = v,
            null
        );
        var key = "original";
        UpdateNotifications.RegisterUpdateSource(() => [MakeEntry(key, new DateTime(2024, 1, 1))]);
        var original = UpdateNotifications.AllUpdates.Single(entry => entry.Key == key);
        UpdateNotifications._selectedUpdate = original;
        key = "translated";
        Expect.IsFalse(
            UpdateNotifications.AllUpdates.Any(entry => entry.Key == key),
            "The updates are cached"
        );

        restorer.Set(
            () => LanguageDatabase.activeLanguage,
            v => LanguageDatabase.activeLanguage = v,
            new LoadedLanguage("Testish")
        );

        Expect.IsTrue(UpdateNotifications.AllUpdates.Any(entry => entry.Key == key), "AllUpdates");
        Expect.IsTrue(UpdateNotifications.AllEntries.Any(entry => entry.Key == key), "AllEntries");
        Expect.IsTrue(UpdateNotifications._selectedUpdate == null, "The details are closed");
    }

    [Test]
    public static void RegisteringANullSourceThrows()
    {
        using var restorer = IsolateUpdateSources();

        _ = Expect.Throws<ArgumentNullException>(
            () => UpdateNotifications.RegisterUpdateSource(null!),
            "Null isn't registered"
        );
    }

    private static bool _drawingListing;
    private static bool _scrollToEnd;
    private static bool _listOverflows;
    private static float _lastScrollY;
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
        _lastScrollY = scrollPosition.y;
    }

    /// <summary>
    /// Draws the popup in a window for a few frames with <paramref name="entryCount"/> entries,
    /// whose keys are their indices, on a screen large enough to show it.
    /// </summary>
    private static IEnumerator DrawListing(int entryCount, bool scrollToEnd)
    {
        _scrollToEnd = scrollToEnd;
        yield return DrawPopup(
            [
                .. Enumerable
                    .Range(0, entryCount)
                    .Select(i =>
                        MakeEntry(
                            i.ToString(CultureInfo.InvariantCulture),
                            new DateTime(2024, 1, 31).AddDays(-i)
                        )
                    ),
            ],
            selected: null
        );
    }

    /// <summary>
    /// Draws the popup in a window for a few frames with <paramref name="entries"/>, and the details
    /// of <paramref name="selected"/> if it isn't null, on a screen large enough to show it.
    /// </summary>
    private static IEnumerator DrawPopup(List<UpdateEntry> entries, UpdateEntry? selected)
    {
        _drawnKeys.Clear();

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
            selected
        );
        UpdateNotifications.AllUpdatesCached = entries;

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

    private static UpdateEntry MakeLongEntry(string key) =>
        MakeEntry(key, new DateTime(2024, 1, 1)) with
        {
            ContentList =
            [
                new UpdateContentItem
                {
                    text = string.Join("\n", Enumerable.Repeat("- Line", 100)),
                },
            ],
        };

    // The details used to stay scrolled to where the previous update was.
    [Test]
    public static IEnumerator SelectingAnotherUpdateScrollsTheDetailsToTheTop()
    {
        var first = MakeLongEntry("first");
        var second = MakeLongEntry("second");

        _scrollToEnd = true;
        yield return DrawPopup([first, second], first);
        Expect.IsTrue(_lastScrollY > 0f, "The first update is scrolled down");

        _scrollToEnd = false;
        yield return DrawPopup([first, second], first);
        Expect.IsTrue(_lastScrollY > 0f, "The same update stays scrolled down");

        yield return DrawPopup([first, second], second);
        Expect.AreEqual(0f, _lastScrollY, "Scroll position of the second update");
    }

    private static string? _buttonToClick;

    private static void ClickButton(string label, ref bool __result) => Click(label, ref __result);

    private static void ClickIcon(string? tooltip, ref bool __result) =>
        Click(tooltip, ref __result);

    private static void Click(string? text, ref bool result)
    {
        if (_drawingListing && text != null && text == _buttonToClick)
        {
            _buttonToClick = null;
            result = true;
        }
    }

    /// <summary>
    /// Draws the popup with one entry and clicks the button whose label or tooltip has the given
    /// translation key.
    /// </summary>
    private static IEnumerator ClickInPopup(string key)
    {
        _buttonToClick = $"ilyvion.Laboratory.UpdateNotifications.{key}".Translate();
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
                postfix: new HarmonyMethod(typeof(UpdateNotificationsTests), nameof(ClickButton))
            )
        )
        using (
            new ScopedMethodHook(
                AccessTools.Method(
                    typeof(UpdateDetailsView),
                    nameof(UpdateDetailsView.DoIconButton)
                ),
                postfix: new HarmonyMethod(typeof(UpdateNotificationsTests), nameof(ClickIcon))
            )
        )
        {
            yield return DrawPopup([MakeEntry("0", new DateTime(2024, 1, 1))], selected: null);
        }

        Expect.IsTrue(_buttonToClick == null, "The button was found and clicked");
    }

    private static int _timesTurnedOff;

    private static StateRestorer PinPopup()
    {
        var restorer = new StateRestorer();
        restorer.Set(
            () => UpdateNotifications.HiddenForNow,
            v => UpdateNotifications.HiddenForNow = v,
            false
        );
        _timesTurnedOff = 0;
        restorer.Set(
            () => UpdateNotifications.TurnOffModUpdates,
            v => UpdateNotifications.TurnOffModUpdates = v,
            () => _timesTurnedOff++
        );
        return restorer;
    }

    // The close button used to turn the notifications of every mod off for good.
    [Test]
    public static IEnumerator ClosingThePopupOnlyHidesItForNow()
    {
        using var restorer = PinPopup();
        yield return ClickInPopup("HideForNow");

        Expect.AreEqual(0, _timesTurnedOff, "Times turned off");
        Expect.IsTrue(UpdateNotifications.HiddenForNow, "The popup is hidden");

        yield return DrawListing(entryCount: 1, scrollToEnd: false);

        Expect.AreEqual(0, _drawnKeys.Count, "Entries drawn while hidden");
    }

    [Test]
    public static IEnumerator ThePopupHasAButtonToTurnItOff()
    {
        using var restorer = PinPopup();
        yield return ClickInPopup("TurnOff.Label");

        Expect.AreEqual(1, _timesTurnedOff, "Times turned off");
    }

    [Test]
    public static IEnumerator ThePopupOpensTheListOfAllUpdates()
    {
        using var restorer = PinPopup();
        try
        {
            yield return ClickInPopup("AllUpdates");

            Expect.IsTrue(Find.WindowStack.IsOpen<UpdateHistoryWindow>(), "The list is open");
        }
        finally
        {
            _ = Find.WindowStack.TryRemove(typeof(UpdateHistoryWindow), doCloseSound: false);
        }
    }

    private static readonly List<string> _parsedTexts = [];

    private static void RecordParsedText(string text) => _parsedTexts.Add(text);

    // The Markdown used to be parsed again on every GUI event.
    [Test]
    public static IEnumerator DetailsParseEachTextOnlyOnce()
    {
        var selected = MakeEntry("selected", new DateTime(2024, 1, 1)) with
        {
            ContentList =
            [
                new UpdateContentItem { header = "A **header**", text = "Some *text*" },
                new UpdateContentItem { text = "> [!NOTE]\n> More text" },
            ],
        };

        _parsedTexts.Clear();
        using (
            new ScopedMethodHook(
                AccessTools.Method(typeof(MarkdownLite), nameof(MarkdownLite.ToBlocks)),
                prefix: new HarmonyMethod(
                    typeof(UpdateNotificationsTests),
                    nameof(RecordParsedText)
                )
            )
        )
        {
            yield return DrawPopup([selected], selected);
        }

        foreach (var text in new[] { "A **header**", "Some *text*", "> [!NOTE]\n> More text" })
        {
            Expect.AreEqual(1, _parsedTexts.Count(parsed => parsed == text), $"Parses of '{text}'");
        }
    }

    private static readonly HashSet<string> _drawnLabels = [];

    private static void RecordDrawnLabel(string label)
    {
        if (_drawingListing)
        {
            _ = _drawnLabels.Add(label);
        }
    }

    private static readonly AdmonitionKind[] _labeledAdmonitions =
    [
        AdmonitionKind.Note,
        AdmonitionKind.Tip,
        AdmonitionKind.Important,
        AdmonitionKind.Warning,
        AdmonitionKind.Caution,
    ];

    /// <summary>Draws the details of an entry with one admonition of each kind.</summary>
    private static IEnumerator DrawAdmonitions()
    {
        var selected = MakeEntry("selected", new DateTime(2024, 1, 1)) with
        {
            ContentList =
            [
                .. _labeledAdmonitions.Select(kind => new UpdateContentItem
                {
                    text = $"> [!{kind.ToString().ToUpperInvariant()}]\n> Quoted text",
                }),
            ],
        };

        _drawnLabels.Clear();
        using (
            new ScopedMethodHook(
                AccessTools.Method(
                    typeof(Widgets),
                    nameof(Widgets.Label),
                    [typeof(Rect), typeof(string)]
                ),
                prefix: new HarmonyMethod(
                    typeof(UpdateNotificationsTests),
                    nameof(RecordDrawnLabel)
                )
            )
        )
        {
            yield return DrawPopup([selected], selected);
        }

        Expect.IsTrue(_drawnLabels.Contains("Quoted text"), "The admonitions were drawn");
    }

    private const string AdmonitionKeys = "ilyvion.Laboratory.UpdateNotifications.Admonition.";

    // The labels used to be hardcoded in English. Drawing them once before replacing the
    // translations also catches labels that are kept in the language they were first drawn in.
    [Test]
    public static IEnumerator AdmonitionLabelsAreShownInThePlayersLanguage()
    {
        yield return DrawAdmonitions();

        using var restorer = new StateRestorer();
        foreach (var kind in _labeledAdmonitions)
        {
            restorer.SetTranslation(AdmonitionKeys + kind, $"Translated {kind}");
        }

        yield return DrawAdmonitions();

        foreach (var kind in _labeledAdmonitions)
        {
            Expect.IsTrue(
                _drawnLabels.Contains($"<b>Translated {kind}</b>"),
                $"The label of {kind} is translated"
            );
        }
    }

    [Test]
    public static void EveryAdmonitionLabelHasATranslation()
    {
        foreach (var kind in _labeledAdmonitions)
        {
            Expect.IsTrue((AdmonitionKeys + kind).CanTranslate(), $"{kind} has a translation");
        }
    }

    // The width of the details without and with their scroll bar.
    private const float DetailsWidth = 468f;
    private const float DetailsWidthWithScrollBar = 442f;

    private static Texture2D? _detailsImage;
    private static readonly HashSet<Rect> _detailsImageRects = [];

    private static void UseDetailsImage(ref Texture2D? __result)
    {
        if (_drawingListing)
        {
            __result = _detailsImage;
        }
    }

    private static void RecordDetailsImage(Rect position, Texture image)
    {
        if (_drawingListing && ReferenceEquals(image, _detailsImage))
        {
            _ = _detailsImageRects.Add(position);
        }
    }

    /// <summary>
    /// Draws the details of an entry with only an image of the given size, and records where the
    /// image is drawn in <see cref="_detailsImageRects"/>.
    /// </summary>
    private static IEnumerator DrawDetailsImage(int width, int height)
    {
        var selected = MakeEntry("selected", new DateTime(2024, 1, 1)) with
        {
            ContentList = [new UpdateContentItem { image = "Some/Image" }],
        };

        using var restorer = PinPopup();
        _detailsImageRects.Clear();
        _detailsImage = new Texture2D(width, height);
        try
        {
            using (
                new ScopedMethodHook(
                    AccessTools.Method(typeof(LazyTexture), nameof(LazyTexture.Get)),
                    postfix: new HarmonyMethod(
                        typeof(UpdateNotificationsTests),
                        nameof(UseDetailsImage)
                    )
                )
            )
            using (
                new ScopedMethodHook(
                    AccessTools.Method(
                        typeof(GUI),
                        nameof(GUI.DrawTexture),
                        [typeof(Rect), typeof(Texture)]
                    ),
                    prefix: new HarmonyMethod(
                        typeof(UpdateNotificationsTests),
                        nameof(RecordDetailsImage)
                    )
                )
            )
            {
                yield return DrawPopup([selected], selected);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(_detailsImage);
            _detailsImage = null;
        }

        Expect.IsNotEmpty(_detailsImageRects, "The image was drawn");
    }

    // Images used to be stretched to the width of the details.
    [Test]
    public static IEnumerator AnImageThatFitsInTheDetailsKeepsItsSizeAndIsCentered()
    {
        yield return DrawDetailsImage(100, 40);

        foreach (var rect in _detailsImageRects)
        {
            Expect.AreEqual(new Vector2(100f, 40f), rect.size, "Size");
            Expect.IsTrue(
                Mathf.Abs(rect.center.x - (DetailsWidth / 2f)) <= 1f
                    || Mathf.Abs(rect.center.x - (DetailsWidthWithScrollBar / 2f)) <= 1f,
                $"{rect} is centered"
            );
        }
    }

    // Wide images used to be squeezed to the width of the details at their full height.
    [Test]
    public static IEnumerator AnImageWiderThanTheDetailsIsScaledDownInProportion()
    {
        yield return DrawDetailsImage(1000, 200);

        foreach (var rect in _detailsImageRects)
        {
            Expect.LessThanOrEqualTo(rect.xMax, DetailsWidth, "Right edge");
            Expect.GreaterThan(rect.width, 400f, "Width");
            Expect.LessThanOrEqualTo(Mathf.Abs(rect.height - (rect.width / 5f)), 1f, $"{rect}");
        }
    }

    // At the full width of the details, this image is too tall to fit without a scroll bar. At the
    // width that a scroll bar leaves, it fits without one.
    [Test]
    public static IEnumerator AnImageDoesNotChangeSizeWithTheScrollBar()
    {
        yield return DrawDetailsImage(1000, 1000);

        Expect.AreEqual(
            1,
            _detailsImageRects.Select(rect => rect.size).Distinct().Count(),
            $"Sizes in {string.Join(", ", _detailsImageRects)}"
        );
    }

    private sealed class ListingWindow(Action draw) : Window
    {
        public override void DoWindowContents(Rect inRect) => draw();
    }
}
