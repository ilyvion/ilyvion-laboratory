// VersionCheckTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using PublishedFileId_t = Steamworks.PublishedFileId_t;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class VersionCheckTests
{
    [Test]
    public static void VersionCheckDefModIdDefaultsToOurOwnModId()
    {
        var def = new VersionCheckDef();

        Expect.AreEqual(VersionCheck.OurModId, def.modId);
    }

    [Test]
    public static void VersionCheckDefRequiredVersionUsesTwoPartCtorWhenBuildAndRevisionUnset()
    {
        var def = new VersionCheckDef { majorVersion = 1, minorVersion = 2 };

        var result = def.RequiredVersion;

        Expect.AreEqual(new Version(1, 2), result);
    }

    [Test]
    public static void VersionCheckDefRequiredVersionUsesThreePartCtorWhenOnlyBuildSet()
    {
        var def = new VersionCheckDef
        {
            majorVersion = 1,
            minorVersion = 2,
            buildVersion = 3,
        };

        var result = def.RequiredVersion;

        Expect.AreEqual(new Version(1, 2, 3), result);
    }

    [Test]
    public static void VersionCheckDefRequiredVersionUsesFourPartCtorWhenBuildAndRevisionSet()
    {
        var def = new VersionCheckDef
        {
            majorVersion = 1,
            minorVersion = 2,
            buildVersion = 3,
            revisionVersion = 4,
        };

        var result = def.RequiredVersion;

        Expect.AreEqual(new Version(1, 2, 3, 4), result);
    }

    [Test]
    public static void VersionCheckDefRequiredVersionIgnoresRevisionWithoutBuild()
    {
        var def = new VersionCheckDef
        {
            majorVersion = 1,
            minorVersion = 2,
            revisionVersion = 4,
        };

        var result = def.RequiredVersion;

        Expect.AreEqual(new Version(1, 2), result);
    }

    [Test]
    public static void VersionCheckDefConfigErrorsFlagsRevisionVersionSetWithoutBuildVersion()
    {
        var def = new VersionCheckDef
        {
            majorVersion = 1,
            minorVersion = 2,
            revisionVersion = 4,
            modName = "Some Mod",
        };

        var errors = def.ConfigErrors();

        Expect.IsTrue(
            errors
                .ToList()
                .Contains(
                    "revisionVersion is set without buildVersion; revisionVersion is ignored unless buildVersion is also set"
                )
        );
    }

    // Regression guard: a version with a pre-release suffix couldn't be parsed, so the check was
    // skipped and the player wasn't told that the mod was too old.
    [Test]
    public static void TooOldPreReleaseIsReportedWithItsFullVersion()
    {
        var texts = DialogTextsForInstalledVersion("1.1.9-beta.1");

        Expect.IsTrue(
            texts.Any(t =>
                t.Contains($"{RequiringMod} requires ", StringComparison.Ordinal)
                && t.Contains(
                    "to be at least version 1.2.0, but you have 1.1.9-beta.1",
                    StringComparison.Ordinal
                )
            ),
            "The dialog names the installed pre-release"
        );
    }

    // Regression guard: this used to log a warning, which fails the test.
    [Test]
    public static void PreReleaseOfTheRequiredVersionSatisfiesIt()
    {
        var texts = DialogTextsForInstalledVersion("1.2.0-beta.1");

        Expect.IsFalse(texts.Any(t => t.Contains(RequiringMod, StringComparison.Ordinal)));
    }

    [Test]
    public static void TooOldRegularReleaseIsReported()
    {
        var texts = DialogTextsForInstalledVersion("1.1.9");

        Expect.IsTrue(
            texts.Any(t =>
                t.Contains(
                    "to be at least version 1.2.0, but you have 1.1.9",
                    StringComparison.Ordinal
                )
            )
        );
    }

    [Test]
    public static void RequiredRegularReleaseSatisfiesTheRequirement()
    {
        var texts = DialogTextsForInstalledVersion("1.2.0");

        Expect.IsFalse(texts.Any(t => t.Contains(RequiringMod, StringComparison.Ordinal)));
    }

    // Regression guard: a component missing from the installed version counted as lower than 0, so
    // 1.2 was reported as older than 1.2.0.
    [TestCase("1.2", 0, null, ExpectedResult = false)]
    [TestCase("1.2", 0, 0, ExpectedResult = false)]
    [TestCase("1.2.0", 0, 0, ExpectedResult = false)]
    [TestCase("1.2", null, null, ExpectedResult = false)]
    [TestCase("1.2", 1, null, ExpectedResult = true)]
    [TestCase("1.2.0", 0, 1, ExpectedResult = true)]
    [TestCase("1.1", 0, null, ExpectedResult = true)]
    public static bool MissingComponentsOfTheInstalledVersionCountAsZero(
        string installed,
        int? build,
        int? revision
    )
    {
        var def = RequirementOf(HarmonyModId, minorVersion: 2);
        def.buildVersion = build;
        def.revisionVersion = revision;

        return DialogTexts(installed, def).Count > 0;
    }

    // Regression guard: the warning was shown again each time the player quit to the main menu.
    [Test]
    public static void WarningIsShownOncePerLaunch()
    {
        using var restorer = new StateRestorer();
        SetUpVersionCheck(restorer, "1.1.9", RequirementOf(HarmonyModId, minorVersion: 2));

        Expect.AreEqual(1, OpenedDialogTexts().Count, "The first main menu shows the warning");
        Expect.AreEqual(0, OpenedDialogTexts().Count, "Later main menus don't show it again");
    }

    [Test]
    public static void DefWithoutAModNameIsSkipped()
    {
        var def = RequirementOf(HarmonyModId, minorVersion: 2);
        def.modName = null;

        Expect.AreEqual(0, DialogTexts("1.1.9", def).Count);
    }

    // The installed version can't be parsed, so a def that isn't skipped logs a warning, which
    // fails the test.
    [TestCase(-1, -1, null)]
    [TestCase(1, -1, null)]
    [TestCase(-1, 2, null)]
    [TestCase(-1, -1, "newest")]
    public static void DefWithoutAUsableVersionIsSkipped(int major, int minor, string? max)
    {
        var def = new VersionCheckDef
        {
            majorVersion = major,
            minorVersion = minor,
            maxVersion = max,
            modName = RequiringMod,
            modId = HarmonyModId,
        };

        Expect.AreEqual(0, DialogTexts("not-a-version", def).Count);
    }

    [Test]
    public static void AModThatIsNotInstalledIsReported()
    {
        var texts = DialogTexts(
            "1.1.9",
            RequirementOf("ilyvion.versionchecktest.notinstalled", minorVersion: 2),
            RequirementOf(HarmonyModId, minorVersion: 3)
        );

        Expect.AreEqual(1, texts.Count);
        ExpectRequirementLine(texts, HarmonyModId, "1.3.0");
        Expect.IsTrue(
            texts[0]
                .Contains(
                    $"{RequiringMod} requires ilyvion.versionchecktest.notinstalled, which isn't "
                        + "installed",
                    StringComparison.Ordinal
                ),
            texts[0]
        );
    }

    private const string MissingModId = "ilyvion.versionchecktest.missing";

    [Test]
    public static void AnInstalledModThatIsNotActiveIsReportedByName()
    {
        using var restorer = new StateRestorer();
        var mod = (ModMetaData)RuntimeHelpers.GetUninitializedObject(typeof(ModMetaData));
        mod.packageIdLowerCase = MissingModId;
        mod.meta = new ModMetaData.ModMetaDataInternal
        {
            packageId = MissingModId,
            name = "Inactive mod",
            modVersion = "1.1.9",
        };
        ModLister.mods.Add(mod);
        restorer.OnDispose(() => ModLister.mods.Remove(mod));

        var texts = DialogTexts("1.1.9", RequirementOf(MissingModId, minorVersion: 2));

        Expect.IsTrue(
            texts
                .Single()
                .Contains(
                    $"{RequiringMod} requires Inactive mod, which is installed but not active",
                    StringComparison.Ordinal
                ),
            texts[0]
        );
        Expect.IsFalse(texts[0].Contains("newer version", StringComparison.Ordinal), texts[0]);
    }

    private static VersionCheckDef OptionalRequirementOf(string targetModId, int minorVersion)
    {
        var def = RequirementOf(targetModId, minorVersion);
        def.optional = true;
        return def;
    }

    [Test]
    public static void AnOptionalModThatIsNotActiveHasNoResult()
    {
        var def = OptionalRequirementOf(MissingModId, minorVersion: 2);

        Expect.AreEqual(0, VersionCheckResult.FindAll([def], _ => { }).Count);
        Expect.AreEqual(0, DialogTexts("1.1.9", def).Count);
    }

    [Test]
    public static void AnOptionalModThatIsTooOldIsReported() =>
        ExpectRequirementLine(
            DialogTexts("1.1.9", OptionalRequirementOf(HarmonyModId, minorVersion: 2)),
            HarmonyModId,
            "1.2.0"
        );

    [Test]
    public static void AnOptionalModWithAnAcceptedVersionIsCheckedButNotReported()
    {
        using var restorer = new StateRestorer();
        var def = OptionalRequirementOf(HarmonyModId, minorVersion: 2);
        SetUpVersionCheck(restorer, "1.2.0", def);

        var result = VersionCheckResult.FindAll([def], _ => { }).Single();

        Expect.AreEqual("1.2.0", result.InstalledVersionText);
        Expect.AreEqual(0, result.Mismatches.Count());
        Expect.AreEqual(0, OpenedDialogTexts().Count);
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void AMissingModIsReportedIfOneOfTheDefsForItIsNotOptional(bool optionalFirst)
    {
        var optional = OptionalRequirementOf(MissingModId, minorVersion: 3);
        var required = RequirementOf(MissingModId, minorVersion: 2);

        var result = VersionCheckResult
            .FindAll(optionalFirst ? [optional, required] : [required, optional], _ => { })
            .Single();

        Expect.IsTrue(result.Mismatches.Single().IsMissing, "The mod is reported as missing");
        Expect.AreEqual("1.2.0", $"{result.MinVersion}");
    }

    /// <summary>
    /// Finds the mod that a def of the Laboratory checks, while the Laboratory's About.xml has
    /// <paramref name="dependency"/> on it.
    /// </summary>
    private static CheckedMod? FindMissingMod(ModDependency dependency)
    {
        using var restorer = new StateRestorer();
        var laboratory = IlyvionsLaboratoryMod._mod.Content;
        var meta = laboratory.ModMetaData.meta;
        dependency.packageId = "Ilyvion.VersionCheckTest.Missing";
        restorer.Set(() => meta.modDependencies, v => meta.modDependencies = v, [dependency]);
        var def = RequirementOf(MissingModId, minorVersion: 2);
        def.modContentPack = laboratory;
        return CheckedMod.Find(def);
    }

    [Test]
    public static void AMissingModHasTheNameAndPagesOfTheDependencyOnIt()
    {
        var mod = FindMissingMod(
            new ModDependency
            {
                displayName = "Missing mod",
                steamWorkshopUrl = "steam://url/CommunityFilePage/42",
                downloadUrl = "https://example.com/mod",
            }
        );

        Expect.IsTrue(mod is { IsActive: false, Installed: null }, "It isn't installed");
        Expect.AreEqual("Missing mod", mod!.Name);
        var pages = ModPages.For([Mismatch("", new Version(1, 2)) with { TargetMod = mod }]);
        Expect.AreEqual(
            "Missing mod: steam://url/CommunityFilePage/42,https://example.com/mod",
            string.Join(
                ";",
                pages.Select(p => $"{p.ModName}: {string.Join(",", p.Links.Select(l => l.Url))}")
            )
        );
    }

    [TestCase(
        "https://steamcommunity.com/sharedfiles/filedetails/?id=42",
        ExpectedResult = "steam://url/CommunityFilePage/42"
    )]
    [TestCase(
        "https://steamcommunity.com/workshop/filedetails/?id=42&searchtext=",
        ExpectedResult = "steam://url/CommunityFilePage/42"
    )]
    [TestCase("steam://run/42", ExpectedResult = "")]
    [TestCase((string?)null, ExpectedResult = "")]
    public static string OnlyWorkshopPagesOfADependencyAreOpenedInSteam(string? url) =>
        string.Join(
            ",",
            ModPages.LinksOf(new ModDependency { steamWorkshopUrl = url }).Select(link => link.Url)
        );

#if v1_7_OR_GREATER
    [Test]
    public static void AModIsNotMissingWhileAnAlternativeToItIsActive() =>
        Expect.IsTrue(
            FindMissingMod(new ModDependency { alternativePackageIds = [HarmonyModId] }) == null
        );
#endif

    [Test]
    public static void ADefThatNamesNoModIsSkipped() =>
        Expect.AreEqual(0, DialogTexts("1.1.9", RequirementOf("", minorVersion: 2)).Count);

    [Test]
    public static void AWarningAboutAMissingModIsTurnedOffSeparately()
    {
        var active = Mismatch("", new Version(1, 2));
        var missing = active with { TargetMod = active.TargetMod with { IsActive = false } };
        var settings = new IlyvionsLaboratorySettings();

        settings.Acknowledge([missing]);

        Expect.IsTrue(settings.IsAcknowledged(missing), "Missing");
        Expect.IsFalse(settings.IsAcknowledged(active), "Active");
        Expect.AreEqual(
            (string)
                (TurnedOffKeys + "Missing").Translate(RequiringMod, ActiveMod(HarmonyModId).Name),
            settings.AcknowledgedVersionMismatches.Single().Description
        );
    }

    [Test]
    [WarningsAllowed(@"\('not-a-version'\) isn't a parseable version")]
    public static void UnparseableVersionIsNotReportedAsTooOld()
    {
        var texts = DialogTextsForInstalledVersion("not-a-version");

        Expect.IsFalse(texts.Any(t => t.Contains(RequiringMod, StringComparison.Ordinal)));
    }

    // Regression guard: requirements used to be told apart by the requiring mod only, so just one of
    // its outdated dependencies was reported, along with a warning, which fails the test.
    [Test]
    public static void EveryOutdatedDependencyOfAModIsReported()
    {
        var texts = DialogTexts(
            "1.1.9",
            RequirementOf(VersionCheck.OurModId, minorVersion: 2),
            RequirementOf(HarmonyModId, minorVersion: 3)
        );

        ExpectRequirementLine(texts, VersionCheck.OurModId, "1.2.0");
        ExpectRequirementLine(texts, HarmonyModId, "1.3.0");
    }

    [Test]
    [WarningsAllowed("Multiple VersionCheckDefs present for mod 'Version Check Test Mod'")]
    public static void OnlyTheHighestVersionRequiredOfTheSameModIsReported()
    {
        var texts = DialogTexts(
            "1.1.9",
            RequirementOf(HarmonyModId, minorVersion: 2),
            RequirementOf(HarmonyModId.ToUpperInvariant(), minorVersion: 4),
            RequirementOf(HarmonyModId, minorVersion: 3)
        );

        ExpectRequirementLine(texts, HarmonyModId, "1.4.0");
        Expect.IsFalse(texts.Any(t => t.Contains("version 1.2.0,", StringComparison.Ordinal)));
        Expect.IsFalse(texts.Any(t => t.Contains("version 1.3.0,", StringComparison.Ordinal)));
    }

    // Regression guard: the check read the version of whichever installed copy the game listed
    // first, even when another copy was the active one.
    [Test]
    public static void OutdatedInactiveCopyIsNotReported()
    {
        using var restorer = new StateRestorer();
        ListInactiveCopyFirst(restorer, HarmonyModId, "1.1.9");

        var texts = DialogTexts("1.2.0", RequirementOf(HarmonyModId, minorVersion: 2));

        Expect.IsFalse(texts.Any(t => t.Contains(RequiringMod, StringComparison.Ordinal)));
    }

    [Test]
    public static void OutdatedActiveCopyIsReportedDespiteANewerInactiveCopy()
    {
        using var restorer = new StateRestorer();
        ListInactiveCopyFirst(restorer, HarmonyModId, "1.2.0");

        var texts = DialogTexts("1.1.9", RequirementOf(HarmonyModId, minorVersion: 2));

        ExpectRequirementLine(texts, HarmonyModId, "1.2.0");
    }

    /// <summary>
    /// Adds an installed but inactive copy of a mod, before its other copies.
    /// </summary>
    private static void ListInactiveCopyFirst(
        StateRestorer restorer,
        string modId,
        string modVersion
    )
    {
        var copy = (ModMetaData)RuntimeHelpers.GetUninitializedObject(typeof(ModMetaData));
        copy.packageIdLowerCase = modId;
        copy.appendPackageIdSteamPostfix = true;
        copy.meta = new ModMetaData.ModMetaDataInternal
        {
            packageId = modId,
            name = "Inactive copy",
            modVersion = modVersion,
        };

        var copies = ModLister.modsByPackageIdIgnorePostfix[modId];
        copies.Insert(0, copy);
        restorer.OnDispose(() => copies.Remove(copy));
    }

    // Regression guard: the dialog's text was hardcoded in English.
    [Test]
    public static void DialogIsShownInThePlayersLanguage()
    {
        using var restorer = new StateRestorer();
        restorer.SetTranslation(DialogKeys + "Text", "Translated text:\n{0}\nTranslated end");
        restorer.SetTranslation(DialogKeys + "Requirement", "{1} >= {2} ({3}) for {0}");
        var targetModName = ActiveMod(HarmonyModId).Name;

        var texts = DialogTexts("1.1.9", RequirementOf(HarmonyModId, minorVersion: 2));

        var text = texts.FirstOrDefault(t => t.Contains(RequiringMod, StringComparison.Ordinal));
        Expect.IsTrue(text != null, "The requirement is reported");
        Expect.IsTrue(
            text!.StartsWith("Translated text:\n", StringComparison.Ordinal)
                && text.EndsWith("\nTranslated end", StringComparison.Ordinal),
            $"The dialog's text is translated: {text}"
        );
        Expect.IsTrue(
            text.Contains(
                $"{targetModName} >= 1.2.0 (1.1.9) for {RequiringMod}",
                StringComparison.Ordinal
            ),
            $"The requirement is translated: {text}"
        );
    }

    [Test]
    public static void TooNewVersionIsReportedWithoutAskingForANewerOne()
    {
        var texts = DialogTexts("1.3.0", LimitOf(HarmonyModId, "1.2"));

        var text = texts.SingleOrDefault(t => t.Contains(RequiringMod, StringComparison.Ordinal));
        Expect.IsTrue(text != null, "The limit is reported");
        Expect.IsTrue(
            text!.Contains(
                $"{RequiringMod} supports {ActiveMod(HarmonyModId).Name} up to version 1.2, "
                    + "but you have 1.3.0",
                StringComparison.Ordinal
            ),
            text
        );
        Expect.IsFalse(text.Contains("require a newer version", StringComparison.Ordinal));
    }

    [Test]
    public static void VersionWithinTheLimitIsNotReported() =>
        Expect.AreEqual(0, DialogTexts("1.2.9", LimitOf(HarmonyModId, "1.2")).Count);

    [Test]
    [WarningsAllowed("Multiple VersionCheckDefs present for mod 'Version Check Test Mod'")]
    public static void OnlyTheLowestLimitOfTheSameModIsReported()
    {
        var texts = DialogTexts(
            "1.9.0",
            LimitOf(HarmonyModId, "1.4"),
            LimitOf(HarmonyModId, "1.2"),
            LimitOf(HarmonyModId, "1.3")
        );

        Expect.AreEqual(1, texts.Count);
        Expect.IsTrue(texts[0].Contains("up to version 1.2,", StringComparison.Ordinal));
        Expect.IsFalse(texts[0].Contains("up to version 1.3,", StringComparison.Ordinal));
        Expect.IsFalse(texts[0].Contains("up to version 1.4,", StringComparison.Ordinal));
    }

    [Test]
    [WarningsAllowed("Multiple VersionCheckDefs present for mod 'Version Check Test Mod'")]
    public static void AMaxVersionWithMoreComponentsIsLowerThanOneThatAcceptsAnyOfThem()
    {
        var texts = DialogTexts(
            "1.3.0",
            LimitOf(HarmonyModId, "1.2"),
            LimitOf(HarmonyModId, "1.2.0")
        );

        Expect.IsTrue(texts.Single().Contains("up to version 1.2.0,", StringComparison.Ordinal));
    }

    [Test]
    public static void ResultsHaveBothLimitsAndTheChecksThatPassOrCannotBeCompared()
    {
        Expect.AreEqual("1.2.0-1.4: 1.3.0, mismatches: 0, warnings: 0", Describe("1.3.0"));
        Expect.AreEqual("1.2.0-1.4: 1.5.0, mismatches: 1, warnings: 0", Describe("1.5.0"));
        // One warning for each def.
        Expect.AreEqual("1.2.0-1.4: ?, mismatches: 0, warnings: 2", Describe("not-a-version"));

        static string Describe(string installed)
        {
            using var restorer = new StateRestorer();
            VersionCheckDef[] defs =
            [
                RequirementOf(HarmonyModId, minorVersion: 2),
                LimitOf(HarmonyModId, "1.4"),
            ];
            SetUpVersionCheck(restorer, installed, defs);
            var warnings = new List<string>();
            var result = VersionCheckResult.FindAll(defs, warnings.Add).Single();
            return $"{result.MinVersion}-{result.MaxVersion}: "
                + $"{result.InstalledVersion?.ToString() ?? "?"}, "
                + $"mismatches: {result.Mismatches.Count()}, warnings: {warnings.Count}";
        }
    }

    // A logged warning fails the test. The check at the main menu has logged it already.
    [Test]
    public static void FindingTheResultsForTheHealthWindowLogsNothing()
    {
        using var restorer = new StateRestorer();
        SetUpVersionCheck(restorer, "not-a-version", RequirementOf(HarmonyModId, minorVersion: 2));
        restorer.Set(() => RunningVersionChecks.All, v => RunningVersionChecks.All = v, null!);

        Expect.AreEqual(
            1,
            RunningVersionChecks.All.Count(check => check.RequiringModName == RequiringMod)
        );
    }

    [TestCase(-1, -1, "1.2", ExpectedResult = "")]
    [TestCase(1, 2, "1.2", ExpectedResult = "")]
    [TestCase(1, -1, "1.2", ExpectedResult = "minorVersion is not set")]
    [TestCase(-1, -1, null, ExpectedResult = "majorVersion is not set;minorVersion is not set")]
    [TestCase(
        1,
        3,
        "1.2",
        ExpectedResult = "maxVersion (1.2) is lower than the required version (1.3), so no version is accepted"
    )]
    [TestCase(
        1,
        2,
        "newest",
        ExpectedResult = "maxVersion ('newest') is not a version, such as 1.2 or 1.2.3; it is ignored"
    )]
    public static string ConfigErrorsCheckTheMaxVersion(int major, int minor, string? max)
    {
        var def = new VersionCheckDef
        {
            defName = "ilyvion_Laboratory_VersionCheckTest",
            majorVersion = major,
            minorVersion = minor,
            maxVersion = max,
            modName = RequiringMod,
        };

        return string.Join(";", def.ConfigErrors());
    }

    [TestCase("1.1.9", 2, ExpectedResult = false)]
    [TestCase("1.1.8", 2, ExpectedResult = true)]
    [TestCase("1.1.9", 3, ExpectedResult = true)]
    public static bool AcknowledgedWarningReturnsOnceAVersionChanges(string installed, int minor)
    {
        using var restorer = new StateRestorer();
        restorer.Set(() => _acknowledged, v => _acknowledged = v, []);
        var settings = new IlyvionsLaboratorySettings();
        settings.Acknowledge([Mismatch("1.1.9", new Version(1, 2, 0))]);
        _acknowledged = settings.AcknowledgedVersionMismatches;

        return DialogTexts(installed, RequirementOf(HarmonyModId, minor)).Count > 0;
    }

    [Test]
    public static void AcknowledgingTheSameWarningAgainKeepsOneEntry()
    {
        var settings = new IlyvionsLaboratorySettings();
        settings.Acknowledge([Mismatch("1.1.9", new Version(1, 2, 0))]);
        settings.Acknowledge([
            Mismatch("1.1.9", new Version(1, 2, 0)),
            Mismatch("1.1.9", new Version(1, 2, 0)) with
            {
                IsTooNew = true,
            },
        ]);

        Expect.AreEqual(
            "False,True",
            string.Join(",", settings.AcknowledgedVersionMismatches.Select(m => m.IsTooNew))
        );
    }

    [TestCase(false, "Requirement")]
    [TestCase(true, "MaxVersion")]
    public static void TurnedOffWarningNamesBothModsAndTheirVersions(bool isTooNew, string key)
    {
        using var restorer = new StateRestorer();
        restorer.SetTranslation(TurnedOffKeys + key, key + ": {0}, {1}, {2}, {3}");
        var entry = AcknowledgedVersionMismatch.From(
            Mismatch("1.1.9", new Version(1, 2)) with
            {
                IsTooNew = isTooNew,
            }
        );

        Expect.AreEqual(
            $"{key}: {RequiringMod}, {ActiveMod(HarmonyModId).Name}, 1.2, 1.1.9",
            entry.Description
        );
    }

    [Test]
    public static IEnumerator OneWarningCanBeTurnedBackOn()
    {
        var settings = new IlyvionsLaboratorySettings();
        yield return ClickInTurnedOffWarnings(settings, "TurnBackOn");

        Expect.AreEqual(
            "1.3",
            string.Join(",", settings.AcknowledgedVersionMismatches.Select(m => m.Limit))
        );
    }

    [Test]
    public static IEnumerator AllWarningsCanBeTurnedBackOn()
    {
        var settings = new IlyvionsLaboratorySettings();
        yield return ClickInTurnedOffWarnings(settings, "TurnAllBackOn");

        Expect.AreEqual(0, settings.AcknowledgedVersionMismatches.Count);
    }

    /// <summary>
    /// Has <paramref name="settings"/> acknowledge warnings about versions 1.2 and 1.3, and clicks
    /// the first button with a translation key of the window that lists them.
    /// </summary>
    private static IEnumerator ClickInTurnedOffWarnings(
        IlyvionsLaboratorySettings settings,
        string buttonKey
    )
    {
        settings.Acknowledge([
            Mismatch("1.1.9", new Version(1, 2)),
            Mismatch("1.1.9", new Version(1, 3)),
        ]);
        yield return ClickButtonIn(
            new TurnedOffWarningsWindow(settings),
            (TurnedOffKeys + buttonKey).Translate()
        );
    }

    [TestCase(true, ExpectedResult = 1)]
    [TestCase(false, ExpectedResult = 0)]
    public static int ClosingTheDialogOnlyAcknowledgesWhenAsked(bool dontWarnAgain)
    {
        var acknowledged = 0;
        var dialog = new VersionMismatchDialog(
            [Mismatch("1.1.9", new Version(1, 2, 0))],
            [],
            mismatches => acknowledged += mismatches.Count
        )
        {
            DontWarnAgain = dontWarnAgain,
        };

        Find.WindowStack.Add(dialog);
        _ = Find.WindowStack.TryRemove(dialog, doCloseSound: false);

        return acknowledged;
    }

    [Test]
    public static void OnlyWebAddressesAndPublishedModsGetPageButtons()
    {
        Expect.AreEqual(
            "steam://url/CommunityFilePage/42,https://example.com/mod",
            Urls(new PublishedFileId_t(42), "https://example.com/mod")
        );
        Expect.AreEqual("", Urls(PublishedFileId_t.Invalid, ""));
        Expect.AreEqual("", Urls(PublishedFileId_t.Invalid, null));
        Expect.AreEqual("", Urls(PublishedFileId_t.Invalid, "file:///usr/bin/true"));
        Expect.AreEqual("", Urls(PublishedFileId_t.Invalid, "not an address"));

        static string Urls(PublishedFileId_t id, string? url)
        {
            return string.Join(",", ModPages.LinksOf(id, url).Select(link => link.Url));
        }
    }

    [Test]
    public static void PagesAreThoseOfTheModsThatCanSolveTheMismatch()
    {
        var harmony = ActiveMod(HarmonyModId);
        var laboratory = ActiveMod(VersionCheck.OurModId);
        var tooOld = Mismatch("1.1.9", new Version(1, 2)) with { RequiringMod = laboratory };

        Expect.AreEqual(harmony.Name, Names(tooOld, tooOld));
        Expect.AreEqual(
            $"{laboratory.Name},{harmony.Name}",
            Names(tooOld with { IsTooNew = true })
        );

        static string Names(params VersionMismatch[] mismatches)
        {
            return string.Join(",", ModPages.For(mismatches).Select(pages => pages.ModName));
        }
    }

    private static string? _buttonToClick;

    private static void ClickButton(string label, ref bool __result)
    {
        if (label == _buttonToClick)
        {
            _buttonToClick = null;
            __result = true;
        }
    }

    [Test]
    public static IEnumerator PageButtonOpensItsPageAndLeavesTheDialogOpen()
    {
        const string Label = "Version check test page";
        var opened = new List<string>();
        var dialog = new VersionMismatchDialog(
            [Mismatch("1.1.9", new Version(1, 2, 0))],
            [new ModPages("Some mod", [new ModPageLink(Label, "https://example.com", opened.Add)])],
            _ => { }
        );
        yield return ClickButtonIn(dialog, Label);

        Expect.AreEqual("https://example.com", string.Join(",", opened));
    }

    /// <summary>
    /// Opens <paramref name="window"/>, clicks the first button with <paramref name="label"/>, checks
    /// that the window stays open, and closes it.
    /// </summary>
    private static IEnumerator ClickButtonIn(Window window, string label)
    {
        _buttonToClick = label;
        using (
            new ScopedMethodHook(
                AccessTools.Method(
                    typeof(Widgets),
                    nameof(Widgets.ButtonText),
                    [
                        typeof(Rect),
                        typeof(string),
                        typeof(bool),
                        typeof(bool),
                        typeof(bool),
                        typeof(TextAnchor?),
                    ]
                ),
                postfix: new HarmonyMethod(typeof(VersionCheckTests), nameof(ClickButton))
            )
        )
        {
            Find.WindowStack.Add(window);
            try
            {
                for (var frame = 0; frame < 300 && _buttonToClick != null; frame++)
                {
                    yield return null;
                }
                Expect.IsTrue(_buttonToClick == null, "The button was found and clicked");
                Expect.IsTrue(Find.WindowStack.IsOpen(window), "The window is still open");
            }
            finally
            {
                _buttonToClick = null;
                _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
            }
        }
    }

    /// <summary>What <see cref="DialogTexts"/> has the player's settings acknowledge.</summary>
    private static List<AcknowledgedVersionMismatch> _acknowledged = [];

    private static VersionMismatch Mismatch(string installedVersion, Version requiredVersion) =>
        new(
            RequiringMod,
            null,
            CheckedMod.Active(ActiveMod(HarmonyModId)),
            requiredVersion,
            installedVersion,
            IsTooNew: false
        );

    /// <summary>A def that accepts a mod up to <paramref name="maxVersion"/>.</summary>
    private static VersionCheckDef LimitOf(string targetModId, string maxVersion) =>
        new()
        {
            maxVersion = maxVersion,
            modName = RequiringMod,
            modId = targetModId,
        };

    private const string DialogKeys = "ilyvion.Laboratory.VersionCheck.Dialog.";
    private const string TurnedOffKeys = "ilyvion.Laboratory.VersionCheck.TurnedOff.";
    private const string RequiringMod = "Version Check Test Mod";
    private const string HarmonyModId = "brrainz.harmony";

    private static ModMetaData ActiveMod(string modId) =>
        FindActiveMod(modId) ?? throw new InvalidOperationException($"Mod '{modId}' isn't active");

    private static ModMetaData? FindActiveMod(string modId) =>
        ModsConfig.ActiveModsInLoadOrder.FirstOrDefault(mod =>
            string.Equals(mod.PackageIdNonUnique, modId, StringComparison.OrdinalIgnoreCase)
        );

    private static void ExpectRequirementLine(
        List<string> texts,
        string targetModId,
        string requiredVersion
    )
    {
        var targetModName = ActiveMod(targetModId).Name;
        var line =
            $"{RequiringMod} requires {targetModName} to be at least version {requiredVersion}, "
            + "but you have 1.1.9";

        Expect.IsTrue(
            texts.Any(t => t.Contains(line, StringComparison.Ordinal)),
            $"The dialog contains '{line}'"
        );
    }

    /// <summary>A def that requires version 1.<paramref name="minorVersion"/>.0 of a mod.</summary>
    private static VersionCheckDef RequirementOf(string targetModId, int minorVersion) =>
        new()
        {
            majorVersion = 1,
            minorVersion = minorVersion,
            buildVersion = 0,
            modName = RequiringMod,
            modId = targetModId,
        };

    /// <summary>
    /// Runs the version check with a def that requires version 1.2.0 of ilyvion's Laboratory while
    /// <paramref name="installedVersion"/> is installed, and returns the texts of the dialogs it
    /// opened.
    /// </summary>
    private static List<string> DialogTextsForInstalledVersion(string installedVersion) =>
        DialogTexts(installedVersion, RequirementOf(VersionCheck.OurModId, minorVersion: 2));

    /// <summary>
    /// Runs the version check with <paramref name="defs"/> while <paramref name="installedVersion"/>
    /// of each active mod they check is installed, and returns the texts of the dialogs it opened.
    /// </summary>
    private static List<string> DialogTexts(string installedVersion, params VersionCheckDef[] defs)
    {
        using var restorer = new StateRestorer();
        SetUpVersionCheck(restorer, installedVersion, defs);
        return OpenedDialogTexts();
    }

    /// <summary>
    /// Adds <paramref name="defs"/>, and makes <paramref name="installedVersion"/> the version of
    /// each active mod they check, as if the game was just started.
    /// </summary>
    private static void SetUpVersionCheck(
        StateRestorer restorer,
        string installedVersion,
        params VersionCheckDef[] defs
    )
    {
        var settings = IlyvionsLaboratoryMod._mod.Settings;
        restorer.Set(
            () => settings.AcknowledgedVersionMismatches,
            v => settings.AcknowledgedVersionMismatches = v,
            [.. _acknowledged]
        );
        restorer.Set(
            () =>
                RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary._checkedThisLaunch,
            v =>
                RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary._checkedThisLaunch =
                    v,
            false
        );

        for (var i = 0; i < defs.Length; i++)
        {
            var def = defs[i];

            if (FindActiveMod(def.modId)?.meta is { } meta)
            {
                restorer.Set(() => meta.modVersion, v => meta.modVersion = v, installedVersion);
            }

            def.defName = $"ilyvion_Laboratory_VersionCheckTest{i}";
            DefDatabase<VersionCheckDef>.Add(def);
            restorer.OnDispose(() => DefDatabase<VersionCheckDef>.Remove(def));
        }
    }

    /// <summary>
    /// Runs the version check like the main menu does, and closes the dialogs it opened.
    /// </summary>
    /// <returns>The texts of those dialogs.</returns>
    internal static List<string> OpenedDialogTexts()
    {
        var windowsBefore = Find.WindowStack.Windows.ToList();
        RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary.Postfix();

        var opened = Find
            .WindowStack.Windows.Except(windowsBefore)
            .OfType<VersionMismatchDialog>()
            .ToList();
        foreach (var dialog in opened)
        {
            _ = Find.WindowStack.TryRemove(dialog, doCloseSound: false);
        }

        return [.. opened.Select(d => d.Text)];
    }
}
