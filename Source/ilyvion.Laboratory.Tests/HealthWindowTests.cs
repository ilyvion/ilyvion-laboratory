// HealthWindowTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class HealthWindowTests
{
    private const string DiagnosticsKeys = "ilyvion.Laboratory.Diagnostics.";
    internal const string HealthKeys = "ilyvion.Laboratory.Health.";

    private static ModContentPack Laboratory => IlyvionsLaboratoryMod._mod.Content;

    // Translating with arguments changes the text's capitalization, even if there are none.
    internal static string Translated(string key, params NamedArgument[] args) =>
        args.Length == 0 ? key.Translate() : key.Translate(args);

    internal static string UnknownMod => Translated(DiagnosticsKeys + "UnknownMod");

    private static string Skipped(string target) =>
        Translated(DiagnosticsKeys + "SkippedPatch.NoMethod", target);

    /// <summary>
    /// Leaves the registry with a fallback and a skipped patch of the Laboratory, whose assemblies
    /// include this one, and a skipped patch of an unknown mod.
    /// </summary>
    internal static void RecordProblems()
    {
        _ = HarmonyTargetUtility.ExpectSingle([], "patch Unknown.Target", Log.Error);
        _ = TranspilerUtility.PatchOrOriginal(
            [],
            "patch Known.Fallback",
            Log.Error,
            _ => throw new TranspilerMismatchException("something not found.")
        );
        _ = HarmonyTargetUtility.ExpectSingle(
            [],
            "patch Known.Skipped",
            IlyvionsLaboratoryMod._mod.LogError
        );
    }

    internal static StateRestorer PinState()
    {
        var restorer = new StateRestorer();
        // Setting Prefs.DevMode would also change other preferences.
        restorer.Set(() => Prefs.data.devMode, v => Prefs.data.devMode = v, false);
        restorer.Set(
            () => DiagnosticsRegistry.Current,
            v => DiagnosticsRegistry.Current = v,
            new DiagnosticsRegistry()
        );
        restorer.Set(() => FakePatchProblems.Shown, v => FakePatchProblems.Shown = v, null);
        restorer.Set(() => RunningVersionChecks.All, v => RunningVersionChecks.All = v, []);
        restorer.Set(
            () => RunningInjectedFields.Current,
            v => RunningInjectedFields.Current = v,
            new RunningInjectedFields([], BindingIsKnown: true)
        );
        restorer.Set(
            () => BackCompatConversions.Current,
            v => BackCompatConversions.Current = v,
            new BackCompatConversions()
        );
        var settings = IlyvionsLaboratoryMod._mod.Settings;
        restorer.Set(
            () => settings.AcknowledgedVersionMismatches,
            v => settings.AcknowledgedVersionMismatches = v,
            []
        );
        return restorer;
    }

    private static bool _recording;
    private static int _rowToClick = -1;
    private static int _buttons;
    internal static readonly List<string> _labels = [];
    internal static readonly List<HealthStatus> _icons = [];
    internal static readonly List<string> _tabs = [];

    internal static readonly List<string> _cutOffTabs = [];

    private static void RecordLabel(string label)
    {
        if (_recording)
        {
            _labels.Add(label);
        }
    }

    private static void RecordIcon(HealthStatus status)
    {
        if (_recording)
        {
            _icons.Add(status);
        }
    }

    private static void RecordTab(Verse.TabRecord __instance, Rect rect)
    {
        if (_recording)
        {
            _tabs.Add(__instance.label);
            if (HealthWindowTabsTests.IsCutOff(__instance.label, rect))
            {
                _cutOffTabs.Add(__instance.label);
            }
        }
    }

    private static void ClickRow(ref bool __result)
    {
        if (_recording && _buttons++ == _rowToClick)
        {
            _rowToClick = -1;
            __result = true;
        }
    }

    private static ScopedMethodHook Hook(
        MethodInfo method,
        string? prefix,
        string? postfix = null
    ) =>
        new(
            method,
            prefix: prefix == null ? null : new HarmonyMethod(typeof(HealthWindowTests), prefix),
            postfix: postfix == null ? null : new HarmonyMethod(typeof(HealthWindowTests), postfix)
        );

    /// <summary>
    /// Draws the contents of <paramref name="health"/> for a few frames, and keeps what the last
    /// one showed. The row of the list numbered <paramref name="clickRow"/> is clicked in the first.
    /// The window has its initial size unless <paramref name="size"/> is given.
    /// </summary>
    internal static IEnumerator Draw(HealthWindow health, int clickRow = -1, Vector2? size = null)
    {
        _rowToClick = clickRow;
        var repaints = 0;
        var window = new TestWindow(
            size ?? health.InitialSize,
            rect =>
            {
                if (Event.current.type == EventType.Repaint)
                {
                    repaints++;
                    _buttons = 0;
                    _labels.Clear();
                    _icons.Clear();
                    _tabs.Clear();
                    _cutOffTabs.Clear();
                }
                _recording = Event.current.type == EventType.Repaint;
                try
                {
                    health.DoWindowContents(rect);
                }
                finally
                {
                    _recording = false;
                }
            }
        );
        using var labels = Hook(
            AccessTools.Method(
                typeof(Widgets),
                nameof(Widgets.Label),
                [typeof(Rect), typeof(string)]
            ),
            nameof(RecordLabel)
        );
        using var icons = Hook(
            AccessTools.Method(typeof(HealthDisplay), nameof(HealthDisplay.DrawIcon)),
            nameof(RecordIcon)
        );
        using var tabs = Hook(
            AccessTools.Method(typeof(Verse.TabRecord), nameof(Verse.TabRecord.Draw)),
            nameof(RecordTab)
        );
        using var buttons = Hook(
            AccessTools.Method(typeof(Widgets), nameof(Widgets.ButtonInvisible)),
            prefix: null,
            postfix: nameof(ClickRow)
        );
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

        Expect.IsTrue(repaints >= 3, "The window was drawn");
        Expect.AreEqual(-1, _rowToClick, "Row left to click");
    }

    /// <summary>Expects the last labels drawn to be <paramref name="expected"/>.</summary>
    internal static void ExpectDetails(params string[] expected) =>
        Expect.AreEqual(
            string.Join("\n", expected),
            string.Join("\n", _labels.Skip(_labels.Count - expected.Length))
        );

    [Test]
    public static IEnumerator WithoutProblemsEveryModIsListedAsHealthyWithoutTabs()
    {
        using var restorer = PinState();

        yield return Draw(new HealthWindow());

        Expect.IsTrue(
            RunningModHealth.LaboratoryMods.Contains(Laboratory),
            "The Laboratory is listed"
        );
        Expect.IsTrue(_icons.All(status => status == HealthStatus.Healthy), "Everything is green");
        Expect.AreEqual(0, _tabs.Count, "Tabs");
        ExpectDetails(Translated(HealthKeys + "Summary.Healthy"));
    }

    [Test]
    [ErrorsAllowed("Could not patch Unknown.Target", "Could not patch Known.")]
    public static IEnumerator TheProblemsOfAllModsAreListedByMod()
    {
        using var restorer = PinState();
        RecordProblems();

        yield return Draw(new HealthWindow());

        Expect.AreEqual(Translated(HealthKeys + "Tab.Patches"), string.Join(",", _tabs));
        var start = _labels.IndexOf(Translated(HealthKeys + "Summary.Degraded", 2));
        Expect.IsTrue(start >= 0, "The summary is shown");
        string[] expected =
        [
            Laboratory.Name,
            Translated(
                DiagnosticsKeys + "TranspilerFallback",
                "patch Known.Fallback",
                "something not found."
            ),
            Skipped("patch Known.Skipped"),
            UnknownMod,
            Skipped("patch Unknown.Target"),
        ];
        Expect.AreEqual(
            string.Join("\n", expected),
            string.Join("\n", _labels.Skip(start + 1).Take(expected.Length))
        );
    }

    // The mods with problems come first, so the rows are: all mods, the Laboratory, unknown mod.
    [Test]
    [ErrorsAllowed("Could not patch Unknown.Target", "Could not patch Known.")]
    public static IEnumerator ClickingAModShowsOnlyItsProblems()
    {
        using var restorer = PinState();
        RecordProblems();
        var window = new HealthWindow();

        yield return Draw(window, clickRow: 1);

        Expect.IsTrue(_labels.Contains(Translated(HealthKeys + "Status.Degraded")), "Status");
        Expect.IsTrue(_labels.Contains(Skipped("patch Known.Skipped")), "Its own problem");
        Expect.IsFalse(_labels.Contains(Skipped("patch Unknown.Target")), "Another's problem");

        yield return Draw(window, clickRow: 2);

        Expect.IsFalse(_labels.Contains(Skipped("patch Known.Skipped")), "Another's problem");
        Expect.IsTrue(_labels.Contains(Skipped("patch Unknown.Target")), "Its own problem");
    }

    [Test]
    [ErrorsAllowed("Could not patch Unknown.Target", "Could not patch Known.")]
    public static IEnumerator AllModsAreShownOnceTheSelectedOneIsGone()
    {
        using var restorer = PinState();
        RecordProblems();
        var window = new HealthWindow();
        window.Select(all: false, mod: null);
        DiagnosticsRegistry.Current = new DiagnosticsRegistry();

        yield return Draw(window);

        ExpectDetails(Translated(HealthKeys + "Summary.Healthy"));
    }

    [Test]
    public static IEnumerator ABrokenModIsRedInTheListAndInTheSummary()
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

        yield return Draw(new HealthWindow());

        // All mods and the Laboratory in the list, then the summary and the problem itself.
        Expect.AreEqual(4, _icons.Count(status => status == HealthStatus.Broken));
        Expect.IsTrue(_labels.Contains(Translated(HealthKeys + "Summary.Broken", 1, 0)));
    }

    private const string PatchedMethod =
        "ilyvion.Laboratory.Tests.IlyvionModTests.PatchTarget(): postfix";

    private static string CountOfMod(int count) =>
        Translated(HealthKeys + "Patches.AppliedByMod", count);

    private static string CountOfIntegration(int count) =>
        Translated(HealthKeys + "Patches.AppliedByIntegration", count);

    private const string IntegrationId = IlyvionModTests.CustomHarmonyId + ".integration";

    /// <summary>
    /// Applies the patches of this assembly, which belong to the Laboratory, and integrates with an
    /// active mod and an inactive one.
    /// </summary>
    internal static void ApplyPatches(StateRestorer restorer)
    {
        restorer.OnDispose(() =>
        {
            new Harmony(IntegrationId).UnpatchAll(IntegrationId);
            new Harmony(IlyvionModTests.CustomHarmonyId).UnpatchAll(
                IlyvionModTests.CustomHarmonyId
            );
        });
        var mod = IlyvionModTests.CreateMod();
        _ = mod.CallPatchAll(IlyvionModTests.CustomHarmonyId);
        _ = mod.CallPatchIntegration("ilyvion.laboratory", IntegrationId);
        _ = mod.CallPatchIntegration("ilyvion.no.such.mod", IntegrationId);
    }

    private static List<string> PatchedMethods() =>
        new RunningModPatches().PatchedMethodsOf(Laboratory);

    private static List<string> MethodsPatchedByTheIntegration()
    {
        var patches = new RunningModPatches();
        return patches.PatchedMethodsOf(
            patches
                .IntegrationsOf(Laboratory)
                .Single(result => result.Integration.Status == ModIntegrationStatus.Active)
        );
    }

    [Test]
    public static IEnumerator AModsPatchesAndIntegrationsAreListedWhenItIsSelected()
    {
        using var restorer = PinState();
        ApplyPatches(restorer);
        var methods = PatchedMethods();
        var window = new HealthWindow();
        window.Select(all: false, Laboratory);

        yield return Draw(window);

        Expect.IsTrue(methods.Contains(PatchedMethod), string.Join("\n", methods));
        Expect.IsTrue(_icons.All(status => status == HealthStatus.Healthy), "Everything is green");
        ExpectDetails([
            Translated(HealthKeys + "Patches.IntegrationActive", Laboratory.Name),
            CountOfIntegration(methods.Count),
            .. methods,
            Translated(HealthKeys + "Patches.IntegrationNotNeeded", "ilyvion.no.such.mod"),
            CountOfMod(methods.Count),
            .. methods,
            // The tab's title is drawn after its contents.
            Translated(HealthKeys + "Tab.Patches"),
        ]);
    }

    [Test]
    public static IEnumerator PatchedMethodsAreOnlyCountedWhenAllModsAreSelected()
    {
        using var restorer = PinState();
        ApplyPatches(restorer);

        yield return Draw(new HealthWindow());

        ExpectDetails(
            Translated(HealthKeys + "Patches.IntegrationActive", Laboratory.Name),
            CountOfIntegration(MethodsPatchedByTheIntegration().Count),
            Translated(HealthKeys + "Patches.IntegrationNotNeeded", "ilyvion.no.such.mod"),
            CountOfMod(PatchedMethods().Count),
            Translated(HealthKeys + "Tab.Patches")
        );
        Expect.IsFalse(_labels.Contains(PatchedMethod), "Lists the methods");
    }

    // On RimWorld 1.6, Harmony's UnpatchAll also removes the patches that other Harmony ids have
    // made with the same patch methods.
    private static void RemoveOnlyPatchesOf(string harmonyId)
    {
        var harmony = new Harmony(harmonyId);
        foreach (var original in harmony.GetPatchedMethods().ToList())
        {
            harmony.Unpatch(original, HarmonyPatchType.All, harmonyId);
        }
    }

    [Test]
    public static void PatchesThatWereRemovedAreNotInPlace()
    {
        using var restorer = PinState();
        ApplyPatches(restorer);

        RemoveOnlyPatchesOf(IlyvionModTests.CustomHarmonyId);

        var patches = new RunningModPatches();
        Expect.IsTrue(patches.KnowsPatchesOf(Laboratory), "The patches are known");
        Expect.AreEqual(0, patches.PatchedMethodsOf(Laboratory).Count);
        // The integration has patched the same methods with another Harmony id.
        Expect.IsTrue(MethodsPatchedByTheIntegration().Contains(PatchedMethod), "Integration");
    }

    [Test]
    public static void AnIntegrationsPatchesThatWereRemovedAreNotInPlace()
    {
        using var restorer = PinState();
        ApplyPatches(restorer);

        RemoveOnlyPatchesOf(IntegrationId);

        Expect.AreEqual(0, MethodsPatchedByTheIntegration().Count);
        Expect.IsTrue(PatchedMethods().Contains(PatchedMethod), "The mod's own patches remain");
    }

    [Test]
    public static void AMethodPatchedInSeveralWaysIsListedOnce()
    {
        using var restorer = PinState();
        ApplyPatches(restorer);
        _ = new Harmony(IlyvionModTests.CustomHarmonyId).Patch(
            AccessTools.Method(typeof(IlyvionModTests), nameof(IlyvionModTests.PatchTarget)),
            prefix: new HarmonyMethod(typeof(HealthWindowTests), nameof(EmptyPrefix))
        );

        Expect.AreEqual(
            "ilyvion.Laboratory.Tests.IlyvionModTests.PatchTarget(): prefix, postfix",
            string.Join(
                "\n",
                PatchedMethods().Where(m => m.Contains(".PatchTarget(", StringComparison.Ordinal))
            )
        );
    }

    private static void EmptyPrefix() { }

    [Test]
    public static void TheReportListsThePatchesAndIntegrations()
    {
        using var restorer = PinState();
        ApplyPatches(restorer);
        var methods = PatchedMethods();

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        var expected = string.Join(
            "\n  ",
            [
                "### Patches in place\n\n- ```text",
                Laboratory.Name,
                $"Integration with {Laboratory.Name} (ilyvion.laboratory): active",
                $"  Patched methods: {methods.Count}",
                .. methods.Select(method => $"  {method}"),
                "Integration with ilyvion.no.such.mod: skipped, the mod isn't active",
                $"Methods patched by the mod itself: {methods.Count}",
                .. methods,
                "```\n",
            ]
        );
        Expect.IsTrue(report.Contains(expected, StringComparison.Ordinal), report);
    }

    private const string VersionKeys = HealthKeys + "Versions.";

    /// <summary>
    /// A version check of the Laboratory, about itself, while <paramref name="installed"/> is
    /// installed.
    /// </summary>
    internal static VersionCheckResult Check(string? installed, string? min, string? max = null)
    {
        _ = VersionCheck.TryParseModVersion(installed, out var version);
        return new VersionCheckResult(
            "Checking mod",
            Laboratory,
            CheckedMod.Active(Laboratory.ModMetaData),
            installed,
            version,
            min == null ? null : new Version(min),
            max == null ? null : new Version(max)
        );
    }

    private static string VersionText(string key, string range, params NamedArgument[] installed) =>
        Translated(VersionKeys + key, ["Checking mod", Laboratory.Name, range, .. installed]);

    [Test]
    public static IEnumerator VersionChecksAreShownWithTheirOutcome()
    {
        using var restorer = PinState();
        var min = Translated(VersionKeys + "Range.Min", "1.2");
        var max = Translated(VersionKeys + "Range.Max", "1.4");
        var range = Translated(VersionKeys + "Range.MinMax", "1.2", "1.4");
        RunningVersionChecks.All =
        [
            Check("1.3-beta", "1.2", "1.4"),
            Check("newest", "1.2"),
            Check(null, "1.2"),
            Check("1.1", "1.2"),
            Check("1.5", null, "1.4"),
        ];

        yield return Draw(new HealthWindow());

        Expect.AreEqual(Translated(HealthKeys + "Tab.Versions"), string.Join(",", _tabs));
        Expect.IsTrue(_labels.Contains(Translated(HealthKeys + "Summary.Degraded", 1)), "Summary");
        ExpectDetails(
            Laboratory.Name,
            VersionText("TooOld", min, "1.1"),
            VersionText("TooNew", max, "1.5"),
            VersionText("Accepted", range, "1.3-beta"),
            VersionText("Unreadable", min, "newest"),
            VersionText("Unknown", min),
            // The tab's title is drawn after its contents.
            Translated(HealthKeys + "Tab.Versions")
        );
        Expect.AreEqual(
            "Degraded,Degraded,Healthy",
            string.Join(",", _icons.Skip(_icons.Count - 3)),
            "A version that couldn't be compared has no icon"
        );
    }

    [Test]
    public static IEnumerator AVersionThatCannotBeComparedDoesNotMakeAModIncomplete()
    {
        using var restorer = PinState();
        RunningVersionChecks.All = [Check("newest", "1.2"), Check(null, "1.2")];

        yield return Draw(new HealthWindow());

        Expect.IsTrue(_icons.All(status => status == HealthStatus.Healthy), "Everything is green");
    }

    [Test]
    public static void AMismatchWhoseWarningIsTurnedOffIsMarkedInTheWindowAndTheReport()
    {
        using var restorer = PinState();
        var check = Check("1.1", "1.2");
        RunningVersionChecks.All = [check];
        var turnedOff = Translated(VersionKeys + "TurnedOff");
        const string ReportMark = "(the player turned off the warning about this)";

        var mismatch = RunningVersionChecks.GetEvents().Single().Event;
        Expect.IsFalse(mismatch.DisplayText.Contains(turnedOff, StringComparison.Ordinal));
        Expect.IsFalse(mismatch.ReportText.Contains(ReportMark, StringComparison.Ordinal));

        IlyvionsLaboratoryMod._mod.Settings.Acknowledge(check.Mismatches);

        Expect.IsTrue(mismatch.DisplayText.EndsWith(turnedOff, StringComparison.Ordinal));
        Expect.IsTrue(mismatch.ReportText.EndsWith(ReportMark, StringComparison.Ordinal));
        Expect.AreEqual(HealthStatus.Degraded, HealthDisplay.Worst(RunningModHealth.GetAll()));
    }

    [Test]
    public static void TheReportListsTheVersionChecks()
    {
        using var restorer = PinState();
        RunningVersionChecks.All =
        [
            Check("1.3", "1.2", "1.4"),
            Check("newest", "1.2"),
            Check(null, null, "1.4"),
            Check("1.1", "1.2"),
        ];

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        var works = $"Checking mod works with {Laboratory.Name} (ilyvion.laboratory)";
        string[] expected =
        [
            $": incomplete\n\n- `{works} 1.2 and newer: 1.1 is installed, too old`\n",
            "### Version checks without problems\n\n"
                + $"- `{works} 1.2 to 1.4: 1.3 is installed, OK`\n"
                + $"- `{works} 1.2 and newer: not checked, the installed version 'newest' can't be read`\n"
                + $"- `{works} 1.4 and older: not checked, the installed version isn't known`\n\n",
        ];
        foreach (var part in expected)
        {
            Expect.IsTrue(report.Contains(part, StringComparison.Ordinal), report);
        }
    }

    /// <summary>
    /// Runs what the Laboratory does when the game throws away the running mods to load them again,
    /// without having the game do it.
    /// </summary>
    internal static void PretendModsAreReloaded()
    {
        var patches = Harmony.GetPatchInfo(
            AccessTools.Method(typeof(LoadedModManager), nameof(LoadedModManager.ClearDestroy))
        );
        foreach (var patch in patches?.Postfixes ?? Enumerable.Empty<Patch>())
        {
            if (patch.owner == IlyvionsLaboratoryMod._mod.Harmony.Id)
            {
                _ = patch.PatchMethod.Invoke(null, []);
            }
        }
    }

    // Regression guard: changing the language loads the mods again as new objects, but the old ones
    // stayed in the list, so a mod with problems was listed twice.
    [Test]
    public static void TheModsAreFoundAgainAfterTheGameHasReloadedThem()
    {
        using var restorer = PinState();
        var before = RunningModHealth.LaboratoryMods;

        PretendModsAreReloaded();

        Expect.IsFalse(ReferenceEquals(before, RunningModHealth.LaboratoryMods), "Kept the list");
        Expect.AreEqual(before.Count, RunningModHealth.LaboratoryMods.Count);
    }

    [Test]
    public static IEnumerator AnOpenWindowForgetsTheSelectedModWhenTheModsAreReloaded()
    {
        using var restorer = PinState();
        var window = new HealthWindow();
        window.Select(all: false, Laboratory);
        yield return Draw(window);
        ExpectDetails(Translated(HealthKeys + "Status.Healthy"));

        PretendModsAreReloaded();
        RunningVersionChecks.All = [];
        yield return Draw(window);

        ExpectDetails(Translated(HealthKeys + "Summary.Healthy"));
    }

    [Test]
    public static void VersionChecksAreFoundAgainAfterTheGameHasReloadedTheMods()
    {
        using var restorer = PinState();
        VersionCheckResult[] outdated = [Check("1.2", "1.2")];
        RunningVersionChecks.All = outdated;

        PretendModsAreReloaded();

        Expect.IsFalse(RunningVersionChecks.All.Contains(outdated[0]), "Kept the results");
    }

    private static VersionCheckResult MissingCheck(ModMetaData? installed) =>
        Check(null, "1.2") with
        {
            TargetMod = new CheckedMod("a.missing", "Missing mod", installed, false, null),
        };

    [TestCase(false, "NotInstalled", "not installed")]
    [TestCase(true, "NotActive", "installed, but not active")]
    public static void AModThatIsMissingMakesTheModThatNeedsItIncomplete(
        bool installed,
        string key,
        string reported
    )
    {
        using var restorer = PinState();
        RunningVersionChecks.All = [MissingCheck(installed ? Laboratory.ModMetaData : null)];

        var health = RunningModHealth.GetAll().Single(health => health.Mod == Laboratory);

        Expect.AreEqual(HealthStatus.Degraded, health.Status);
        var problem = health.Events.Single();
        Expect.AreEqual(
            Translated(
                VersionKeys + key,
                "Checking mod",
                "Missing mod",
                Translated(VersionKeys + "Range.Min", "1.2")
            ),
            problem.DisplayText
        );
        Expect.AreEqual(
            $"Checking mod works with Missing mod (a.missing) 1.2 and newer: {reported}",
            problem.ReportText
        );
    }

    // A mod without code isn't among the mods that reference the library.
    [Test]
    public static void AModThatOnlyHasAVersionCheckIsListed()
    {
        using var restorer = PinState();
        var mod = LoadedModManager.RunningMods.First(m =>
            !RunningModHealth.LaboratoryMods.Contains(m)
        );
        RunningVersionChecks.All = [Check("1.2", "1.2") with { RequiringMod = mod }];

        Expect.AreEqual(1, RunningModHealth.GetAll().Count(health => health.Mod == mod));
    }

    // The color can't be the only sign, for players who can't tell the colors apart.
    [Test]
    public static void EveryStatusHasItsOwnIconAndText()
    {
        var statuses = Enum.GetValues<HealthStatus>().ToList();

        Expect.IsTrue(statuses.All(status => HealthDisplay.IconOf(status) != null), "Has an icon");
        Expect.AreEqual(statuses.Count, statuses.Select(HealthDisplay.IconOf).Distinct().Count());
        Expect.AreEqual(
            statuses.Count,
            statuses.Select(s => Translated($"{HealthKeys}Status.{s}")).Distinct().Count()
        );
        Expect.IsTrue(statuses.All(s => $"{HealthKeys}Status.{s}".CanTranslate()), "Has a text");
    }

    [Test]
    [ErrorsAllowed("Could not patch Unknown.Target", "Could not patch Known.")]
    public static IEnumerator FakePatchProblemsAreShownInPlaceOfTheRealOnes()
    {
        using var restorer = PinState();
        RecordProblems();

        foreach (var (label, create) in FakePatchProblems.Scenarios)
        {
            FakePatchProblems.Shown = create();
            yield return Draw(new HealthWindow());

            var shown = FakePatchProblems.Shown;
            Expect.AreEqual(shown == null, _labels.Contains(Skipped("patch Known.Skipped")), label);
            Expect.AreEqual(
                shown is { Count: 0 },
                _labels.Contains(Translated(HealthKeys + "Summary.Healthy")),
                label
            );
            Expect.IsTrue(
                shown == null || shown.All(problem => _labels.Contains(problem.DisplayText)),
                label
            );
            // Problems that count as the same one can't be in the real list together.
            Expect.IsTrue(
                shown == null
                    || shown.All(problem => shown.Count(problem.ReportsSameProblemAs) == 1),
                label
            );
        }
        Expect.AreEqual(3, DiagnosticsRegistry.Current.GetEvents().Count, "Real problems kept");
    }

    private sealed class TestWindow(Vector2 size, Action<Rect> draw) : Window
    {
        public override Vector2 InitialSize => size;

        public override void DoWindowContents(Rect inRect) => draw(inRect);
    }
}
