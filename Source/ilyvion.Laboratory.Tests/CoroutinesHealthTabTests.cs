// CoroutinesHealthTabTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class CoroutinesHealthTabTests
{
    private const string CoroutineKeys = HealthKeys + "Coroutines.";

    private static ModContentPack Laboratory => IlyvionsLaboratoryMod._mod.Content;

    private static string Milliseconds(double value) =>
        value.ToString("0.000", System.Globalization.CultureInfo.CurrentCulture);

    /// <summary>Makes a new scheduler the current game's, although there is no game.</summary>
    private static CoroutineScheduler PinScheduler(StateRestorer restorer)
    {
        var scheduler = new CoroutineScheduler();
        restorer.Set(
            () => CoroutineScheduler.GetCurrentScheduler,
            v => CoroutineScheduler.GetCurrentScheduler = v,
            () => scheduler
        );
        return scheduler;
    }

    /// <summary>
    /// Starts coroutines in each state, and runs them for two ticks in which the running one takes 4
    /// milliseconds each.
    /// </summary>
    private static void StartCoroutines(CoroutineScheduler scheduler)
    {
        var now = 0L;
        scheduler.CostMeter = new CoroutineCostMeter(() => now);

        Coroutine Runs()
        {
            while (true)
            {
                now += System.Diagnostics.Stopwatch.Frequency / 250;
                yield return ResumeImmediately.Singleton;
            }
        }
        static Coroutine Waits(CoroutineHandle awaited)
        {
            yield return awaited.ResumeWhenOtherCoroutineIsCompleted();
        }

        var running = CoroutineScheduler.StartCoroutine(Runs(), debugHandle: "runs");
        _ = CoroutineScheduler.StartCoroutine(Waits(running), debugHandle: "waits");
        CoroutineScheduler.StartCoroutine(Waits(running), debugHandle: "paused").Pause();
        scheduler.Tick();
        scheduler.Tick();
        _ = CoroutineScheduler.StartCoroutine(Waits(running), debugHandle: "new");
    }

    [Test]
    public static IEnumerator CoroutinesAreShownWithTheirStateAgeAndCost()
    {
        using var restorer = PinState();
        StartCoroutines(PinScheduler(restorer));

        yield return Draw(new HealthWindow());

        Expect.AreEqual(Translated(HealthKeys + "Tab.Coroutines"), string.Join(",", _tabs));
        Expect.IsTrue(_icons.All(status => status == HealthStatus.Healthy), "Everything is green");
        ExpectDetails(
            Laboratory.Name,
            Translated(CoroutineKeys + "Total", Milliseconds(4d)),
            "runs",
            Translated(
                CoroutineKeys + "Details",
                Translated(CoroutineKeys + "State.Running"),
                2,
                Milliseconds(4d)
            ),
            "waits",
            Translated(
                CoroutineKeys + "Details",
                Translated(CoroutineKeys + "State.Waiting", "runs"),
                2,
                Milliseconds(0d)
            ),
            "paused",
            Translated(
                CoroutineKeys + "DetailsNotRun",
                Translated(CoroutineKeys + "State.Paused"),
                2
            ),
            "new",
            Translated(
                CoroutineKeys + "DetailsNotRun",
                Translated(CoroutineKeys + "State.NotStarted"),
                0
            ),
            // The tab's title is drawn after its contents.
            Translated(HealthKeys + "Tab.Coroutines")
        );
    }

    [Test]
    public static void TheReportListsTheCoroutines()
    {
        using var restorer = PinState();
        StartCoroutines(PinScheduler(restorer));

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        var expected = string.Join(
            "\n  ",
            "### Coroutines\n\n- ```text",
            Laboratory.Name,
            "All coroutines together: 4.000 ms per tick",
            "runs: running, started 2 ticks ago, 4.000 ms per run",
            "waits: waiting for runs, started 2 ticks ago, 0.000 ms per run",
            "paused: paused, started 2 ticks ago",
            "new: waiting for its first run, started 0 ticks ago",
            "```\n"
        );
        Expect.IsTrue(report.Contains(expected, StringComparison.Ordinal), report);
    }

    private const string DiagnosticsKeys = "ilyvion.Laboratory.Diagnostics.";

    private static CoroutineFailedEvent Failure(CoroutinePart part) =>
        new(
            "Some.Coroutine",
            part,
            new InvalidOperationException("outer", new ArgumentException("inner")),
            [typeof(IlyvionsLaboratoryMod).Assembly]
        );

    private static string FailureText(CoroutinePart part, int count) =>
        Translated(
            $"{DiagnosticsKeys}CoroutineFailed.{part}",
            "Some.Coroutine",
            count,
            "outer\ninner"
        );

    [Test]
    public static IEnumerator FailedCoroutinesAreShownWithoutAGame()
    {
        using var restorer = PinState();
        restorer.Set(
            () => CoroutineScheduler.GetCurrentScheduler,
            v => CoroutineScheduler.GetCurrentScheduler = v,
            () => null
        );
        var parts = Enum.GetValues<CoroutinePart>();
        foreach (var part in parts.Prepend(CoroutinePart.Body))
        {
            DiagnosticsRegistry.Current.Record(Failure(part));
        }

        yield return Draw(new HealthWindow());

        Expect.AreEqual(Translated(HealthKeys + "Tab.Coroutines"), string.Join(",", _tabs));
        Expect.IsTrue(_labels.Contains(Translated(HealthKeys + "Summary.Broken", 1, 0)), "Summary");
        ExpectDetails([
            Laboratory.Name,
            .. parts.Select(part => FailureText(part, part == CoroutinePart.Body ? 2 : 1)),
            // The tab's title is drawn after its contents.
            Translated(HealthKeys + "Tab.Coroutines"),
        ]);
    }

    private static void FailsLater() => throw new InvalidOperationException("expected");

    // Regression guard: the window said that a coroutine had stopped, which nobody had started.
    [Test]
    [WarningsAllowed("A delayed call of CoroutinesHealthTabTests.FailsLater")]
    [ErrorsAllowed("The failed callback of CoroutinesHealthTabTests.FailsLater")]
    public static IEnumerator AFailedDelayedCallIsNotShownAsACoroutine()
    {
        using var restorer = PinState();
        var scheduler = PinScheduler(restorer);
        restorer.Set(() => CacheClock.CurrentTick, v => CacheClock.CurrentTick = v, () => 0);
        _ = CoroutineScheduler.RunAfter(
            1,
            FailsLater,
            null,
            _ => throw new InvalidOperationException("again"),
            false
        );
        scheduler.Tick();
        scheduler.Tick();
        const string Name = $"{nameof(CoroutinesHealthTabTests)}.{nameof(FailsLater)}";

        yield return Draw(new HealthWindow());

        Expect.AreEqual(Translated(HealthKeys + "Tab.Coroutines"), string.Join(",", _tabs));
        ExpectDetails(
            Laboratory.Name,
            Translated(DiagnosticsKeys + "DelayedCallFailed.Failed", Name, 1, "expected"),
            Translated(DiagnosticsKeys + "DelayedCallFailed.FailedCallback", Name, 1, "again"),
            // The tab's title is drawn after its contents.
            Translated(HealthKeys + "Tab.Coroutines")
        );
    }

    private const string DelayedName = $"{nameof(CoroutinesHealthTabTests)}.{nameof(FailsLater)}";

    private static CoroutineHandle StartDelayedCall() =>
        CoroutineScheduler.RunAfter(10, FailsLater, null, null, false);

    /// <summary>
    /// Starts delayed calls that are waiting, paused and not yet counting down, in that order.
    /// </summary>
    private static void StartDelayedCalls(StateRestorer restorer)
    {
        var scheduler = PinScheduler(restorer);
        scheduler.CostMeter = new CoroutineCostMeter(() => 0L);
        restorer.Set(() => CacheClock.CurrentTick, v => CacheClock.CurrentTick = v, () => 0);
        _ = StartDelayedCall();
        StartDelayedCall().Pause();
        scheduler.Tick();
        scheduler.Tick();
        _ = StartDelayedCall();
    }

    // Regression guard: a waiting call was listed like a coroutine that waits for ResumeAfterTicks,
    // which nobody had started.
    [Test]
    public static IEnumerator WaitingDelayedCallsAreNotShownAsCoroutines()
    {
        using var restorer = PinState();
        StartDelayedCalls(restorer);

        yield return Draw(new HealthWindow());

        ExpectDetails(
            Laboratory.Name,
            Translated(CoroutineKeys + "Total", Milliseconds(0d)),
            DelayedName,
            Details("Delayed", 2),
            DelayedName,
            Details("Paused", 2),
            DelayedName,
            Details("Delayed", 0),
            // The tab's title is drawn after its contents.
            Translated(HealthKeys + "Tab.Coroutines")
        );

        static string Details(string state, int ticks)
        {
            return Translated(
                CoroutineKeys + "DetailsDelayedCall",
                Translated(CoroutineKeys + "State." + state),
                ticks
            );
        }
    }

    [Test]
    public static void TheReportTellsWaitingDelayedCallsFromCoroutines()
    {
        using var restorer = PinState();
        StartDelayedCalls(restorer);

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        var expected = string.Join(
            "\n  ",
            "All coroutines together: 0.000 ms per tick",
            DelayedName + ": delayed call, waiting for the delay to end, asked for 2 ticks ago",
            DelayedName + ": delayed call, paused, asked for 2 ticks ago",
            DelayedName + ": delayed call, waiting for the delay to end, asked for 0 ticks ago",
            "```\n"
        );
        Expect.IsTrue(report.Contains(expected, StringComparison.Ordinal), report);
    }

    [Test]
    public static IEnumerator PausingAndCancellingADelayedCallDoNotMentionCoroutines()
    {
        using var restorer = PinState();
        _ = PinScheduler(restorer);
        restorer.Set(() => CacheClock.CurrentTick, v => CacheClock.CurrentTick = v, () => 0);
        var handle = StartDelayedCall();
        Prefs.data.devMode = true;
        CloseWindowsOpenedByTheTest(restorer);
        var window = new HealthWindow();

        yield return DrawWithButtons(window, click: 1);

        Expect.IsTrue(handle.IsPausedItself, "The call is paused");
        ExpectOnlyTooltipsOfDelayedCalls("Pause", "Unpause", "Cancel");

        yield return DrawWithButtons(window, click: 0);

        ExpectOnlyTooltipsOfDelayedCalls("Unpause", "Cancel");
        var dialog = Find.WindowStack.Windows.OfType<Dialog_MessageBox>().Last();
        Expect.AreEqual(
            Translated(CoroutineKeys + "Cancel.ConfirmDelayedCall", DelayedName),
            dialog.text.ToString()
        );
        dialog.buttonAAction();
        Expect.IsTrue(handle.IsCancelled, "The call is cancelled");

        static void ExpectOnlyTooltipsOfDelayedCalls(params string[] buttons)
        {
            var all = string.Join("\n---\n", _tooltips);
            foreach (var button in buttons)
            {
                var key = $"{CoroutineKeys}{button}.Tip";
                Expect.IsTrue(_tooltips.Contains(Translated(key + "DelayedCall")), all);
                Expect.IsFalse(_tooltips.Contains(Translated(key, 0)), all);
            }
        }
    }

    // Regression guard: the window said that a coroutine had stopped, also while the callback was
    // still called.
    [Test]
    public static IEnumerator FailedRecurringCallbacksAreShownWithWhetherTheyWereStopped()
    {
        using var restorer = PinState();
        _ = PinScheduler(restorer);
        foreach (var failure in Enum.GetValues<RecurringCallbackFailure>())
        {
            DiagnosticsRegistry.Current.Record(
                new RecurringCallbackFailedEvent(
                    $"Some.{failure}",
                    failure,
                    new InvalidOperationException("expected"),
                    [typeof(IlyvionsLaboratoryMod).Assembly]
                )
            );
        }

        yield return Draw(new HealthWindow());

        Expect.AreEqual(Translated(HealthKeys + "Tab.Coroutines"), string.Join(",", _tabs));
        ExpectDetails(
            Laboratory.Name,
            Translated(
                DiagnosticsKeys + "RecurringCallbackFailed.Failed",
                "Some.Failed",
                1,
                "expected"
            ),
            Translated(
                DiagnosticsKeys + "RecurringCallbackFailed.Stopped",
                "Some.Stopped",
                1,
                "expected"
            ),
            Translated(
                DiagnosticsKeys + "RecurringCallbackFailed.FailedCallback",
                "Some.FailedCallback",
                1,
                "expected"
            ),
            // The tab's title is drawn after its contents.
            Translated(HealthKeys + "Tab.Coroutines")
        );
    }

    // The report lists the events of a mod by itself.
    [Test]
    public static void TheReportListsAFailedCoroutineOnlyAsAProblem()
    {
        using var restorer = PinState();
        _ = PinScheduler(restorer);
        DiagnosticsRegistry.Current.Record(Failure(CoroutinePart.Body));

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        Expect.IsTrue(
            report.Contains("Coroutine Some.Coroutine failed:\n", StringComparison.Ordinal),
            report
        );
        Expect.IsFalse(report.Contains("### Coroutines", StringComparison.Ordinal), report);
    }

    private sealed class Cache : IFailableCache
    {
        public bool IsFailed { get; set; } = true;
    }

    [Test]
    public static IEnumerator ACachedValueIsShownAsFailingUntilItIsUpdated()
    {
        using var restorer = PinState();
        _ = PinScheduler(restorer);
        var cache = new Cache();
        DiagnosticsRegistry.Current.Record(
            new CacheUpdateFailedEvent(
                cache,
                "Some.Updater",
                new InvalidOperationException("expected"),
                [typeof(IlyvionsLaboratoryMod).Assembly]
            )
        );
        var window = new HealthWindow();

        yield return Draw(window);

        Expect.AreEqual(Translated(HealthKeys + "Tab.Caches"), string.Join(",", _tabs));
        Expect.AreEqual(HealthStatus.Degraded, _icons.Last());
        ExpectDetails(
            Laboratory.Name,
            Translated(DiagnosticsKeys + "CacheUpdate.Failing", "Some.Updater", 1, "expected"),
            Translated(HealthKeys + "Tab.Caches")
        );

        cache.IsFailed = false;
        yield return Draw(window);

        Expect.IsTrue(_icons.All(status => status == HealthStatus.Healthy), "Everything is green");
        ExpectDetails(
            Laboratory.Name,
            Translated(DiagnosticsKeys + "CacheUpdate.Recovered", "Some.Updater", 1, "expected"),
            Translated(HealthKeys + "Tab.Caches")
        );
    }

    // A list isn't in the assembly of the mod that made it, and nothing else tells whose it is.
    [Test]
    public static IEnumerator ACoroutineOfAnUnknownModIsShownWithAllMods()
    {
        using var restorer = PinState();
        _ = PinScheduler(restorer);
        List<IResumeCondition> conditions = [ResumeImmediately.Singleton];
        _ = CoroutineScheduler.StartCoroutine(conditions, debugHandle: "ownerless");

        yield return Draw(new HealthWindow());

        var name = _labels.IndexOf("ownerless");
        Expect.IsTrue(name > 0, "The coroutine is shown");
        Expect.AreEqual(UnknownMod, _labels[name - 1]);
    }

    // The tab would come and go with every short coroutine otherwise.
    [Test]
    public static IEnumerator TheCostOfAModStaysShownWhenItsCoroutinesHaveEnded()
    {
        using var restorer = PinState();
        var scheduler = PinScheduler(restorer);
        var handle = CoroutineScheduler.StartCoroutine(Ends());
        scheduler.CostMeter = new CoroutineCostMeter(() => 0L);
        scheduler.Tick();
        Expect.IsTrue(handle.IsCompleted, "The coroutine has ended");

        yield return Draw(new HealthWindow());

        ExpectDetails(
            Laboratory.Name,
            Translated(CoroutineKeys + "Total", Milliseconds(0d)),
            Translated(HealthKeys + "Tab.Coroutines")
        );

        static Coroutine Ends()
        {
            yield break;
        }
    }

    // The buttons of the last frame, as their labels, with '-' before those that are disabled.
    private static readonly List<string> _buttons = [];
    private static readonly HashSet<string> _tooltips = [];
    private static int _buttonsFrame;
    private static int _buttonToClick = -1;

    private static void RecordButton(string label, bool enabled, ref bool __result)
    {
        if (Event.current.type != EventType.Repaint)
        {
            return;
        }
        if (_buttonsFrame != Time.frameCount)
        {
            _buttonsFrame = Time.frameCount;
            _buttons.Clear();
        }
        if (_buttons.Count == _buttonToClick)
        {
            _buttonToClick = -1;
            __result = true;
        }
        _buttons.Add(enabled ? label : "-" + label);
    }

    private static void RecordTooltip(TipSignal tip)
    {
        if (tip.text != null)
        {
            _ = _tooltips.Add(tip.text);
        }
    }

    /// <summary>
    /// Draws <paramref name="window"/> and records its buttons and tooltips. The button numbered
    /// <paramref name="click"/> is clicked in the first frame.
    /// </summary>
    private static IEnumerator DrawWithButtons(HealthWindow window, int click = -1)
    {
        _buttons.Clear();
        _tooltips.Clear();
        _buttonToClick = click;
        using var buttons = new ScopedMethodHook(
            AccessTools.Method(
                typeof(UI.IlyvionWidgets),
                nameof(UI.IlyvionWidgets.DisableableButtonText)
            ),
            postfix: new HarmonyMethod(typeof(CoroutinesHealthTabTests), nameof(RecordButton))
        );
        using var tooltips = new ScopedMethodHook(
            AccessTools.Method(
                typeof(TooltipHandler),
                nameof(TooltipHandler.TipRegion),
                [typeof(Rect), typeof(TipSignal)]
            ),
            prefix: new HarmonyMethod(typeof(CoroutinesHealthTabTests), nameof(RecordTooltip))
        );
        yield return Draw(window);
        Expect.AreEqual(-1, _buttonToClick, "Button left to click");
    }

    private static string Buttons(params string[] keys) =>
        string.Join(
            ",",
            keys.Select(key =>
                key[0] == '-'
                    ? "-" + Translated(CoroutineKeys + key[1..])
                    : Translated(CoroutineKeys + key)
            )
        );

    private static void ExpectTooltip(string key, NamedArgument argument) =>
        Expect.IsTrue(_tooltips.Contains(Translated(CoroutineKeys + key, argument)), key);

    /// <summary>Starts 'parent', which starts 'child', and returns them in that order.</summary>
    private static CoroutineHandle[] StartParentAndChild(CoroutineScheduler scheduler)
    {
        CoroutineHandle? child = null;
        static Coroutine Waits()
        {
            yield return new ResumeWhenTrue(() => false);
        }
        Coroutine StartsChild()
        {
            child = CoroutineScheduler.StartCoroutine(Waits(), debugHandle: "child");
            yield return new ResumeWhenTrue(() => false);
        }

        var parent = CoroutineScheduler.StartCoroutine(StartsChild(), debugHandle: "parent");
        scheduler.Tick();
        return [parent, child!];
    }

    [Test]
    public static void TheReportNamesTheCoroutineThatKeepsAnotherPaused()
    {
        using var restorer = PinState();
        var family = StartParentAndChild(PinScheduler(restorer));
        family[0].Pause();

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        Expect.IsTrue(report.Contains("parent: paused, started", StringComparison.Ordinal), report);
        Expect.IsTrue(
            report.Contains("child: paused along with parent, started", StringComparison.Ordinal),
            report
        );
    }

    [Test]
    public static IEnumerator CoroutinesOnlyHaveButtonsInDevMode()
    {
        using var restorer = PinState();
        _ = StartParentAndChild(PinScheduler(restorer));

        yield return DrawWithButtons(new HealthWindow());
        Expect.AreEqual("", string.Join(",", _buttons));

        Prefs.data.devMode = true;
        yield return DrawWithButtons(new HealthWindow());
        Expect.AreEqual(Buttons("Cancel", "Pause", "Cancel", "Pause"), string.Join(",", _buttons));
    }

    [Test]
    public static IEnumerator ACoroutinePausedThroughItsParentCanOnlyBeUnpausedWithIt()
    {
        using var restorer = PinState();
        var family = StartParentAndChild(PinScheduler(restorer));
        Prefs.data.devMode = true;
        var window = new HealthWindow();

        yield return DrawWithButtons(window, click: 1);

        Expect.IsTrue(family[0].IsPausedItself, "The parent is paused");
        Expect.IsFalse(family[1].IsPausedItself, "The child is only paused through it");
        Expect.AreEqual(
            Buttons("Cancel", "Unpause", "Cancel", "-Unpause"),
            string.Join(",", _buttons)
        );
        ExpectTooltip("Pause.Tip", 1);
        ExpectTooltip("Unpause.Tip", 1);
        ExpectTooltip("Unpause.PausedAlongWith", "parent");
        Expect.IsTrue(
            _labels.Any(label =>
                label.Contains(
                    Translated(CoroutineKeys + "State.PausedAlongWith", "parent"),
                    StringComparison.Ordinal
                )
            ),
            "The state names the parent"
        );

        yield return DrawWithButtons(window, click: 1);

        Expect.IsFalse(family[0].IsPaused, "The parent is unpaused");
        Expect.IsFalse(family[1].IsPaused, "The child is unpaused");
    }

    // The game removes what is in angle brackets from the arguments of translations.
    [Test]
    public static IEnumerator TheNamesOfOtherCoroutinesKeepTheirTypeArguments()
    {
        using var restorer = PinState();
        var scheduler = PinScheduler(restorer);
        CoroutineHandle? child = null;
        var parent = CoroutineScheduler.StartCoroutine(
            StartsChild(),
            debugHandle: "Parent<Foo>.Run"
        );
        _ = CoroutineScheduler.StartCoroutine(WaitsFor(parent), debugHandle: "waiting");
        scheduler.Tick();
        parent.Pause();
        Prefs.data.devMode = true;

        yield return DrawWithButtons(new HealthWindow());

        Expect.IsTrue(child!.IsPaused, "The child is paused through its parent");
        ExpectNamed(_tooltips, "Unpause.PausedAlongWith");
        ExpectNamed(_labels, "State.PausedAlongWith");
        ExpectNamed(_labels, "State.Waiting");

        static void ExpectNamed(IEnumerable<string> texts, string key)
        {
            var expected = Translated(CoroutineKeys + key, "NAME")
                .Replace("NAME", "Parent<Foo>.Run", StringComparison.Ordinal);
            Expect.IsTrue(
                texts.Any(text => text.Contains(expected, StringComparison.Ordinal)),
                $"{key}: {string.Join("\n---\n", texts)}"
            );
        }
        static Coroutine WaitsFor(CoroutineHandle awaited)
        {
            yield return awaited.ResumeWhenOtherCoroutineIsCompleted();
        }
        static Coroutine Waits()
        {
            yield return new ResumeWhenTrue(() => false);
        }
        Coroutine StartsChild()
        {
            child = CoroutineScheduler.StartCoroutine(Waits(), debugHandle: "child");
            yield return new ResumeWhenTrue(() => false);
        }
    }

    [Test]
    public static IEnumerator ACoroutineIsOnlyCancelledOnceThatIsConfirmed()
    {
        using var restorer = PinState();
        var family = StartParentAndChild(PinScheduler(restorer));
        Prefs.data.devMode = true;
        var window = new HealthWindow();
        var before = Find.WindowStack.Windows.ToList();
        restorer.OnDispose(() =>
        {
            foreach (var opened in Find.WindowStack.Windows.Except(before).ToList())
            {
                _ = Find.WindowStack.TryRemove(opened, doCloseSound: false);
            }
        });

        yield return DrawWithButtons(window, click: 0);

        ExpectTooltip("Cancel.Tip", 1);
        Expect.IsFalse(family[0].IsCancelled, "Cancelled without asking");
        var dialog = Find.WindowStack.Windows.Except(before).OfType<Dialog_MessageBox>().Single();
        Expect.AreEqual(
            Translated(CoroutineKeys + "Cancel.Confirm", "parent")
                + "\n\n"
                + Translated(CoroutineKeys + "Cancel.ConfirmStarted", "child"),
            dialog.text.ToString()
        );

        dialog.buttonAAction();

        Expect.IsTrue(family.All(handle => handle.IsCancelled), "Both are cancelled");
        yield return DrawWithButtons(window);
        Expect.AreEqual("", string.Join(",", _buttons));
    }

    private static void CloseWindowsOpenedByTheTest(StateRestorer restorer)
    {
        var before = Find.WindowStack.Windows.ToList();
        restorer.OnDispose(() =>
        {
            foreach (var opened in Find.WindowStack.Windows.Except(before).ToList())
            {
                _ = Find.WindowStack.TryRemove(opened, doCloseSound: false);
            }
        });
    }

    private sealed class Ticked
    {
        public int Checks { get; private set; }

        public void CheckPower() => Checks++;

        public void CheckFuel() => Checks++;
    }

    // One coroutine makes the calls of all of a mod's callbacks with the same interval, which its
    // name doesn't show.
    [Test]
    public static IEnumerator PausingAndCancellingNameTheCallbacksThatStopAlong()
    {
        using var restorer = PinState();
        _ = PinScheduler(restorer);
        CoroutineScheduler.RunEvery(60, new Ticked().CheckPower, null, null);
        CoroutineScheduler.RunEvery(60, new Ticked().CheckPower, null, null);
        CoroutineScheduler.RunEvery(60, new Ticked().CheckFuel, null, null);
        CoroutineScheduler.RunEvery(250, new Ticked().CheckFuel, null, null);
        const string Names = "Ticked.CheckFuel\nTicked.CheckPower ×2";
        Prefs.data.devMode = true;
        CloseWindowsOpenedByTheTest(restorer);

        yield return DrawWithButtons(new HealthWindow(), click: 0);

        Expect.IsTrue(
            _tooltips.Contains(
                Translated(CoroutineKeys + "Pause.Tip", 0)
                    + "\n\n"
                    + Translated(CoroutineKeys + "Pause.TipCallbacks", Names)
            ),
            string.Join("\n---\n", _tooltips)
        );
        var dialog = Find.WindowStack.Windows.OfType<Dialog_MessageBox>().Last();
        Expect.AreEqual(
            Translated(CoroutineKeys + "Cancel.Confirm", "Every 60 ticks")
                + "\n\n"
                + Translated(CoroutineKeys + "Cancel.ConfirmCallbacks", Names),
            dialog.text.ToString()
        );
    }

    // Regression guard: the coroutine that waited failed because the player cancelled the other one,
    // which made its mod red.
    [Test]
    [WarningsAllowed("The resume condition of coroutine")]
    public static IEnumerator CancellingACoroutineThatAnotherWaitsForDoesNotBreakTheMod()
    {
        using var restorer = PinState();
        var scheduler = PinScheduler(restorer);
        var family = StartParentAndChild(scheduler);
        var waiting = CoroutineScheduler.StartCoroutine(
            WaitsFor(family[1]),
            debugHandle: "waiting"
        );
        scheduler.Tick();
        Prefs.data.devMode = true;
        CloseWindowsOpenedByTheTest(restorer);

        yield return DrawWithButtons(new HealthWindow(), click: 0);
        var dialog = Find.WindowStack.Windows.OfType<Dialog_MessageBox>().Last();
        Expect.IsTrue(
            dialog
                .text.ToString()
                .EndsWith(
                    Translated(CoroutineKeys + "Cancel.ConfirmWaiting", "waiting"),
                    StringComparison.Ordinal
                ),
            dialog.text.ToString()
        );
        dialog.buttonAAction();
        scheduler.Tick();

        Expect.IsTrue(
            waiting.Exception is OperationCanceledException,
            "The waiting one has failed"
        );
        Expect.AreEqual(0, DiagnosticsRegistry.Current.GetEvents().Count, "Problems");

        static Coroutine WaitsFor(CoroutineHandle awaited)
        {
            yield return awaited.ResumeWhenOtherCoroutineSucceeds();
        }
    }

    [Test]
    public static IEnumerator CoroutinesAreOnlyMeasuredWhileTheWindowIsOpen()
    {
        using var restorer = PinState();
        var scheduler = PinScheduler(restorer);
        Expect.IsTrue(scheduler.CostMeter == null, "Not measured before");
        var window = new HealthWindow();

        Find.WindowStack.Add(window);
        try
        {
            for (var frame = 0; frame < 300 && scheduler.CostMeter == null; frame++)
            {
                yield return null;
            }
            Expect.IsTrue(scheduler.CostMeter != null, "Measured while open");
        }
        finally
        {
            _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
        }

        yield return null;
        Expect.IsTrue(scheduler.CostMeter == null, "Not measured once closed");
    }
}
