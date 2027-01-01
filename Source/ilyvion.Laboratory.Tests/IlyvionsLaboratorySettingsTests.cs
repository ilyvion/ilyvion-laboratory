// IlyvionsLaboratorySettingsTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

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
            var xml = ScribeRoundTrip.Save(saveSettings);

            UpdateNotifications.MutedMods = [];
            var loaded = new IlyvionsLaboratorySettings { ShowModUpdatesModActive = loadModActive };
            ScribeRoundTrip.Load(xml, loaded);

            _loadedMutedMods = UpdateNotifications.MutedMods;
            return (loaded, UpdateNotifications.ShowModUpdates, xml);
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
        ShowHealthKey,
        CopyReportKey,
    ];

    private const string ShowHealthKey = "ilyvion.Laboratory.Health.Settings.Open";
    private const string CopyReportKey = "ilyvion.Laboratory.Health.Settings.Copy";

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
    private static readonly Dictionary<string, Rect> _buttonRects = [];
    private static readonly HashSet<string> _tooltips = [];

    private static void ClickButton(Rect rect, string label, bool active, ref bool __result)
    {
        if (!_drawingSettings)
        {
            return;
        }

        _ = _buttonLabels.Add(label);
        _buttonRects[label] = rect;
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

    private static readonly List<string> _labels = [];

    private static void RecordLabel(string label)
    {
        if (_drawingSettings && Event.current.type == EventType.Repaint)
        {
            _labels.Add(label);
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
        restorer.Set(
            () => DiagnosticsRegistry.Current,
            v => DiagnosticsRegistry.Current = v,
            new DiagnosticsRegistry()
        );
        restorer.Set(() => SavedHealthReports.Current, v => SavedHealthReports.Current = v, null);
        restorer.Set(() => FakePatchProblems.Shown, v => FakePatchProblems.Shown = v, null);
        restorer.Set(() => RunningVersionChecks.All, v => RunningVersionChecks.All = v, []);
        restorer.Set(() => LogPublisher.Current, v => LogPublisher.Current = v, null);
        restorer.Set(
            () => LogPublisher.IsLogFileWritten,
            v => LogPublisher.IsLogFileWritten = v,
            () => true
        );
        restorer.Set(() => LogPublisher.OpenLogFile, v => LogPublisher.OpenLogFile = v, () => null);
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
        _buttonRects.Clear();
        _tooltips.Clear();
        _labels.Clear();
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
        using (
            new ScopedMethodHook(
                AccessTools.Method(
                    typeof(Widgets),
                    nameof(Widgets.Label),
                    [typeof(Rect), typeof(string)]
                ),
                prefix: new HarmonyMethod(
                    typeof(IlyvionsLaboratorySettingsTests),
                    nameof(RecordLabel)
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
                    new()
                    {
                        TargetModId = "a.missing",
                        Limit = "1.2",
                        IsMissing = true,
                    },
                ],
            },
            loadModActive: false
        );

        Expect.AreEqual(
            "A | B,a.old,Target,1.2,1.1-beta,False,False;"
                + "A | B,a.new,Target,1.2,1.1-beta,True,False;"
                + ",a.missing,,1.2,,False,True",
            string.Join(
                ";",
                loaded.AcknowledgedVersionMismatches.Select(m =>
                    $"{m.RequiringModName},{m.TargetModId},{m.TargetModName},{m.Limit},"
                    + $"{m.ActualVersion},{m.IsTooNew},{m.IsMissing}"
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

    private const string DiagnosticsKeys = "ilyvion.Laboratory.Diagnostics.";
    private const string SummaryKeys = "ilyvion.Laboratory.Health.Summary.";

    [Test]
    public static IEnumerator SettingsSayWhenThereAreNoProblems()
    {
        using var restorer = PinState();

        yield return DrawSettings(new IlyvionsLaboratorySettings(), buttonKey: null);

        Expect.IsTrue(_labels.Contains((SummaryKeys + "Healthy").Translate()));
    }

    [Test]
    [ErrorsAllowed("Could not patch Unknown.Target", "Could not patch Known.")]
    public static IEnumerator SettingsSumUpTheProblemsWithoutListingThem()
    {
        using var restorer = PinState();
        HealthWindowTests.RecordProblems();

        yield return DrawSettings(new IlyvionsLaboratorySettings(), buttonKey: null);

        // The Laboratory and the unknown mod.
        Expect.IsTrue(_labels.Contains((SummaryKeys + "Degraded").Translate(2)));
        Expect.IsFalse(
            _labels.Contains(
                (DiagnosticsKeys + "SkippedPatch.NoMethod").Translate("patch Known.Skipped")
            ),
            "Lists a problem"
        );
    }

    [Test]
    public static IEnumerator SettingsCountBrokenAndIncompleteModsSeparately()
    {
        using var restorer = PinState();
        DiagnosticsRegistry.Current.Record(
            new TranspilerFallbackEvent(
                "reverse patch Some.Method",
                "something not found.",
                "SomeFeature",
                [typeof(IlyvionsLaboratoryMod).Assembly]
            )
        );
        DiagnosticsRegistry.Current.Record(new SkippedPatchEvent("patch Some.Method", [], []));

        yield return DrawSettings(new IlyvionsLaboratorySettings(), buttonKey: null);

        Expect.IsTrue(_labels.Contains((SummaryKeys + "Broken").Translate(1, 1)));
    }

    private static float SpaceBetween(string upperKey, string lowerKey) =>
        _buttonRects[FullKey(lowerKey).Translate()].yMin
        - _buttonRects[FullKey(upperKey).Translate()].yMax;

    [Test]
    public static IEnumerator TheHealthButtonsAreSpacedLikeTheOtherButtons()
    {
        using var restorer = PinState();

        yield return DrawSettings(new IlyvionsLaboratorySettings(), buttonKey: null);

        Expect.AreEqual(
            SpaceBetween("ShowAllOldUpdates", "HideOldUpdates"),
            SpaceBetween(ShowHealthKey, CopyReportKey)
        );
    }

    [Test]
    public static IEnumerator TheHealthWindowCanBeOpened()
    {
        using var restorer = PinState();
        try
        {
            yield return DrawSettings(new IlyvionsLaboratorySettings(), ShowHealthKey);

            Expect.IsTrue(Find.WindowStack.IsOpen<HealthWindow>(), "The window is open");
        }
        finally
        {
            _ = Find.WindowStack.TryRemove(typeof(HealthWindow), doCloseSound: false);
        }
    }

    [Test]
    [ErrorsAllowed("Could not patch Unknown.Target", "Could not patch Known.")]
    public static IEnumerator TheHealthReportCanBeCopied()
    {
        using var restorer = PinState();
        string? copied = null;
        restorer.Set(
            () => HealthSummarySection.CopyToClipboard,
            v => HealthSummarySection.CopyToClipboard = v,
            text => copied = text
        );
        HealthWindowTests.RecordProblems();

        yield return DrawSettings(new IlyvionsLaboratorySettings(), CopyReportKey);

        var laboratory = IlyvionsLaboratoryMod._mod.Content;
        var version = laboratory.ModMetaData.ModVersion;
        ExpectContains(copied, $"RimWorld {VersionControl.CurrentVersionStringWithRev}\n");
        ExpectContains(
            copied,
            $"#### `{laboratory.Name}` (`{laboratory.PackageIdPlayerFacing} {version}`): incomplete\n"
                + "\n"
                + "- `Could not patch Known.Fallback, IL does not match expectations: something not found.`\n"
                + "- `Could not patch Known.Skipped, expected exactly one target method but found 0`\n"
                + "\n"
                + "#### Unknown mod: incomplete\n"
                + "\n"
                + "- `Could not patch Unknown.Target, expected exactly one target method but found 0`\n"
        );
        ExpectContains(
            copied,
            $"\n{laboratory.Name} [{laboratory.PackageIdPlayerFacing}] {version}\n"
        );
        foreach (var mod in LoadedModManager.RunningMods)
        {
            ExpectContains(copied, $"[{mod.PackageIdPlayerFacing}]");
        }
        Expect.AreEqual(1, Messages.liveMessages.Count, "Messages shown");
        Messages.liveMessages.Clear();
    }

    private const string ShareReportKey = "ilyvion.Laboratory.Health.Settings.Share";

    [Test]
    public static IEnumerator TheHealthReportIsInTheLogWhenTheLogPublisherOpens()
    {
        using var restorer = PinState();
        List<string> loggedBefore = [];
        LogPublisher.Current = new(
            "Some Publisher",
            () => loggedBefore = LogAssertions.LoggedTexts("</details>\n")
        );
        Log.Clear();

        yield return DrawSettings(new IlyvionsLaboratorySettings(), ShareReportKey);

        Expect.AreEqual(1, loggedBefore.Count, "Reports logged before the window opens");
        ExpectContains(
            loggedBefore[0],
            $"## Mod health report\n\nRimWorld {VersionControl.CurrentVersionStringWithRev}\n"
        );
        Expect.IsTrue(
            _tooltips.Contains((ShareReportKey + ".Tip").Translate("Some Publisher")),
            "The tooltip names the mod"
        );
        Expect.AreEqual(
            SpaceBetween(ShowHealthKey, CopyReportKey),
            SpaceBetween(CopyReportKey, ShareReportKey)
        );
        Expect.AreEqual(0, Messages.liveMessages.Count, "Messages shown");
    }

    // With that option, the other mod uploads a log without the report.
    [Test]
    public static IEnumerator TheTooltipWarnsAboutTheOptionToUploadThePreviousLog()
    {
        using var restorer = PinState();
        // Any translated text can stand in for the option's name.
        LogPublisher.Current = new("Some Publisher", () => { })
        {
            PreviousLogOptionKey = ShareReportKey,
        };

        yield return DrawSettings(new IlyvionsLaboratorySettings(), buttonKey: null);

        string tip = (ShareReportKey + ".Tip").Translate("Some Publisher");
        string warning = "ilyvion.Laboratory.Health.EarlierReports.Share.TipPreviousLog".Translate(
            ShareReportKey.Translate()
        );
        Expect.IsTrue(_tooltips.Contains($"{tip}\n\n{warning}"), string.Join("\n---\n", _tooltips));
    }

    [Test]
    public static IEnumerator TheHealthReportCanOnlyBeSharedWithALogPublisher()
    {
        using var restorer = PinState();

        yield return DrawSettings(new IlyvionsLaboratorySettings(), buttonKey: null);

        Expect.IsFalse(_buttonLabels.Contains(ShareReportKey.Translate()), "The button is there");
    }

    [Test]
    public static IEnumerator TheHealthReportCannotBeSharedWhileTheGameWritesNoLogFile()
    {
        using var restorer = PinState();
        LogPublisher.Current = new("Some Publisher", () => { });
        LogPublisher.IsLogFileWritten = () => false;

        yield return DrawSettings(new IlyvionsLaboratorySettings(), buttonKey: null);

        Expect.IsTrue(
            _inactiveButtonLabels.Contains(ShareReportKey.Translate()),
            "The button is there, but inactive"
        );
        Expect.IsTrue(
            _tooltips.Contains((ShareReportKey + ".NoLogFile").Translate("Some Publisher")),
            "The tooltip says why"
        );
        Expect.IsFalse(
            _tooltips.Contains((ShareReportKey + ".Tip").Translate("Some Publisher")),
            "The usual tooltip is shown too"
        );
    }

    [Test]
    [ErrorsAllowed("Could not open the window of Some Publisher to upload the log")]
    public static IEnumerator ThePlayerIsToldWhenTheLogPublisherFails()
    {
        using var restorer = PinState();
        LogPublisher.Current = new(
            "Some Publisher",
            () => throw new InvalidOperationException("broken")
        );

        yield return DrawSettings(new IlyvionsLaboratorySettings(), ShareReportKey);

        Expect.AreEqual(1, Messages.liveMessages.Count, "Messages shown");
        Expect.AreEqual(
            (string)(ShareReportKey + ".Failed").Translate("Some Publisher"),
            Messages.liveMessages[0].text
        );
        Messages.liveMessages.Clear();
    }

    private static void ExpectContains(string? text, string part) =>
        Expect.IsTrue(
            text != null && text.Contains(part, StringComparison.Ordinal),
            $"'{part}' is in: {text}"
        );

    [Test]
    public static void TheHealthReportHidesThePlayersFolders()
    {
        using var restorer = PinState();
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        DiagnosticsRegistry.Current.Record(
            new TranspilerFallbackEvent(
                "patch Some.Method",
                $"{home}/a {GenFilePaths.ModsFolderPath}/b {GenFilePaths.SaveDataFolderPath}/c",
                null,
                []
            )
        );

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        ExpectContains(report, ": [Home_dir]/a [Rimworld_dir]/Mods/b [Save_dir]/c`");
    }

    private sealed class FakeTab : HealthTab
    {
        public override string Title => "Translated title";

        internal override HealthReportSection? ReportSection =>
            new("Fake subsystem", [$"{Mods.Count} mods, all: {ShowsAllMods}"]);

        public override void DoTabContents(Rect inRect) { }
    }

    [Test]
    public static void TheHealthReportHasTheSectionsOfTheTabs()
    {
        using var restorer = PinState();
        var mods = RunningModHealth.GetAll();

        ExpectContains(
            RunningHealthReport.Create(mods, [new FakeTab()]),
            $"### Fake subsystem\n\n- `{mods.Count} mods, all: True`\n"
        );
    }

    // Calling a reverse patch that didn't match throws, so it isn't shown as a harmless fallback.
    [Test]
    [ErrorsAllowed("Could not reverse patch Some.Method")]
    public static void AFailedScribePatchIsShownAsAnUnavailableFeature()
    {
        using var restorer = PinState();

        _ = ScribeReversePatch.PatchOrThrowingBody(
            [],
            null!,
            "Some.Method",
            nameof(CustomStreamScribeSaver),
            _ => throw new TranspilerMismatchException("something not found.")
        );

        var recorded = DiagnosticsRegistry.Current.GetEvents().Single();
        // Translating would capitalize the detail, which is shown exactly as it is.
        string expected = (DiagnosticsKeys + "FeatureUnavailable").Translate(
            "reverse patch Some.Method",
            "DETAIL",
            nameof(CustomStreamScribeSaver)
        );
        Expect.AreEqual(
            expected.Replace("DETAIL", "something not found.", StringComparison.Ordinal),
            recorded.DisplayText
        );
        Expect.IsTrue(
            recorded.ReportText.EndsWith(
                "CustomStreamScribeSaver is unavailable.",
                StringComparison.Ordinal
            )
        );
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
