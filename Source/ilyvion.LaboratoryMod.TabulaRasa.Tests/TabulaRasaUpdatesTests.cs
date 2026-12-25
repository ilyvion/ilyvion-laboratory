// TabulaRasaUpdatesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using TabulaRasaMod = TabulaRasa.TabulaRasaMod;
using TabulaRasaUpdateDef = TabulaRasa.UpdateDef;
using TabulaRasaUpdateItem = TabulaRasa.UpdateItem;
using TabulaRasaUpdateLink = TabulaRasa.UpdateLink;
using TabulaRasaUpdateUtil = TabulaRasa.UpdateUtil;

namespace ilyvion.LaboratoryMod.TabulaRasa.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class TabulaRasaUpdatesTests
{
    private const string SettingsNoteKey =
        "ilyvion.Laboratory.UpdateNotifications.TabulaRasa.SettingsNote";

    private static bool _recording;
    private static int _entriesDrawn;
    private static readonly HashSet<string> _labels = [];

    private static void RecordTabulaRasaEntry()
    {
        if (_recording)
        {
            _entriesDrawn++;
        }
    }

    private static void RecordLabel(string label)
    {
        if (_recording)
        {
            _ = _labels.Add(label);
        }
    }

    private static TabulaRasaUpdateDef MakeDef() =>
        new()
        {
            defName = $"Test{Guid.NewGuid():N}",
            date = "2026/1/2",
            contentList = [new TabulaRasaUpdateItem { text = "Something happened" }],
            modContentPack = LoadedModManager.RunningModsListForReading.First(m =>
                m.PackageId == "ilyvion.laboratory"
            ),
        };

    /// <summary>
    /// Runs <paramref name="draw"/> in a window for a few frames, on a screen large enough for the
    /// update popups, recording the labels and the entries of Tabula Rasa's popup it draws.
    /// </summary>
    private static IEnumerator Draw(Action<Rect> draw)
    {
        _entriesDrawn = 0;
        _labels.Clear();

        var repaints = 0;
        var window = new DrawingWindow(rect =>
        {
            var (screenWidth, screenHeight) = (Verse.UI.screenWidth, Verse.UI.screenHeight);
            (Verse.UI.screenWidth, Verse.UI.screenHeight) = (1920, 1080);
            _recording = true;
            try
            {
                draw(rect);
            }
            finally
            {
                _recording = false;
                (Verse.UI.screenWidth, Verse.UI.screenHeight) = (screenWidth, screenHeight);
            }
            if (Event.current.type == EventType.Repaint)
            {
                repaints++;
            }
        });
        using (
            new ScopedMethodHook(
                AccessTools.Method(
                    typeof(TabulaRasaUpdateUtil),
                    nameof(TabulaRasaUpdateUtil.DoUpdateSelection)
                ),
                prefix: new HarmonyMethod(
                    typeof(TabulaRasaUpdatesTests),
                    nameof(RecordTabulaRasaEntry)
                )
            )
        )
        using (
            new ScopedMethodHook(
                AccessTools.Method(
                    typeof(Widgets),
                    nameof(Widgets.Label),
                    [typeof(Rect), typeof(string)]
                ),
                prefix: new HarmonyMethod(typeof(TabulaRasaUpdatesTests), nameof(RecordLabel))
            )
        )
        {
            Find.WindowStack.Add(window);
            try
            {
                for (var frame = 0; frame < 300 && repaints < 2; frame++)
                {
                    yield return null;
                }
            }
            finally
            {
                _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
            }
        }

        Expect.IsTrue(repaints >= 2, "The window was drawn");
    }

