// RunningHarmonyReferencesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class RunningHarmonyReferencesTests
{
    private static readonly Version _older = new(1, 0, 0, 0);

    private static ModContentPack Laboratory => HealthWindowTests.Laboratory;

    private static string StartOfItem =>
        $"{Laboratory.Name} [{Laboratory.PackageIdPlayerFacing}]: Harmony ";

    private static void ExpectLaboratoryIn(HealthReportSection section)
    {
        Expect.AreEqual(1, section.Items.Count, "Listed mods");
        Expect.IsTrue(
            section.Items[0].StartsWith(StartOfItem, StringComparison.Ordinal),
            section.Items[0]
        );
    }

    [Test]
    public static void AModIsOnlyListedWhileAnOlderHarmonyIsRunning()
    {
        ExpectLaboratoryIn(RunningHarmonyReferences.CreateSection(_older, [Laboratory]));
        Expect.AreEqual(
            0,
            RunningHarmonyReferences
                .CreateSection(new Version(99, 0, 0, 0), [Laboratory])
                .Items.Count,
            "Listed mods while a newer Harmony is running"
        );
    }

    [Test]
    public static void AModWhoseAssembliesTheGameLeftOutIsListed()
    {
        using var restorer = new StateRestorer();
        var assemblies = Laboratory.assemblies;
        restorer.Set(() => assemblies.loadedAssemblies, v => assemblies.loadedAssemblies = v, []);

        ExpectLaboratoryIn(RunningHarmonyReferences.CreateSection(_older, [Laboratory]));
    }

    [Test]
    public static void TheHealthReportListsTheModsWithoutCallingThemAProblem()
    {
        using var restorer = HealthState.Pin();
        var section = RunningHarmonyReferences.CreateSection(_older, [Laboratory]);

        RunningHarmonyReferences.Section = section;
        var mods = RunningModHealth.GetAll();
        var report = RunningHealthReport.Create(mods);

        Expect.IsTrue(
            report.Contains(
                $"### {section.Title}\n\n- `{section.Items[0]}`\n",
                StringComparison.Ordinal
            ),
            report
        );
        Expect.IsTrue(report.Contains("No problems found.", StringComparison.Ordinal), report);
        Expect.AreEqual(
            HealthStatus.Healthy,
            mods.Single(health => health.Mod == Laboratory).Status
        );
    }
}
