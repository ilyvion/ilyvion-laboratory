// CachesHealthTabTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class CachesHealthTabTests
{
    private const string CacheKeys = HealthKeys + "Caches.";

    private static ModContentPack Laboratory => IlyvionsLaboratoryMod._mod.Content;

    private static string Counts(double rate, int hits, int updates) =>
        Translated(
            CacheKeys + "Counts",
            rate.ToString("0.0", System.Globalization.CultureInfo.CurrentCulture) + "%",
            hits,
            updates
        );

    private static string Total(string counts) => Translated(CacheKeys + "Total", counts);

    /// <summary>
    /// Starts counting, and uses a cache three times with one update, and another only to update it.
    /// </summary>
    private static void UseCaches(StateRestorer restorer)
    {
        restorer.Set(
            () => CoroutineScheduler.GetCurrentScheduler,
            v => CoroutineScheduler.GetCurrentScheduler = v,
            () => null
        );
        restorer.Set(() => CacheClock.CurrentTick, v => CacheClock.CurrentTick = v, () => 0);
        var meter = new CacheMeter(() => 0);
        restorer.OnDispose(meter.Stop);
        meter.KeepCurrent();

        var used = new CachedValue<int>(() => 1) { DebugName = "used" };
        for (var i = 0; i < 4; i++)
        {
            _ = used.Value;
        }
        _ = new CachedValue<int>(0, updated: false) { DebugName = "never used" }.Update(1);
    }

    [Test]
    public static IEnumerator EachCacheOfTheSelectedModIsShownWithItsHitRate()
    {
        using var restorer = PinState();
        UseCaches(restorer);
        var window = new HealthWindow();
        window.Select(all: false, Laboratory);

        yield return Draw(window);

        Expect.AreEqual(Translated(HealthKeys + "Tab.Caches"), string.Join(",", _tabs));
        Expect.IsTrue(_icons.All(status => status == HealthStatus.Healthy), "Everything is green");
        ExpectDetails(
            Total(Counts(60d, 3, 2)),
            "never used",
            Counts(0d, 0, 1),
            "used",
            Counts(75d, 3, 1),
            // The tab's title is drawn after its contents.
            Translated(HealthKeys + "Tab.Caches")
        );
    }

    [Test]
    public static IEnumerator OnlyTheTotalsAreShownWhenAllModsAreSelected()
    {
        using var restorer = PinState();
        UseCaches(restorer);

        yield return Draw(new HealthWindow());

        ExpectDetails(
            Laboratory.Name,
            Total(Counts(60d, 3, 2)),
            Translated(HealthKeys + "Tab.Caches")
        );
    }

    [Test]
    public static void TheReportListsTheHitRates()
    {
        using var restorer = PinState();
        UseCaches(restorer);

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        var expected = string.Join(
            "\n  ",
            "### Cache hit rates\n\n- ```text",
            Laboratory.Name,
            "All caches together: 60.0% (3 hits, 2 updates)",
            "never used: 0.0% (0 hits, 1 updates)",
            "used: 75.0% (3 hits, 1 updates)",
            "```\n"
        );
        Expect.IsTrue(report.Contains(expected, StringComparison.Ordinal), report);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ReadFromPatchedMethod(CachedValue<int> cached) => cached.TryGetValue(out _);

    private static void EmptyPrefix() { }

    // The game runs a patched method as a generated one, which belongs to no mod.
    [Test]
    public static void ACacheUsedInAPatchedMethodIsNamedAfterThatMethod()
    {
        using var restorer = PinState();
        UseCaches(restorer);
        using var hook = new ScopedMethodHook(
            AccessTools.Method(typeof(CachesHealthTabTests), nameof(ReadFromPatchedMethod)),
            prefix: new HarmonyMethod(typeof(CachesHealthTabTests), nameof(EmptyPrefix))
        );

        _ = ReadFromPatchedMethod(new CachedValue<int>(0, updated: false));
        _ = ReadFromPatchedMethod(new CachedValue<int>(0, updated: true));

        var use = CacheMeter.Current!.GetUses().Last();
        Expect.AreEqual(
            $"{nameof(CachesHealthTabTests)}.{nameof(ReadFromPatchedMethod)}",
            use.Name
        );
        Expect.IsTrue(use.Owner == typeof(CachesHealthTabTests).Assembly, "Owner");
        Expect.AreEqual(1, use.Hits);
    }

    [Test]
    public static IEnumerator CachesAreOnlyCountedWhileTheWindowIsOpen()
    {
        using var restorer = PinState();
        Expect.IsTrue(CacheMeter.Current == null, "Not counted before");
        var window = new HealthWindow();

        Find.WindowStack.Add(window);
        try
        {
            for (var frame = 0; frame < 300 && CacheMeter.Current == null; frame++)
            {
                yield return null;
            }
            Expect.IsTrue(CacheMeter.Current != null, "Counted while open");
        }
        finally
        {
            _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
        }

        yield return null;
        Expect.IsTrue(CacheMeter.Current == null, "Not counted once closed");
    }
}
