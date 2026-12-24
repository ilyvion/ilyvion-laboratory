// IlyvionsLaboratorySettingsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class IlyvionsLaboratorySettingsTests
{
    private const string ShowModUpdatesNode = "<showModUpdates>";

    private static List<string> _loadedMutedMods = [];

    /// <summary>
    /// Saves <paramref name="saveSettings"/>, then loads the result into fresh settings that see
    /// the Show Mod Updates mod as <paramref name="loadModActive"/>. Restores the
    /// <see cref="UpdateNotifications"/> state the settings write to.
    /// </summary>
    private static (IlyvionsLaboratorySettings Loaded, bool ShowModUpdates, string Xml) RoundTrip(
        IlyvionsLaboratorySettings saveSettings,
        bool loadModActive
    )
    {
        var originalShowModUpdates = UpdateNotifications.ShowModUpdates;
        var originalMarkedAsSeen = UpdateNotifications.MarkedAsSeen;
        var originalMutedMods = UpdateNotifications.MutedMods;
        var originalCutoffDate = UpdateNotifications.CutoffDate;
        try
        {
            byte[] saved;
            using (var memory = new MemoryStream())
            {
                CustomStreamScribeSaver.InitSaving(memory, "root");
                try
                {
                    saveSettings.ExposeData();
                    Scribe.saver.FinalizeSaving();
                }
                finally
                {
                    if (Scribe.mode != LoadSaveMode.Inactive)
                    {
                        Scribe.ForceStop();
                    }
                }
                saved = memory.ToArray();
            }

            UpdateNotifications.MutedMods = [];
            var loaded = new IlyvionsLaboratorySettings { ShowModUpdatesModActive = loadModActive };
            try
            {
                using (var reader = new StreamReader(new MemoryStream(saved)))
                {
                    CustomStreamReaderScribeLoader.InitLoading(reader);
                }
                loaded.ExposeData();
                Scribe.loader.FinalizeLoading();
            }
            finally
            {
                if (Scribe.mode != LoadSaveMode.Inactive)
                {
                    Scribe.ForceStop();
                }
            }

            _loadedMutedMods = UpdateNotifications.MutedMods;
            return (
                loaded,
                UpdateNotifications.ShowModUpdates,
                System.Text.Encoding.UTF8.GetString(saved)
            );
        }
        finally
        {
            UpdateNotifications.ShowModUpdates = originalShowModUpdates;
            UpdateNotifications.MarkedAsSeen = originalMarkedAsSeen;
            UpdateNotifications.MutedMods = originalMutedMods;
            UpdateNotifications.CutoffDate = originalCutoffDate;
        }
    }

    private static ModMetaData FakeMod(string packageIdLowerCase, bool steamPostfix)
    {
        var mod = (ModMetaData)RuntimeHelpers.GetUninitializedObject(typeof(ModMetaData));
        mod.packageIdLowerCase = packageIdLowerCase;
        mod.appendPackageIdSteamPostfix = steamPostfix;
        return mod;
    }

    [Test]
    public static void RecognizesShowModUpdatesMod() =>
        Expect.IsTrue(
            IlyvionsLaboratorySettings.IsShowModUpdatesMod(
                FakeMod("mlie.showmodupdates", steamPostfix: false)
            )
        );

    [Test]
    public static void RecognizesShowModUpdatesModWithSteamPostfix()
    {
        var mod = FakeMod("mlie.showmodupdates", steamPostfix: true);

        Expect.AreEqual("mlie.showmodupdates_steam", mod.PackageId);
        Expect.IsTrue(IlyvionsLaboratorySettings.IsShowModUpdatesMod(mod));
    }

    [Test]
    public static void DoesNotRecognizeOtherMods() =>
        Expect.IsFalse(
            IlyvionsLaboratorySettings.IsShowModUpdatesMod(
                FakeMod("ilyvion.laboratory", steamPostfix: false)
            )
        );

    [Test]
    public static void DefaultsToShownWhenShowModUpdatesModIsInactive()
    {
        var (loaded, showModUpdates, _) = RoundTrip(
            new IlyvionsLaboratorySettings { ShowModUpdatesModActive = false },
            loadModActive: false
        );

        Expect.IsFalse(loaded.ShowModUpdatesOverride.HasValue);
        Expect.IsTrue(showModUpdates);
    }

    [Test]
    public static void DefaultsToHiddenWhenShowModUpdatesModIsActive()
    {
        var (loaded, showModUpdates, _) = RoundTrip(
            new IlyvionsLaboratorySettings { ShowModUpdatesModActive = true },
            loadModActive: true
        );

        Expect.IsFalse(loaded.ShowModUpdatesOverride.HasValue);
        Expect.IsFalse(showModUpdates);
    }

    [Test]
    public static void UntouchedSettingFollowsShowModUpdatesModBeingEnabledLater()
    {
        var (loaded, showModUpdates, xml) = RoundTrip(
            new IlyvionsLaboratorySettings { ShowModUpdatesModActive = false },
            loadModActive: true
        );

        Expect.IsFalse(xml.Contains(ShowModUpdatesNode, StringComparison.Ordinal));
        Expect.IsFalse(loaded.ShowModUpdatesOverride.HasValue);
        Expect.IsFalse(showModUpdates);
    }

    [Test]
    public static void UntouchedSettingFollowsShowModUpdatesModBeingDisabledLater()
    {
        var (loaded, showModUpdates, xml) = RoundTrip(
            new IlyvionsLaboratorySettings { ShowModUpdatesModActive = true },
            loadModActive: false
        );

        Expect.IsFalse(xml.Contains(ShowModUpdatesNode, StringComparison.Ordinal));
        Expect.IsFalse(loaded.ShowModUpdatesOverride.HasValue);
        Expect.IsTrue(showModUpdates);
    }

    [Test]
    public static void ExplicitlyEnabledStaysEnabledWhileShowModUpdatesModIsActive()
    {
        var (loaded, showModUpdates, _) = RoundTrip(
            new IlyvionsLaboratorySettings
            {
                ShowModUpdatesModActive = true,
                ShowModUpdatesOverride = true,
            },
            loadModActive: true
        );

        Expect.AreEqual(true, loaded.ShowModUpdatesOverride);
        Expect.IsTrue(showModUpdates);
    }

    [Test]
    public static void ExplicitlyEnabledSurvivesShowModUpdatesModBeingToggled()
    {
        var settings = new IlyvionsLaboratorySettings
        {
            ShowModUpdatesModActive = true,
            ShowModUpdatesOverride = true,
        };
        var (withoutMod, _, _) = RoundTrip(settings, loadModActive: false);
        var (loaded, showModUpdates, _) = RoundTrip(withoutMod, loadModActive: true);

        Expect.AreEqual(true, loaded.ShowModUpdatesOverride);
        Expect.IsTrue(showModUpdates);
    }

    [Test]
    public static void SetShowModUpdatesOffIsKeptWhenDefaultIsOn()
    {
        var originalShowModUpdates = UpdateNotifications.ShowModUpdates;
        IlyvionsLaboratorySettings settings;
        try
        {
            settings = new IlyvionsLaboratorySettings { ShowModUpdatesModActive = false };
            settings.SetShowModUpdates(false);
            Expect.IsFalse(UpdateNotifications.ShowModUpdates);
        }
        finally
        {
            UpdateNotifications.ShowModUpdates = originalShowModUpdates;
        }

        var (loaded, showModUpdates, _) = RoundTrip(settings, loadModActive: false);

        Expect.AreEqual(false, loaded.ShowModUpdatesOverride);
        Expect.IsFalse(showModUpdates);
    }

    [Test]
    public static void ExplicitlyDisabledSurvivesShowModUpdatesModBeingToggled()
    {
        var settings = new IlyvionsLaboratorySettings
        {
            ShowModUpdatesModActive = false,
            ShowModUpdatesOverride = false,
        };
        var (withMod, _, _) = RoundTrip(settings, loadModActive: true);
        var (loaded, showModUpdates, _) = RoundTrip(withMod, loadModActive: false);

        Expect.AreEqual(false, loaded.ShowModUpdatesOverride);
        Expect.IsFalse(showModUpdates);
    }

    private const string SettingsKeys = "ilyvion.Laboratory.UpdateNotifications.Settings.";

    private static readonly string[] _buttonKeys =
    [
        "OpenHistory",
        "ResetShowModUpdates",
        "ShowAllOldUpdates",
        "HideOldUpdates",
        "UnmarkAllAsSeen",
        TurnedOffWarningsKey,
    ];

    private const string TurnedOffWarningsKey =
        "ilyvion.Laboratory.VersionCheck.Settings.TurnedOffWarnings";

    /// <summary>
    /// The full translation key of <paramref name="key"/>, which leaves out
    /// <see cref="SettingsKeys"/> if it starts with that.
    /// </summary>
    private static string FullKey(string key) =>
        key.StartsWith("ilyvion.", StringComparison.Ordinal) ? key : SettingsKeys + key;

    private static string? _buttonToClick;
    private static readonly HashSet<string> _buttonLabels = [];
    private static readonly HashSet<string> _inactiveButtonLabels = [];
    private static readonly HashSet<string> _tooltips = [];

    private static void ClickButton(string label, bool active, ref bool __result)
    {
        if (!_drawingSettings)
        {
            return;
        }

        _ = _buttonLabels.Add(label);
        if (!active)
        {
            _ = _inactiveButtonLabels.Add(label);
            return;
        }
        if (label == _buttonToClick)
        {
            _buttonToClick = null;
            __result = true;
        }
    }

    private static void RecordTooltip(TipSignal tip)
    {
        if (_drawingSettings && tip.text != null)
        {
            _ = _tooltips.Add(tip.text);
        }
    }

    private static bool _drawingSettings;

    /// <summary>
    /// Pins the state the settings page changes to a player who turned notifications off, has a
    /// cutoff date and marked an update as seen.
    /// </summary>
    private static StateRestorer PinState()
    {
        var restorer = new StateRestorer();
        restorer.Set(
            () => UpdateNotifications.ShowModUpdates,
            v => UpdateNotifications.ShowModUpdates = v,
            false
        );
        restorer.Set(
            () => UpdateNotifications.MarkedAsSeen,
            v => UpdateNotifications.MarkedAsSeen = v,
            ["seen"]
        );
        restorer.Set(
            () => UpdateNotifications.CutoffDate,
            v => UpdateNotifications.CutoffDate = v,
            new DateTime(2024, 1, 1)
        );
        restorer.Set(
            () => UpdateNotifications._selectedUpdate,
            v => UpdateNotifications._selectedUpdate = v,
            null
        );
        restorer.Set(
            () => UpdateNotifications.HiddenForNow,
            v => UpdateNotifications.HiddenForNow = v,
            true
        );
        restorer.OnDispose(UpdateNotifications.InvalidateAllUpdatesCache);
        return restorer;
    }

    /// <summary>
    /// Draws the settings page in a window for a few frames, clicking the button with the
    /// <see cref="FullKey"/> of <paramref name="buttonKey"/>, if any.
    /// </summary>
    private static IEnumerator DrawSettings(IlyvionsLaboratorySettings settings, string? buttonKey)
    {
        Messages.liveMessages.Clear();
        _buttonLabels.Clear();
        _inactiveButtonLabels.Clear();
        _tooltips.Clear();
        _buttonToClick = buttonKey == null ? null : (string)FullKey(buttonKey).Translate();
        var repaints = 0;
        var window = new SettingsWindow(rect =>
        {
            _drawingSettings = true;
            try
            {
                settings.DoWindowContents(rect);
            }
            finally
            {
                _drawingSettings = false;
            }
            if (Event.current.type == EventType.Repaint)
            {
                repaints++;
            }
        });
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
                postfix: new HarmonyMethod(
                    typeof(IlyvionsLaboratorySettingsTests),
                    nameof(ClickButton)
                )
            )
        )
        using (
            new ScopedMethodHook(
                AccessTools.Method(
                    typeof(TooltipHandler),
                    nameof(TooltipHandler.TipRegion),
                    [typeof(Rect), typeof(TipSignal)]
                ),
                prefix: new HarmonyMethod(
                    typeof(IlyvionsLaboratorySettingsTests),
                    nameof(RecordTooltip)
                )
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

        Expect.IsTrue(repaints >= 2, "The settings page was drawn");
        Expect.IsTrue(_buttonToClick == null, "The button was found and clicked");
    }

    private static void ExpectOnlyMessage(string key)
    {
        Expect.AreEqual(1, Messages.liveMessages.Count, "Messages shown");
        Expect.AreEqual(
            (string)(SettingsKeys + key).Translate(),
            Messages.liveMessages.FirstOrDefault()?.text
        );
        Messages.liveMessages.Clear();
    }

    [Test]
    public static IEnumerator EverySettingHasATooltip()
    {
        using var restorer = PinState();
        yield return DrawSettings(new IlyvionsLaboratorySettings(), buttonKey: null);

        foreach (var key in _buttonKeys)
        {
            Expect.IsTrue(_buttonLabels.Contains(FullKey(key).Translate()), key);
        }
        Expect.AreEqual(_buttonKeys.Length, _buttonLabels.Count, "Buttons drawn");
        foreach (var key in _buttonKeys.Append("ShowModUpdates"))
        {
            var tipKey = FullKey(key) + ".Tip";
            Expect.IsTrue(tipKey.CanTranslate(), $"{tipKey} is translated");
            Expect.IsTrue(_tooltips.Contains(tipKey.Translate()), $"{tipKey} is shown");
        }
        Expect.AreEqual(0, Messages.liveMessages.Count, "Messages shown");
    }

    [Test]
    public static IEnumerator TheListOfAllUpdatesCanBeOpened()
    {
        using var restorer = PinState();
        try
        {
            yield return DrawSettings(new IlyvionsLaboratorySettings(), "OpenHistory");

            Expect.IsTrue(Find.WindowStack.IsOpen<UpdateHistoryWindow>(), "The list is open");
        }
        finally
        {
            _ = Find.WindowStack.TryRemove(typeof(UpdateHistoryWindow), doCloseSound: false);
        }
    }

    [TestCase(true, ExpectedResult = false)]
    [TestCase(false, ExpectedResult = true)]
    public static bool OnlyTurningNotificationsOnBringsAClosedPopupBack(bool value)
    {
        using var restorer = PinState();

        new IlyvionsLaboratorySettings().SetShowModUpdates(value);

        return UpdateNotifications.HiddenForNow;
    }

    [Test]
    public static void MutedModsAreSavedAndLoaded()
    {
        using var restorer = PinState();
        restorer.Set(
            () => UpdateNotifications.MutedMods,
            v => UpdateNotifications.MutedMods = v,
            ["AUTHOR.MUTED"]
        );

        _ = RoundTrip(new IlyvionsLaboratorySettings(), loadModActive: false);

        Expect.AreEqual("AUTHOR.MUTED", string.Join(",", _loadedMutedMods));
    }

    private static AcknowledgedVersionMismatch Acknowledged(string targetModId, bool isTooNew) =>
        new()
        {
            RequiringModName = "A | B",
            TargetModId = targetModId,
            TargetModName = "Target",
            Limit = "1.2",
            ActualVersion = "1.1-beta",
            IsTooNew = isTooNew,
        };

    [Test]
    public static void AcknowledgedVersionMismatchesAreSavedAndLoaded()
    {
        var (loaded, _, _) = RoundTrip(
            new IlyvionsLaboratorySettings
            {
                AcknowledgedVersionMismatches =
                [
                    Acknowledged("a.old", isTooNew: false),
                    Acknowledged("a.new", isTooNew: true),
                ],
            },
            loadModActive: false
        );

        Expect.AreEqual(
            "A | B,a.old,Target,1.2,1.1-beta,False;A | B,a.new,Target,1.2,1.1-beta,True",
            string.Join(
                ";",
                loaded.AcknowledgedVersionMismatches.Select(m =>
                    $"{m.RequiringModName},{m.TargetModId},{m.TargetModName},{m.Limit},"
                    + $"{m.ActualVersion},{m.IsTooNew}"
                )
            )
        );
    }

    [Test]
    public static void AcknowledgedVersionMismatchesWithoutAModAreNotLoaded()
    {
        var (loaded, _, _) = RoundTrip(
            new IlyvionsLaboratorySettings
            {
                AcknowledgedVersionMismatches =
                [
                    new AcknowledgedVersionMismatch(),
                    Acknowledged("a.old", isTooNew: false),
                ],
            },
            loadModActive: false
        );

        Expect.AreEqual(
            "a.old",
            string.Join(",", loaded.AcknowledgedVersionMismatches.Select(m => m.TargetModId))
        );
    }

    [Test]
    public static IEnumerator TurnedOffWarningsButtonIsOnlyActiveWhenThereAreSome()
    {
        using var restorer = PinState();
        var label = (string)TurnedOffWarningsKey.Translate();

        yield return DrawSettings(new IlyvionsLaboratorySettings(), buttonKey: null);
        Expect.AreEqual(label, string.Join(",", _inactiveButtonLabels));

        var settings = new IlyvionsLaboratorySettings
        {
            AcknowledgedVersionMismatches = [Acknowledged("a.old", isTooNew: false)],
        };
        try
        {
            yield return DrawSettings(settings, TurnedOffWarningsKey);

            Expect.AreEqual(0, _inactiveButtonLabels.Count, "Inactive buttons");
            Expect.IsTrue(Find.WindowStack.IsOpen<TurnedOffWarningsWindow>(), "The list is open");
        }
        finally
        {
            _ = Find.WindowStack.TryRemove(typeof(TurnedOffWarningsWindow), doCloseSound: false);
        }
    }

    [Test]
    public static IEnumerator ResettingFollowsTheDefaultAgain()
    {
        using var restorer = PinState();
        var settings = new IlyvionsLaboratorySettings
        {
            ShowModUpdatesModActive = false,
            ShowModUpdatesOverride = false,
        };
        yield return DrawSettings(settings, "ResetShowModUpdates");

        Expect.IsFalse(settings.ShowModUpdatesOverride.HasValue);
        Expect.IsTrue(UpdateNotifications.ShowModUpdates);
        ExpectOnlyMessage("ResetShowModUpdates.DoneOn");
    }

    [Test]
    public static IEnumerator ResettingTurnsNotificationsOffWhileShowModUpdatesModIsActive()
    {
        using var restorer = PinState();
        UpdateNotifications.ShowModUpdates = true;
        var settings = new IlyvionsLaboratorySettings
        {
            ShowModUpdatesModActive = true,
            ShowModUpdatesOverride = true,
        };
        yield return DrawSettings(settings, "ResetShowModUpdates");

        Expect.IsFalse(settings.ShowModUpdatesOverride.HasValue);
        Expect.IsFalse(UpdateNotifications.ShowModUpdates);
        ExpectOnlyMessage("ResetShowModUpdates.DoneOff");
    }

    [Test]
    public static IEnumerator ShowingAllOldUpdatesRemovesTheCutoff()
    {
        using var restorer = PinState();
        yield return DrawSettings(new IlyvionsLaboratorySettings(), "ShowAllOldUpdates");

        Expect.AreEqual(DateTime.MinValue, UpdateNotifications.CutoffDate);
        Expect.IsFalse(UpdateNotifications.HiddenForNow, "The popup is back");
        ExpectOnlyMessage("ShowAllOldUpdates.Done");
    }

    [Test]
    public static IEnumerator HidingOldUpdatesSetsTheCutoffToToday()
    {
        using var restorer = PinState();
        UpdateNotifications.CutoffDate = DateTime.MinValue;
        var before = DateTime.Today;
        yield return DrawSettings(new IlyvionsLaboratorySettings(), "HideOldUpdates");

        Expect.IsTrue(
            UpdateNotifications.CutoffDate >= before
                && UpdateNotifications.CutoffDate <= DateTime.Today,
            "The cutoff is today"
        );
        ExpectOnlyMessage("HideOldUpdates.Done");
    }

    [Test]
    public static IEnumerator UnmarkingAllAsSeenClearsTheMarks()
    {
        using var restorer = PinState();
        yield return DrawSettings(new IlyvionsLaboratorySettings(), "UnmarkAllAsSeen");

        Expect.AreEqual(0, UpdateNotifications.MarkedAsSeen.Count);
        Expect.IsFalse(UpdateNotifications.HiddenForNow, "The popup is back");
        Expect.AreEqual(new DateTime(2024, 1, 1), UpdateNotifications.CutoffDate);
        ExpectOnlyMessage("UnmarkAllAsSeen.Done");
    }

    [TestCase(1, ExpectedResult = false)]
    [TestCase(2, ExpectedResult = true)]
    [TestCase(3, ExpectedResult = true)]
    public static bool SelectedUpdateStaysOpenUnlessOlderThanTheNewCutoff(int day)
    {
        using var restorer = PinState();
        UpdateNotifications._selectedUpdate = new UpdateEntry(
            "selected",
            "Test mod",
            new DateTime(2024, 1, day),
            null,
            [new UpdateContentItem { text = "Something happened" }],
            null,
            null,
            false
        );

        UpdateNotifications.SetCutoffDate(new DateTime(2024, 1, 2));

        return HasSelectedUpdate();
    }

    private static bool HasSelectedUpdate() => UpdateNotifications._selectedUpdate != null;

    private sealed class SettingsWindow(Action<Rect> draw) : Window
    {
        public override void DoWindowContents(Rect inRect) => draw(inRect);
    }
}
