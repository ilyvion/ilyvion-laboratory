// CoroutinesHealthTabTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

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
            "new: not started, started 0 ticks ago",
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
