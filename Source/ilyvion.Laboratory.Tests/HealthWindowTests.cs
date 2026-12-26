// HealthWindowTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class HealthWindowTests
{
    private const string DiagnosticsKeys = "ilyvion.Laboratory.Diagnostics.";
    private const string HealthKeys = "ilyvion.Laboratory.Health.";

    private static ModContentPack Laboratory => IlyvionsLaboratoryMod._mod.Content;

    // Translating with arguments changes the text's capitalization, even if there are none.
    private static string Translated(string key, params NamedArgument[] args) =>
        args.Length == 0 ? key.Translate() : key.Translate(args);

    private static string UnknownMod => Translated(DiagnosticsKeys + "UnknownMod");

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

    private static StateRestorer PinState()
    {
        var restorer = new StateRestorer();
        restorer.Set(
            () => DiagnosticsRegistry.Current,
            v => DiagnosticsRegistry.Current = v,
            new DiagnosticsRegistry()
        );
        restorer.Set(() => FakePatchProblems.Shown, v => FakePatchProblems.Shown = v, null);
        return restorer;
    }

    private static bool _recording;
    private static int _rowToClick = -1;
    private static int _buttons;
    private static readonly List<string> _labels = [];
    private static readonly List<HealthStatus> _icons = [];
    private static readonly List<string> _tabs = [];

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

    private static void RecordTab(Verse.TabRecord __instance)
    {
        if (_recording)
        {
            _tabs.Add(__instance.label);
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
    /// </summary>
    private static IEnumerator Draw(HealthWindow health, int clickRow = -1)
    {
        _rowToClick = clickRow;
        var repaints = 0;
        var window = new TestWindow(
            health.InitialSize,
            rect =>
            {
                if (Event.current.type == EventType.Repaint)
                {
                    repaints++;
                    _buttons = 0;
                    _labels.Clear();
                    _icons.Clear();
                    _tabs.Clear();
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
    private static void ExpectDetails(params string[] expected) =>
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
