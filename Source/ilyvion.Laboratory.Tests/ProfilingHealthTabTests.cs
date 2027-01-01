// ProfilingHealthTabTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Diagnostics;
using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;
#if v1_7_OR_GREATER
using Waylith.Profiling;
#endif

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class ProfilingHealthTabTests
{
    private const string ProfilingKeys = HealthKeys + "Profiling.";

    private static string Format(double milliseconds, string format) =>
        milliseconds.ToString(format, System.Globalization.CultureInfo.CurrentCulture);

    private static string Details(double perFrame, double perCall, double longest, int calls) =>
        Translated(
            ProfilingKeys + "Details",
            Format(perFrame, "0.000"),
            Format(perCall, "0.00000"),
            Format(longest, "0.00000"),
            calls
        );

    private static string Total(double perFrame) =>
        Translated(ProfilingKeys + "Total", Format(perFrame, "0.000"));

    /// <summary>
    /// Starts measuring, and lets two frames pass in which the Laboratory's mod runs code that takes
    /// 6 ms, 4 of them in two runs of code inside it, which take 1 and 3 ms.
    /// </summary>
    internal static void RunMeasuredCode(StateRestorer restorer)
    {
        var milliseconds = 0L;
        var meter = new ProfilerMeter(() => milliseconds * Stopwatch.Frequency / 1000L);
        restorer.OnDispose(meter.Stop);
        meter.AddFrame();
        meter.AddFrame();

        using var outer = IlyvionsLaboratoryMod._mod.Profile("outer");
        milliseconds += 2;
        for (var i = 0; i < 2; i++)
        {
            using var inner = IlyvionsLaboratoryMod._mod.Profile("inner");
            milliseconds += 1 + (2 * i);
        }
    }

    [Test]
    public static IEnumerator EachLabelOfTheSelectedModIsShownWithItsTimes()
    {
        using var restorer = PinState();
        RunMeasuredCode(restorer);
        var window = new HealthWindow();
        window.Select(all: false, HealthWindowTests.Laboratory);

        yield return Draw(window);

        Expect.AreEqual(Translated(HealthKeys + "Tab.Profiling"), string.Join(",", _tabs));
        Expect.IsTrue(_icons.All(status => status == HealthStatus.Healthy), "Everything is green");
        ExpectDetails(
            Total(3d),
            "inner",
            Details(2d, 2d, 3d, 2),
            "outer",
            Details(3d, 6d, 6d, 1),
            // The tab's title is drawn after its contents.
            Translated(HealthKeys + "Tab.Profiling")
        );
    }

    [Test]
    public static IEnumerator OnlyTheTotalsAreShownWhenAllModsAreSelected()
    {
        using var restorer = PinState();
        RunMeasuredCode(restorer);

        yield return Draw(new HealthWindow());

        ExpectDetails(
            HealthWindowTests.Laboratory.Name,
            Total(3d),
            Translated(HealthKeys + "Tab.Profiling")
        );
    }

    [Test]
    public static void TheReportListsTheTimes()
    {
        using var restorer = PinState();
        RunMeasuredCode(restorer);

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        var expected = string.Join(
            "\n  ",
            "### Measured code\n\n- ```text",
            HealthWindowTests.Laboratory.Name,
            "All measured code together: 3.000 ms per frame",
            "inner: 2.000 ms per frame, 2.00000 ms per call, 3.00000 ms at most (2 calls)",
            "outer: 3.000 ms per frame, 6.00000 ms per call, 6.00000 ms at most (1 calls)",
            "```\n"
        );
        Expect.IsTrue(report.Contains(expected, StringComparison.Ordinal), report);
    }

    /// <summary>
    /// Has the Laboratory's mod begin a scope on another thread and one that it never disposes, and
    /// lets enough frames pass for the latter to be noticed.
    /// </summary>
    private static void RunCodeThatIsNotMeasured(ProfilerMeter meter)
    {
        var assembly = typeof(IlyvionsLaboratoryMod).Assembly;
        var thread = new Thread(() => meter.Begin(assembly, "threaded <a>").Dispose());
        thread.Start();
        thread.Join();
        _ = meter.Begin(assembly, "forgotten <b>");
        meter.AddFrame();
        meter.AddFrame();
    }

    private static string OtherThreads =>
        Translated(ProfilingKeys + "OtherThreads", "threaded <a>");

    private static string Undisposed => Translated(ProfilingKeys + "Undisposed", "forgotten <b>");

    [TestCase(true)]
    [TestCase(false)]
    public static IEnumerator AModWithoutTimesIsShownWithTheReasons(bool allMods)
    {
        using var restorer = PinState();
        var meter = new ProfilerMeter(() => 0);
        restorer.OnDispose(meter.Stop);
        meter.AddFrame();
        RunCodeThatIsNotMeasured(meter);
        var window = new HealthWindow();
        window.Select(allMods, allMods ? null : HealthWindowTests.Laboratory);

        yield return Draw(window);

        Expect.IsTrue(_icons.All(status => status == HealthStatus.Healthy), "Everything is green");
        ExpectDetails(OtherThreads, Undisposed, Translated(HealthKeys + "Tab.Profiling"));
        Expect.IsFalse(_labels.Contains(Total(0d)), "A total of nothing is shown");
    }

    [Test]
    public static IEnumerator TheReasonsAreShownBetweenTheTotalAndTheTimes()
    {
        using var restorer = PinState();
        RunMeasuredCode(restorer);
        RunCodeThatIsNotMeasured(ProfilerMeter.Current!);
        var window = new HealthWindow();
        window.Select(all: false, HealthWindowTests.Laboratory);

        yield return Draw(window);

        // Twice as many frames as without the code that isn't measured.
        ExpectDetails(
            Total(1.5d),
            OtherThreads,
            Undisposed,
            "inner",
            Details(1d, 2d, 3d, 2),
            "outer",
            Details(1.5d, 6d, 6d, 1),
            Translated(HealthKeys + "Tab.Profiling")
        );
    }

    [Test]
    public static void TheReportSaysWhatIsNotMeasured()
    {
        using var restorer = PinState();
        RunMeasuredCode(restorer);
        RunCodeThatIsNotMeasured(ProfilerMeter.Current!);

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        var expected = string.Join(
            "\n  ",
            "All measured code together: 1.500 ms per frame",
            "Ran on another thread, which isn't measured: threaded <a>",
            "Not always disposed, so its times and those of all code together lack some runs: forgotten <b>",
            "inner: 1.000 ms per frame"
        );
        Expect.IsTrue(report.Contains(expected, StringComparison.Ordinal), report);
    }

    private static void Measure()
    {
        using var _ = IlyvionsLaboratoryMod._mod.Profile("measured");
    }

#if v1_7_OR_GREATER
    /// <summary>
    /// The label of each piece of code in the frames that the game's frame profiler has recorded,
    /// after the label of the code around it.
    /// </summary>
    private static HashSet<string> RecordedPaths()
    {
        HashSet<string> paths = [];
        using var reading = FrameProfiler.BeginRead();
        for (var i = 0; i < FrameProfiler.HistoryCount; i++)
        {
            if (!FrameProfiler.TryGetHistorySnapshot(i, out var frame))
            {
                continue;
            }
            Expect.AreEqual(0, frame.unbalancedEnds, "Scopes ended without having begun");
            foreach (var entry in frame.pathEntries.Take(frame.pathEntryCount))
            {
                var parent = ProfilerPathTable.Entries[entry.pathId].parentPathId;
                _ = paths.Add(
                    FrameProfiler.GetLabel(FrameProfiler.PathLabel(parent))
                        + " > "
                        + FrameProfiler.GetLabel(FrameProfiler.PathLabel(entry.pathId))
                );
            }
        }
        return paths;
    }

    private static void RunNestedCode()
    {
        using var outer = IlyvionsLaboratoryMod._mod.Profile("outer");
        using var inner = IlyvionsLaboratoryMod._mod.Profile("inner");
    }

    // The mod health window isn't open, so this also shows that neither needs the other.
    [Test]
    public static IEnumerator TheGamesFrameProfilerShowsTheCodeWithTheModsName()
    {
        using var restorer = PinState();
        var wasEnabled = FrameProfiler.Enabled;
        restorer.OnDispose(() => FrameProfiler.SetEnabled(wasEnabled));
        FrameProfiler.SetEnabled(false);
        RunNestedCode();
        FrameProfiler.SetEnabled(true);
        yield return null;

        var name = HealthWindowTests.Laboratory.Name;
        var expected = $"{name}: outer > {name}: inner";
        HashSet<string> paths = [];
        for (var frame = 0; frame < 300 && !paths.Contains(expected); frame++)
        {
            RunNestedCode();
            yield return null;
            paths = RecordedPaths();
        }

        Expect.IsTrue(paths.Contains(expected), string.Join("\n", paths));
        Expect.IsTrue(ProfilerMeter.Current == null, "Not measured for the health window");
    }
#endif

    [Test]
    public static IEnumerator CodeIsOnlyMeasuredWhileTheWindowIsOpen()
    {
        using var restorer = PinState();
        Expect.IsTrue(ProfilerMeter.Current == null, "Not measured before");
        Measure();
        var window = new HealthWindow();

        Find.WindowStack.Add(window);
        try
        {
            for (var frame = 0; frame < 300 && ProfilerMeter.Current == null; frame++)
            {
                yield return null;
            }
            var meter = ProfilerMeter.Current;
            Expect.IsTrue(meter != null, "Measured while open");
            Measure();
            Expect.AreEqual(1, meter!.GetTimes().Single().Calls, "Calls");

            var frames = meter.Frames;
            yield return null;
            yield return null;
            Expect.IsTrue(meter.Frames > frames, "Frames are counted");
        }
        finally
        {
            _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
        }

        yield return null;
        Expect.IsTrue(ProfilerMeter.Current == null, "Not measured once closed");
    }
}
