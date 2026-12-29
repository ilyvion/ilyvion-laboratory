// SaveChangesHealthTabTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using Verse.Profile;
using static ilyvion.Laboratory.Tests.HealthWindowTests;
using PublishedFileId_t = Steamworks.PublishedFileId_t;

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
        SetPages(restorer, Laboratory.ModMetaData, PublishedFileId_t.Invalid, "");
        return restorer;
    }

    private static void SetPages(
        StateRestorer restorer,
        ModMetaData mod,
        PublishedFileId_t workshopId,
        string url
    )
    {
        restorer.Set(() => mod.publishedFileIdInt, v => mod.publishedFileIdInt = v, workshopId);
        restorer.Set(() => mod.meta.url, v => mod.meta.url = v, url);
    }

    private static string UrlsOf(string packageId) =>
        string.Join(",", ModPages.ChangeLinksOfInstalled(packageId).Select(link => link.Url));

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
    public static IEnumerator AChangedModHasButtonsForItsPages()
    {
        using var restorer = PinStateAndMods(LaboratoryWith("1.0"), _other);
        SetPages(
            restorer,
            Laboratory.ModMetaData,
            new PublishedFileId_t(42),
            "https://example.com/mod"
        );
        SaveAndLoadWith(LaboratoryWith("1.1"));

        yield return Draw(new HealthWindow());

        // The mod that isn't installed anymore has no buttons.
        Expect.AreEqual(1, _labels.Count(label => label == Changelog), "Changelog buttons");
        Expect.AreEqual(0, _labels.Count(label => label == WorkshopPage), "Workshop buttons");
        Expect.AreEqual(1, _labels.Count(label => label == Website), "Website buttons");
        ExpectDetails(
            Translated(TabKeys + "Version", Laboratory.Name, "1.0", "1.1"),
            Translated(TabKeys + "Removed", _other.Name),
            TabTitle
        );
    }

    // Otherwise, opening the tab makes the one for the cached values of mods appear.
    [Test]
    public static IEnumerator DrawingTheChangesIsNotCountedAsAModsUseOfACache()
    {
        using var restorer = PinStateAndMods(LaboratoryWith("1.0"));
        SetPages(
            restorer,
            Laboratory.ModMetaData,
            new PublishedFileId_t(42),
            "https://example.com/mod"
        );
        SaveAndLoadWith(LaboratoryWith("1.1"));
        var meter = new CacheMeter(() => 0);
        restorer.OnDispose(meter.Stop);
        meter.KeepCurrent();

        yield return Draw(new HealthWindow());

        ExpectDetails(Translated(TabKeys + "Version", Laboratory.Name, "1.0", "1.1"), TabTitle);
        Expect.AreEqual("", string.Join(",", meter.GetUses().Select(use => use.Name)));
    }

    private static string Changelog => Translated(TabKeys + "Changelog");

    private static string WorkshopPage =>
        Translated("ilyvion.Laboratory.VersionCheck.Dialog.WorkshopPage");

    private static string Website => Translated("ilyvion.Laboratory.VersionCheck.Dialog.Website");

    [Test]
    public static void AnActiveModHasItsChangelogAndTheWebsiteOfItsAboutFile()
    {
        using var restorer = new StateRestorer();
        SetPages(
            restorer,
            Laboratory.ModMetaData,
            new PublishedFileId_t(42),
            "https://example.com/mod"
        );

        Expect.AreEqual(
            "https://steamcommunity.com/sharedfiles/filedetails/changelog/42,https://example.com/mod",
            UrlsOf(Laboratory.PackageIdPlayerFacing)
        );
    }

    [Test]
    public static void ARemovedModOnlyHasPagesWhileItIsInstalled()
    {
        const string PackageId = "Ilyvion.SaveChangesTest.Removed";
        Expect.AreEqual("", UrlsOf(PackageId), "Not installed");

        using var restorer = new StateRestorer();
        var mod = (ModMetaData)RuntimeHelpers.GetUninitializedObject(typeof(ModMetaData));
#pragma warning disable CA1308 // The game's own package ids are in lower case.
        mod.packageIdLowerCase = PackageId.ToLowerInvariant();
#pragma warning restore CA1308
        mod.meta = new ModMetaData.ModMetaDataInternal { packageId = PackageId };
        SetPages(restorer, mod, PublishedFileId_t.Invalid, "https://example.com/removed");
        ModLister.mods.Add(mod);
        restorer.OnDispose(() => ModLister.mods.Remove(mod));

        Expect.AreEqual("https://example.com/removed", UrlsOf(PackageId), "Installed");
    }

    [Test]
    public static void TheGameHasNoPages()
    {
        using var restorer = new StateRestorer();
        var core = ModLister.AllInstalledMods.First(mod => mod.IsCoreMod);
        SetPages(restorer, core, PublishedFileId_t.Invalid, "https://example.com/game");

        Expect.AreEqual("", UrlsOf(core.PackageIdPlayerFacing));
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
