// RunningXmlPatchesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;
using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class RunningXmlPatchesTests
{
    private static ModContentPack Laboratory => HealthWindowTests.Laboratory;

    private static IReadOnlyList<(ModContentPack Mod, FailedXmlPatchEvent Event)> Failures =>
        RunningXmlPatches.Failures ?? throw new InvalidOperationException("Not read");

    private sealed class FakePatch(string name, bool succeeds) : PatchOperation
    {
        protected override bool ApplyWorker(XmlDocument xml) => succeeds;

        public override string ToString() => name;
    }

    private sealed class PatchWithoutDescription : PatchOperation
    {
        protected override bool ApplyWorker(XmlDocument xml) => false;

        public override string ToString() => throw new InvalidOperationException("expected");
    }

    // The game only calls the patched method while it loads, long before any test runs.
    [Test]
    public static void ThePatchesWereReadWhileTheGameLoaded() =>
        Expect.IsTrue(RunningXmlPatches.Failures != null, "The failures were read");

    /// <summary>
    /// Has the game finish <paramref name="patches"/> as if they were the only ones of the
    /// Laboratory, and it the only mod.
    /// </summary>
    private static void ApplyAndClear(StateRestorer restorer, params PatchOperation[] patches)
    {
        foreach (var patch in patches)
        {
            _ = patch.Apply(new XmlDocument());
        }
        restorer.Set(
            () => LoadedModManager.runningMods,
            v => LoadedModManager.runningMods = v,
            [Laboratory]
        );
        Laboratory.patches = [.. patches];
        LoadedModManager.ClearCachedPatches();
    }

    [Test]
    [ErrorsAllowed("Patch operation .* failed", "Error in patch.Complete")]
    public static void OnlyThePatchesThatFailedAreFound()
    {
        using var restorer = PinState();

        ApplyAndClear(
            restorer,
            new FakePatch("Works", succeeds: true),
            new FakePatch("Fails", succeeds: false) { sourceFile = "/mod/Patches/A.xml" },
            new PatchWithoutDescription()
        );

        Expect.AreEqual(
            "XML patch operation Fails failed\n/mod/Patches/A.xml\n"
                + $"XML patch operation {typeof(PatchWithoutDescription).FullName} failed",
            string.Join("\n", Failures.Select(f => f.Event.ReportText))
        );
        Expect.IsTrue(Failures.All(f => f.Mod == Laboratory), "The mod");
    }

    // The game forgets which operation failed as soon as it has logged the sequence.
    [Test]
    [ErrorsAllowed("Patch operation .* failed")]
    public static void AFailedSequenceNamesTheOperationThatFailed()
    {
        using var restorer = PinState();

        ApplyAndClear(
            restorer,
            new PatchOperationSequence
            {
                operations =
                [
                    new FakePatch("Works", succeeds: true),
                    new FakePatch("Fails", succeeds: false),
                ],
            }
        );

        var text = Failures.Single().Event.ReportText;
        Expect.IsTrue(text.Contains("lastFailedOperation=Fails", StringComparison.Ordinal), text);
    }

    private static FailedXmlPatchEvent Failure(string? file = "/mod/Patches/A.xml") =>
        new("Some.Operation(/Defs)", file, []);

    [Test]
    public static IEnumerator AFailedPatchIsShownWithItsFileInThePatchesTab()
    {
        using var restorer = PinState();
        RunningXmlPatches.Failures = [(Laboratory, Failure())];

        yield return Draw(new HealthWindow());

        Expect.IsTrue(_labels.Contains(Translated(HealthKeys + "Summary.Degraded", 1)), "Summary");
        ExpectDetails(
            Laboratory.Name,
            Translated(HealthKeys + "Patches.XmlFailed", "Some.Operation(/Defs)")
                + "\n/mod/Patches/A.xml",
            // The tab's title is drawn after its contents.
            Translated(HealthKeys + "Tab.Patches")
        );
    }

    [Test]
    public static void AFailedPatchIsInTheReport()
    {
        using var restorer = PinState();
        RunningXmlPatches.Failures = [(Laboratory, Failure())];

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        Expect.IsTrue(
            report.Contains(
                "XML patch operation Some.Operation(/Defs) failed\n  /mod/Patches/A.xml",
                StringComparison.Ordinal
            ),
            report
        );
    }

    [TestCase(false, ExpectedResult = 0)]
    [TestCase(true, ExpectedResult = 1)]
    public static int AModWithoutCodeIsOnlyListedIfItNamesTheLaboratory(bool namesLaboratory)
    {
        using var restorer = PinState();
        var mod = LoadedModManager.RunningMods.First(m =>
            !RunningModHealth.LaboratoryMods.Contains(m) && !m.IsOfficialMod
        );
        var meta = mod.ModMetaData.meta;
        restorer.Set(
            () => meta.loadAfter,
            v => meta.loadAfter = v,
            namesLaboratory ? ["Ilyvion.Laboratory"] : []
        );
        RunningXmlPatches.Failures = [(mod, Failure())];

        return RunningModHealth.GetAll().Count(health => health.Mod == mod);
    }
}