    private static IEnumerator DrawTabulaRasaPopup(bool showModUpdates)
    {
        using var restorer = new StateRestorer();
        restorer.Set(
            () => UpdateNotifications.ShowModUpdates,
            v => UpdateNotifications.ShowModUpdates = v,
            showModUpdates
        );
        restorer.Set(
            () => TabulaRasaMod.settings.modUpdates,
            v => TabulaRasaMod.settings.modUpdates = v,
            true
        );
        restorer.Set(
            () => TabulaRasaUpdateUtil.selectedUpdate,
            v => TabulaRasaUpdateUtil.selectedUpdate = v,
            null
        );
        restorer.Set(
            () => TabulaRasaUpdateUtil.allUpdatesCached,
            v => TabulaRasaUpdateUtil.allUpdatesCached = v,
            [MakeDef()]
        );

        yield return Draw(_ => TabulaRasaUpdateUtil.DoUpdateListing());
    }

    [Test]
    public static void TheIntegrationIsRecordedAsActive()
    {
        var integration = LoadedModManager
            .ModHandles.OfType<IlyvionMod>()
            .SelectMany(mod => mod.Integrations)
            .Single(integration => integration.PackageId == "neronix17.toolbox");

        Expect.AreEqual(ModIntegrationStatus.Active, integration.Status);
        Expect.IsTrue(
            Harmony.HasAnyPatches("ilyvion.LaboratoryMod.TabulaRasa"),
            "Patches under the integration's Harmony id"
        );
    }

    [Test]
    public static IEnumerator TabulaRasasPopupIsHiddenWhileOursIsOn()
    {
        yield return DrawTabulaRasaPopup(showModUpdates: true);

        Expect.AreEqual(0, _entriesDrawn, "Entries drawn by Tabula Rasa");
    }

    // Turning our notifications off covers Tabula Rasa's updates too, so its popup must not come
    // back in place of ours.
    [Test]
    public static IEnumerator TabulaRasasPopupIsHiddenWhileOursIsOff()
    {
        yield return DrawTabulaRasaPopup(showModUpdates: false);

        Expect.AreEqual(0, _entriesDrawn, "Entries drawn by Tabula Rasa");
    }

    [Test]
    public static void TabulaRasasUpdatesAreListedInOurPopup()
    {
        using var restorer = new StateRestorer();
        restorer.OnDispose(UpdateNotifications.InvalidateAllUpdatesCache);
        restorer.Set(
            () => UpdateNotifications.CutoffDate,
            v => UpdateNotifications.CutoffDate = v,
            DateTime.MinValue
        );
        restorer.Set(
            () => UpdateNotifications.MutedMods,
            v => UpdateNotifications.MutedMods = v,
            []
        );
        var def = MakeDef();
        DefDatabase<TabulaRasaUpdateDef>.Add(def);
        restorer.OnDispose(() => DefDatabase<TabulaRasaUpdateDef>.Remove(def));
        UpdateNotifications.InvalidateAllUpdatesCache();

        var entry = UpdateNotifications.AllUpdates.FirstOrDefault(entry =>
            entry.Key == "TabulaRasa:" + def.defName
        );

        Expect.IsNotNull(entry, "The update is listed");
        Expect.AreEqual(new DateTime(2026, 1, 2), entry.Date);
        Expect.AreEqual("Something happened", entry.ContentList[0].text);
        Expect.AreEqual("ilyvion.laboratory", entry.SourcePackageId);
    }

    /// <summary>
    /// Adds <paramref name="defs"/> to the game and gets the entries made from them,
    /// <paramref name="reads"/> times, reading the sources again each time. Returns the last ones.
    /// </summary>
    private static List<UpdateEntry> EntriesOf(int reads, params TabulaRasaUpdateDef[] defs)
    {
        using var restorer = new StateRestorer();
        restorer.OnDispose(UpdateNotifications.InvalidateAllUpdatesCache);
        foreach (var def in defs)
        {
            DefDatabase<TabulaRasaUpdateDef>.Add(def);
            restorer.OnDispose(() => DefDatabase<TabulaRasaUpdateDef>.Remove(def));
        }

        var keys = defs.Select(def => "TabulaRasa:" + def.defName).ToHashSet();
        List<UpdateEntry> entries = [];
        for (var i = 0; i < reads; i++)
        {
            UpdateNotifications.InvalidateAllUpdatesCache();
            entries = [.. UpdateNotifications.AllEntries.Where(entry => keys.Contains(entry.Key))];
        }
        return entries;
    }

