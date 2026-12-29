// RunningLoadOrderTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class RunningLoadOrderTests
{
    private const string LoadOrderKeys = HealthKeys + "LoadOrder.";
    private const string VersionCheckKeys = "ilyvion.Laboratory.VersionCheck.";

    private static ModContentPack Laboratory => HealthWindowTests.Laboratory;

    internal static ModContentPack HarmonyMod =>
        LoadedModManager.RunningMods.Single(mod =>
            mod.ModMetaData.PackageIdNonUnique == "brrainz.harmony"
        );

    /// <summary>Has the About.xml of Harmony name <paramref name="packageId"/>.</summary>
    internal static void NameInHarmony(StateRestorer restorer, string packageId, bool asDependency)
    {
        var meta = HarmonyMod.ModMetaData.meta;
        restorer.Set(
            () => meta.modDependencies,
            v => meta.modDependencies = v,
            asDependency ? [new ModDependency { packageId = packageId }] : []
        );
        restorer.Set(
            () => meta.loadAfter,
            v => meta.loadAfter = v,
            asDependency ? [] : [packageId]
        );
    }

    [TestCase("Ilyvion.Laboratory", true, ExpectedResult = 1)]
    [TestCase("Ilyvion.Laboratory", false, ExpectedResult = 1)]
    [TestCase("ilyvion.other", true, ExpectedResult = 0)]
    [TestCase("ilyvion.other", false, ExpectedResult = 0)]
    public static int AModThatNamesTheLaboratoryIsFoundWhenItLoadsFirst(
        string packageId,
        bool asDependency
    )
    {
        using var restorer = PinState();
        NameInHarmony(restorer, packageId, asDependency);

        return RunningLoadOrder.FindAll([HarmonyMod, Laboratory]).Count;
    }

    [Test]
    public static void AModThatLoadsAfterTheLaboratoryIsNotFound()
    {
        using var restorer = PinState();
        NameInHarmony(restorer, "ilyvion.laboratory", asDependency: true);

        Expect.AreEqual(0, RunningLoadOrder.FindAll([Laboratory, HarmonyMod]).Count);
    }

    [Test]
    public static void AModIsBrokenIfTheGameLeftOutItsAssemblies()
    {
        using var restorer = PinState();
        NameInHarmony(restorer, "ilyvion.laboratory", asDependency: true);
        Expect.AreEqual(HealthStatus.Degraded, StatusOfHarmony(), "All assemblies loaded");

        var assemblies = HarmonyMod.assemblies;
        restorer.Set(() => assemblies.loadedAssemblies, v => assemblies.loadedAssemblies = v, []);

        Expect.AreEqual(HealthStatus.Broken, StatusOfHarmony(), "No assembly loaded");

        static HealthStatus StatusOfHarmony()
        {
            RunningLoadOrder.All = RunningLoadOrder.FindAll([HarmonyMod, Laboratory]);
            return RunningModHealth.GetAll().Single(health => health.Mod == HarmonyMod).Status;
        }
    }

    [TestCase(false, "TooEarly", "")]
    [TestCase(true, "CodeNotLoaded", "; some of its assemblies could not be loaded")]
    public static IEnumerator AModThatLoadsTooEarlyIsShownInItsOwnTabAndInTheReport(
        bool hasUnloadedAssemblies,
        string key,
        string reported
    )
    {
        using var restorer = PinState();
        RunningLoadOrder.All = [new LoadedTooEarly(HarmonyMod, hasUnloadedAssemblies)];

        yield return Draw(new HealthWindow());

        Expect.AreEqual(Translated(HealthKeys + "Tab.LoadOrder"), string.Join(",", _tabs));
        ExpectDetails(
            HarmonyMod.Name,
            Translated(LoadOrderKeys + key, HarmonyMod.Name, Laboratory.Name),
            // The tab's title is drawn after its contents.
            Translated(HealthKeys + "Tab.LoadOrder")
        );
        var report = RunningHealthReport.Create(RunningModHealth.GetAll());
        Expect.IsTrue(
            report.Contains(
                $"- `{HarmonyMod.Name} loads before {Laboratory.Name}, but should load after it"
                    + $"{reported}`\n",
                StringComparison.Ordinal
            ),
            report
        );
    }

    /// <summary>The texts of the warnings that the first main menu after a launch shows.</summary>
    private static List<string> WarningTexts(StateRestorer restorer)
    {
        restorer.Set(
            () =>
                RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary._checkedThisLaunch,
            v =>
                RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary._checkedThisLaunch =
                    v,
            false
        );
        return VersionCheckTests.OpenedDialogTexts();
    }

    [Test]
    public static void TheWarningAtTheMainMenuNamesTheModUntilThePlayerTurnsItOff()
    {
        using var restorer = PinState();
        var problem = new LoadedTooEarly(HarmonyMod, HasUnloadedAssemblies: false);
        RunningLoadOrder.All = [problem];
        var line = Translated(
            VersionCheckKeys + "Dialog.LoadsTooEarly",
            HarmonyMod.Name,
            Laboratory.Name
        );

        Expect.AreEqual(
            Translated(VersionCheckKeys + "Dialog.LoadOrderText", "\t- " + line),
            WarningTexts(restorer).Single()
        );

        IlyvionsLaboratoryMod._mod.Settings.Acknowledge([problem.Mismatch]);

        Expect.AreEqual(0, WarningTexts(restorer).Count, "Warnings after turning them off");
        var problemEvent = RunningLoadOrder.GetEvents().Single().Event;
        Expect.IsTrue(
            problemEvent.DisplayText.EndsWith(
                Translated(HealthKeys + "Versions.TurnedOff"),
                StringComparison.Ordinal
            ),
            problemEvent.DisplayText
        );
        Expect.IsTrue(
            problemEvent.ReportText.EndsWith(
                "(the player turned off the warning about this)",
                StringComparison.Ordinal
            ),
            problemEvent.ReportText
        );
    }

    [Test]
    public static void AWarningThatWasTurnedOffIsSavedAndDescribed()
    {
        var mismatch = new LoadedTooEarly(HarmonyMod, HasUnloadedAssemblies: false).Mismatch;
        var saved = ScribeFileUtility.SaveToString(
            "test",
            AcknowledgedVersionMismatch.From(mismatch).ExposeData
        );

        var loaded = new AcknowledgedVersionMismatch();
        ScribeFileUtility.LoadFromString(saved, loaded.ExposeData);

        Expect.IsTrue(loaded.IsValid, "It is kept when the settings are loaded");
        Expect.IsTrue(loaded.Matches(mismatch), "It matches the same problem");
        Expect.IsFalse(
            loaded.Matches(mismatch with { LoadsTooEarly = false }),
            "It matches a problem with the version"
        );
        Expect.AreEqual(
            Translated(
                VersionCheckKeys + "TurnedOff.LoadsTooEarly",
                HarmonyMod.Name,
                Laboratory.Name
            ),
            loaded.Description
        );
    }

    [Test]
    public static void NoPagesAreOfferedForALoadOrderProblem() =>
        Expect.AreEqual(
            0,
            ModPages
                .For([new LoadedTooEarly(HarmonyMod, HasUnloadedAssemblies: false).Mismatch])
                .Count
        );

    [Test]
    public static void TheLoadOrderIsCheckedAgainAfterTheGameHasReloadedTheMods()
    {
        using var restorer = PinState();
        LoadedTooEarly outdated = new(HarmonyMod, HasUnloadedAssemblies: false);
        RunningLoadOrder.All = [outdated];

        PretendModsAreReloaded();

        Expect.IsFalse(
            RunningLoadOrder.All.Any(problem => ReferenceEquals(problem, outdated)),
            "Kept the results"
        );
    }
}
