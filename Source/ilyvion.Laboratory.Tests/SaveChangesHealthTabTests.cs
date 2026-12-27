// SaveChangesHealthTabTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using Verse.Profile;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class SaveChangesHealthTabTests
{
    private const string TabKeys = HealthKeys + "SaveChanges.";

    private static readonly ModSnapshot _other = new("Other <mod>", "author.other", null, 5);

    private static ModContentPack Laboratory => IlyvionsLaboratoryMod._mod.Content;

    private static string TabTitle => Translated(HealthKeys + "Tab.SaveChanges");

    private static ModSnapshot LaboratoryWith(string version) =>
        new(Laboratory.Name, Laboratory.PackageIdPlayerFacing, version, null);

    private static StateRestorer PinStateAndMods(params ModSnapshot[] running)
    {
        var restorer = PinState();
        restorer.Set(
            () => SavedModVersions.RunningMods,
            v => SavedModVersions.RunningMods = v,
            running
        );
        return restorer;
    }

    private sealed class FakeGame : IExposable
    {
        public void ExposeData() => SavedModVersions.ExposeWithGame();
    }

    /// <summary>Saves the running mods and loads them while others are running.</summary>
    private static void SaveAndLoadWith(params ModSnapshot[] running)
    {
        ScribeRoundTrip.Run(
            new FakeGame(),
            new FakeGame(),
            beforeLoad: () => SavedModVersions.RunningMods = running
        );
        SavedModVersions.FindChanges();
    }

    private static void LoadSaveWithoutVersions()
    {
        ScribeRoundTrip.Load("<root><other>1</other></root>", new FakeGame());
        SavedModVersions.FindChanges();
    }

    [Test]
    public static void TheModsAreTheSameAfterSavingAndLoading()
    {
        using var restorer = PinStateAndMods(LaboratoryWith("1.0"), _other);

        SaveAndLoadWith(LaboratoryWith("1.0"), _other);

        Expect.IsFalse(SavedModVersions.Changes!.GameChanged);
        Expect.AreEqual(0, SavedModVersions.Changes.Mods!.Count);
    }

    [Test]
    public static void TheReportListsTheChanges()
    {
        using var restorer = PinStateAndMods(LaboratoryWith("1.0"), _other);
        SaveAndLoadWith(LaboratoryWith("1.1"), _other with { WriteTime = 6 });

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        var expected =
            "### Changes since the loaded save was written\n\n"
            + $"- `{Laboratory.Name} [{Laboratory.PackageIdPlayerFacing}]: 1.0 -> 1.1`\n"
            + "- `Other <mod> [author.other]: files changed`\n";
        Expect.IsTrue(report.Contains(expected, StringComparison.Ordinal), report);
    }

    [Test]
    public static IEnumerator AllChangesAreShownWhenAllModsAreSelected()
    {
        using var restorer = PinStateAndMods(LaboratoryWith("1.0"), _other);
        SaveAndLoadWith(LaboratoryWith("1.1"));

        yield return Draw(new HealthWindow());

        Expect.AreEqual(TabTitle, string.Join(",", _tabs));
        ExpectDetails(
            Translated(TabKeys + "Total", 2),
            Translated(TabKeys + "Version", Laboratory.Name, "1.0", "1.1"),
            Translated(TabKeys + "Removed", _other.Name),
            TabTitle
        );
        Expect.IsTrue(_icons.All(status => status == HealthStatus.Healthy), "Everything is green");
    }

    [Test]
    public static IEnumerator OnlyTheChangeOfTheSelectedModIsShown()
    {
        using var restorer = PinStateAndMods(LaboratoryWith("1.0"));
        SaveAndLoadWith(LaboratoryWith("1.1"), _other);
        var window = new HealthWindow();
        window.Select(all: false, Laboratory);

        yield return Draw(window);

        ExpectDetails(
            Translated(HealthKeys + "Status.Healthy"),
            Translated(TabKeys + "Version", Laboratory.Name, "1.0", "1.1"),
            TabTitle
        );
    }

    [Test]
    public static IEnumerator AnUnchangedModHasNoTab()
    {
        using var restorer = PinStateAndMods(LaboratoryWith("1.0"));
        SaveAndLoadWith(LaboratoryWith("1.0"), _other);
        var window = new HealthWindow();
        window.Select(all: false, Laboratory);

        yield return Draw(window);

        Expect.AreEqual(0, _tabs.Count, "Tabs");
    }

    [Test]
    public static IEnumerator ASaveWithoutVersionsIsShownAsUnknown()
    {
        using var restorer = PinStateAndMods(_other);
        LoadSaveWithoutVersions();

        yield return Draw(new HealthWindow());

        ExpectDetails(Translated(TabKeys + "NotSaved"), TabTitle);
    }

    [Test]
    public static void LeavingTheGameForgetsTheChanges()
    {
        using var restorer = PinStateAndMods(_other);
        LoadSaveWithoutVersions();
        Expect.IsNotNull(SavedModVersions.Changes);

        LeavingGameCoroutinesTests.WithGame(_ => MemoryUtility.ClearAllMapsAndWorld());

        Expect.IsNull(SavedModVersions.Changes);
    }
}