    private static UpdateEntry EntryOf(TabulaRasaUpdateDef def)
    {
        var entries = EntriesOf(reads: 1, def);
        Expect.AreEqual(1, entries.Count, "Entries");
        return entries[0];
    }

    [Test]
    public static void TheFieldsOfAnUpdateAreKept()
    {
        var def = MakeDef();
        def.banner = "Some/Banner";
        def.linkUrl = "https://example.com/update";
        def.important = true;

        var entry = EntryOf(def);

        Expect.AreEqual(def.modContentPack.Name, entry.SourceModName);
        Expect.AreEqual("Some/Banner", entry.Banner);
        Expect.AreEqual("https://example.com/update", entry.LinkUrl);
        Expect.IsTrue(entry.Important, "Important");
        Expect.IsNull(entry.Links);

        def.important = false;

        Expect.IsFalse(EntryOf(def).Important, "Important");
    }

    [Test]
    public static void PlainTextContentBecomesOneItem()
    {
        var def = MakeDef();
        def.content = "Plain text";
        def.contentList = null;

        var item = EntryOf(def).ContentList.Single();

        Expect.AreEqual("Plain text", item.text);
        Expect.IsNull(item.header);
        Expect.IsNull(item.image);
    }

    [Test]
    public static void PlainTextContentComesBeforeTheContentList()
    {
        var def = MakeDef();
        def.content = "Plain text";
        def.contentList =
        [
            new TabulaRasaUpdateItem
            {
                header = "Header",
                image = "Some/Image",
                text = "First",
            },
            new TabulaRasaUpdateItem { text = "Second" },
        ];

        var items = EntryOf(def).ContentList;

        Expect.AreEqual("Plain text,First,Second", string.Join(",", items.Select(i => i.text)));
        Expect.AreEqual("Header", items[1].header);
        Expect.AreEqual("Some/Image", items[1].image);
    }

    [Test]
    public static void AnUpdateWithoutContentIsLeftOut()
    {
        var def = MakeDef();
        def.content = "";
        def.contentList = [];

        Expect.IsEmpty(EntriesOf(reads: 1, def));
    }

    [Test]
    public static void LinksAreKeptInOrder()
    {
        var def = MakeDef();
        def.links =
        [
            new TabulaRasaUpdateLink
            {
                linkLabel = "More",
                linkUrl = "https://example.com/more",
                linkTex = "Some/Icon",
            },
            new TabulaRasaUpdateLink { linkUrl = "https://example.com/other" },
        ];

        var links = EntryOf(def).Links;

        Expect.IsNotNull(links);
        Expect.AreEqual(2, links!.Count);
        Expect.AreEqual("More", links[0].linkLabel);
        Expect.AreEqual("https://example.com/more", links[0].linkUrl);
        Expect.AreEqual("Some/Icon", links[0].linkTex);
        Expect.IsNull(links[1].linkLabel);
        Expect.AreEqual("https://example.com/other", links[1].linkUrl);
        Expect.IsNull(links[1].linkTex);
    }

    [Test]
    public static void DatesWithLeadingZerosAreRead()
    {
        var def = MakeDef();
        def.date = "2026/01/02";

        Expect.AreEqual(new DateTime(2026, 1, 2), EntryOf(def).Date);
    }

