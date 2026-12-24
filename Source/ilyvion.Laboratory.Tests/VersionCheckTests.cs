// VersionCheckTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class VersionCheckTests
{
    // Regression guard: IsAtLeastVersion used > instead of >=, so checking a
    // dependency against the exact version currently loaded reported it as too old.
    [Test]
    public static void IsAtLeastVersionIsTrueForExactVersionMatch()
    {
        var result = VersionCheck.IsAtLeastVersion(VersionCheck.OurVersion);

        Expect.IsTrue(result);
    }

    [Test]
    public static void IsAtLeastVersionIsTrueForOlderRequiredVersion()
    {
        var older = new Version(0, 0, 0, 0);

        var result = VersionCheck.IsAtLeastVersion(older);

        Expect.IsTrue(result);
    }

    [Test]
    public static void IsAtLeastVersionIsFalseForNewerRequiredVersion()
    {
        var newer = new Version(
            VersionCheck.OurVersion.Major,
            VersionCheck.OurVersion.Minor,
            VersionCheck.OurVersion.Build,
            VersionCheck.OurVersion.Revision + 1
        );

        var result = VersionCheck.IsAtLeastVersion(newer);

        Expect.IsFalse(result);
    }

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

    // Regression guard: the dialog's text was hardcoded in English.
    [Test]
    public static void DialogIsShownInThePlayersLanguage()
    {
        using var restorer = new StateRestorer();
        SetTranslation(restorer, DialogKeys + "Text", "Translated text:\n{0}\nTranslated end");
        SetTranslation(restorer, DialogKeys + "Requirement", "{1} >= {2} ({3}) for {0}");
        var targetModName = ModLister.GetModWithIdentifier(HarmonyModId, true).Name;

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

    private const string DialogKeys = "ilyvion.Laboratory.VersionCheck.Dialog.";
    private const string RequiringMod = "Version Check Test Mod";
    private const string HarmonyModId = "brrainz.harmony";

    /// <summary>Makes the active language translate <paramref name="key"/> as <paramref name="value"/>.</summary>
    private static void SetTranslation(StateRestorer restorer, string key, string value)
    {
        var translations = LanguageDatabase.activeLanguage.keyedReplacements;
        var hadOriginal = translations.TryGetValue(key, out var original);
        restorer.OnDispose(() =>
        {
            if (hadOriginal)
            {
                translations[key] = original;
            }
            else
            {
                _ = translations.Remove(key);
            }
        });
        translations[key] = new LoadedLanguage.KeyedReplacement { key = key, value = value };
    }

    private static void ExpectRequirementLine(
        List<string> texts,
        string targetModId,
        string requiredVersion
    )
    {
        var targetModName = ModLister.GetModWithIdentifier(targetModId, true).Name;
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
    /// of each mod they check is installed, and returns the texts of the dialogs it opened.
    /// </summary>
    private static List<string> DialogTexts(string installedVersion, params VersionCheckDef[] defs)
    {
        using var restorer = new StateRestorer();

        for (var i = 0; i < defs.Length; i++)
        {
            var def = defs[i];

            var meta = ModLister.GetModWithIdentifier(def.modId, true).meta;
            restorer.Set(() => meta.modVersion, v => meta.modVersion = v, installedVersion);

            def.defName = $"ilyvion_Laboratory_VersionCheckTest{i}";
            DefDatabase<VersionCheckDef>.Add(def);
            restorer.OnDispose(() => DefDatabase<VersionCheckDef>.Remove(def));
        }

        var windowsBefore = Find.WindowStack.Windows.ToList();
        RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary.Postfix();

        var opened = Find
            .WindowStack.Windows.Except(windowsBefore)
            .OfType<Dialog_MessageBox>()
            .ToList();
        foreach (var dialog in opened)
        {
            _ = Find.WindowStack.TryRemove(dialog, doCloseSound: false);
        }

        return [.. opened.Select(d => d.text.RawText)];
    }
}
