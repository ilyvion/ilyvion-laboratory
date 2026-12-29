// ProfilingHealthTabTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;
using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class ProfilingHealthTabTests
{
    private const string ProfilingKeys = HealthKeys + "Profiling.";

    private static string Format(double milliseconds, string format) =>
        milliseconds.ToString(format, System.Globalization.CultureInfo.CurrentCulture);

    private static string Details(double perFrame, double perCall, int calls) =>
        Translated(
            ProfilingKeys + "Details",
            Format(perFrame, "0.000"),
            Format(perCall, "0.00000"),
            calls
        );

    private static string Total(double perFrame) =>
        Translated(ProfilingKeys + "Total", Format(perFrame, "0.000"));

    /// <summary>
    /// Starts measuring, and lets two frames pass in which the Laboratory's mod runs code that takes
    /// 4 ms, 2 of them in two runs of code inside it.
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
            milliseconds++;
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
            Total(2d),
            "inner",
            Details(1d, 1d, 2),
            "outer",
            Details(2d, 4d, 1),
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
            Total(2d),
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
            "All measured code together: 2.000 ms per frame",
            "inner: 1.000 ms per frame, 1.00000 ms per call (2 calls)",
            "outer: 2.000 ms per frame, 4.00000 ms per call (1 calls)",
            "```\n"
        );
        Expect.IsTrue(report.Contains(expected, StringComparison.Ordinal), report);
    }

    private static void Measure()
    {
        using var _ = IlyvionsLaboratoryMod._mod.Profile("measured");
    }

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