    // These updates used to be left out without a trace, and Tabula Rasa's own popup is hidden.
    [Test]
    [WarningsAllowed("isn't a valid yyyy/M/d date", "date is not set")]
    public static void AnUpdateWithoutAValidDateIsLeftOutWithOneWarning()
    {
        var valid = MakeDef();
        var invalid = MakeDef();
        invalid.date = "2026-01-02";
        var missing = MakeDef();
        missing.date = null;

        List<UpdateEntry> entries = [];
        var warnings = LogCapture
            .Run(() => entries = EntriesOf(reads: 2, invalid, missing, valid))
            .Where(m => m.Type == LogType.Warning)
            .Select(m => m.Message)
            .ToList();

        Expect.AreEqual("TabulaRasa:" + valid.defName, entries.Single().Key);
        foreach (var (def, problem) in new[] { (invalid, "'2026-01-02'"), (missing, "not set") })
        {
            var ofDef = warnings
                .Where(m => m.Contains(def.defName, StringComparison.Ordinal))
                .ToList();
            Expect.AreEqual(1, ofDef.Count, $"Warnings for the date {def.date ?? "null"}");
            var warning = string.Join("\n", ofDef);
            Expect.IsTrue(warning.Contains(problem, StringComparison.Ordinal), warning);
            Expect.IsTrue(
                warning.Contains($"from {def.modContentPack.Name}", StringComparison.Ordinal),
                warning
            );
        }
    }

    /// <summary>
    /// Reads the updates of <paramref name="broken"/> and a valid def twice. Checks that only the
    /// valid one is listed, and returns the messages logged about <paramref name="broken"/>.
    /// </summary>
    private static List<string> MessagesWhenLeavingOut(TabulaRasaUpdateDef broken, LogType type)
    {
        var valid = MakeDef();

        List<UpdateEntry> entries = [];
        var messages = LogCapture
            .Run(() => entries = EntriesOf(reads: 2, broken, valid))
            .Where(m =>
                m.Type == type && m.Message.Contains(broken.defName, StringComparison.Ordinal)
            )
            .Select(m => m.Message)
            .ToList();

        Expect.AreEqual(
            "TabulaRasa:" + valid.defName,
            string.Join(",", entries.Select(entry => entry.Key)),
            "Updates listed"
        );
        return messages;
    }

    // The game sets no mod on a def that an XML patch adds.
    [Test]
    [WarningsAllowed("doesn't belong to a mod")]
    public static void AnUpdateWithoutAModIsLeftOutWithOneWarning()
    {
        var def = MakeDef();
        def.modContentPack = null;

        var warnings = MessagesWhenLeavingOut(def, LogType.Warning);

        Expect.AreEqual(1, warnings.Count, "Warnings");
        var warning = string.Join("\n", warnings);
        Expect.IsTrue(
            warning.Contains("doesn't belong to a mod", StringComparison.Ordinal),
            warning
        );
    }

    [Test]
    [ErrorsAllowed("Could not get the Tabula Rasa update")]
    public static void AnUpdateThatCannotBeConvertedIsLeftOutWithOneError()
    {
        var def = MakeDef();
        def.contentList = [null];

        var errors = MessagesWhenLeavingOut(def, LogType.Error);

        Expect.AreEqual(1, errors.Count, "Errors");
        var error = string.Join("\n", errors);
        Expect.IsTrue(
            error.Contains($"from {def.modContentPack.Name}", StringComparison.Ordinal),
            error
        );
    }

    // Tabula Rasa's own update settings do nothing while its popup is hidden, and nothing used to
    // tell the player so.
    [Test]
    public static IEnumerator TabulaRasasSettingsSayWhereItsUpdatesAreShown()
    {
        using var restorer = new StateRestorer();
        // Its list of factions is only filled in with Royalty.
        restorer.Set(
            () => TabulaRasaMod.settings.preventEmpireHostility,
            v => TabulaRasaMod.settings.preventEmpireHostility = v,
            false
        );

        yield return Draw(TabulaRasaMod.mod.DoSettingsWindowContents);

        Expect.IsTrue(_labels.Contains("Mod Update Settings"), "The settings were drawn");
        Expect.IsTrue(SettingsNoteKey.CanTranslate(), "The note has a translation");
        Expect.IsTrue(_labels.Contains(SettingsNoteKey.Translate()), "The note was drawn");
    }

    private sealed class DrawingWindow(Action<Rect> draw) : Window
    {
        public override void DoWindowContents(Rect inRect) => draw(inRect);
    }
}
