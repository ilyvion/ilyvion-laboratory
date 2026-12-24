// TabulaRasaUpdatesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using TabulaRasaMod = TabulaRasa.TabulaRasaMod;
using TabulaRasaUpdateDef = TabulaRasa.UpdateDef;
using TabulaRasaUpdateItem = TabulaRasa.UpdateItem;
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
