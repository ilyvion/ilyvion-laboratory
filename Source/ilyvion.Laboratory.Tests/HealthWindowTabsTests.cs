// HealthWindowTabsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class HealthWindowTabsTests
{
    /// <summary>
    /// Whether a tab's label reaches into the part of the tab that the next one overlaps.
    /// </summary>
    internal static bool IsCutOff(string label, Rect rect) =>
        Verse.Text.CalcSize(label).x > rect.width - TabDrawer.TabHoriztonalOverlap;

    /// <summary>Gives every tab something to show about the Laboratory.</summary>
    private static void FillEveryTab(StateRestorer restorer)
    {
        var assembly = typeof(IlyvionsLaboratoryMod).Assembly;
        Prefs.data.devMode = true;
        ApplyPatches(restorer);
        DiagnosticsRegistry.Current.Record(
            new FeatureFailedEvent(
                "Some feature",
                new InvalidOperationException("expected"),
                isTurnedOff: true,
                [assembly]
            )
        );
        RunningVersionChecks.All = [Check("1.3", "1.2")];
        RunningLoadOrder.All =
        [
            new LoadedTooEarly(HealthWindowTests.Laboratory, HasUnloadedAssemblies: false),
        ];
        DiagnosticsRegistry.Current.Record(
            new CoroutineFailedEvent(
                "Some.Coroutine",
                CoroutinePart.Body,
                new InvalidOperationException("expected"),
                [assembly]
            )
        );
        DiagnosticsRegistry.Current.Record(
            new CacheUpdateFailedEvent(
                new FailingCache(),
                "Some.Updater",
                new InvalidOperationException("expected"),
                [assembly]
            )
        );
        ProfilingHealthTabTests.RunMeasuredCode(restorer);
        RunningInjectedFields.Current = new RunningInjectedFields(
            [new InjectedField(assembly, "Some.Field")],
            BindingIsKnown: true
        );
        BackCompatConversions.Current.BeginLoading();
        BackCompatConversions.Current.Record(
            "SomeMod.SomeClass",
            new TypeReplacement(typeof(string), assembly)
        );
        BackCompatConversions.Current.EndLoading();
        SavedModVersions.Changes = new ChangesSinceSave("1", "2", []);
        var folder = SavedHealthReportsTests.UseTempFolder(restorer);
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        new HealthReportArchive(folder, start).Write("earlier report");
        SavedHealthReports.Current = SavedHealthReportsTests.Session(folder, start.AddDays(1));
    }

    private sealed class FailingCache : IFailableCache
    {
        public bool IsFailed => true;
    }

    [TestCase(960f, 700f)]
    [TestCase(640f, 450f)]
    public static IEnumerator TheLabelsOfAllTabsFitTheirTabs(float width, float height)
    {
        using var restorer = PinState();
        FillEveryTab(restorer);

        yield return Draw(new HealthWindow(), size: new Vector2(width, height));

        Expect.AreEqual(HealthTab.CreateAll().Count, _tabs.Count, "Tabs");
        Expect.AreEqual("", string.Join(",", _cutOffTabs));
    }
}
