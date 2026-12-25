// UpdateDefExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class UpdateDefExtensionsTests
{
    private const string ModName = "Test mod";
    private const string PackageId = "Author.TestMod";

    private string rootDir = null!;

    [SetUp]
    public void SetUp()
    {
        rootDir = Path.Combine(Path.GetTempPath(), $"ilyvion-updatedef-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(rootDir);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(rootDir, recursive: true);

    // The constructor needs a mod the game knows, so only the fields the conversion reads are set.
    private ModContentPack MakeModContentPack(string folder = "")
    {
        var modDir = Path.Combine(rootDir, folder);
#if v1_7_OR_GREATER
        var mod = (ModContentPack)RuntimeHelpers.GetUninitializedObject(typeof(ModContentPack));
#else
        var mod = (ModContentPack)
            System.Runtime.Serialization.FormatterServices.GetUninitializedObject(
                typeof(ModContentPack)
            );
#endif
        mod.rootDirInt = new DirectoryInfo(modDir);
        mod.nameInt = ModName;
        mod.packageIdPlayerFacingInt = PackageId;
        mod.foldersToLoadDescendingOrder =
        [
            Path.Combine(modDir, "1.7"),
            Path.Combine(modDir, "Common"),
            modDir,
        ];
        return mod;
    }

    private UpdateDef MakeDef(UpdateMode mode) =>
        new()
        {
            defName = "TestUpdate",
            mode = mode,
            banner = "Some/Banner",
            linkUrl = "https://example.com/update",
            links = [new UpdateLink { linkLabel = "More" }],
            important = true,
            modContentPack = MakeModContentPack(),
        };

    private void WriteChangeLog(string relativePath, string text) =>
        File.WriteAllText(Path.Combine(rootDir, relativePath), text);

    private static string Keys(UpdateDef def) =>
        string.Join(",", def.ToUpdateEntries().Select(entry => entry.Key));

    private static void ExpectSharedFieldsOf(UpdateDef def, UpdateEntry entry)
    {
        Expect.AreEqual(ModName, entry.SourceModName);
        Expect.AreEqual(PackageId, entry.SourcePackageId);
        Expect.AreEqual(def.banner, entry.Banner);
        Expect.AreEqual(def.linkUrl, entry.LinkUrl);
        Expect.ReferencesAreEqual(def.links, entry.Links);
        Expect.IsTrue(entry.Important);
    }

    [Test]
    public void ARegularDefBecomesOneEntryWithItsContent()
    {
        var def = MakeDef(UpdateMode.Regular);
        def.date = "2024-03-14";
        def.contentList = [new UpdateContentItem { text = "Something happened" }];
        Expect.IsEmpty(def.ConfigErrors());

        var entries = def.ToUpdateEntries().ToList();

        Expect.AreEqual(1, entries.Count);
        var entry = entries[0];
        Expect.AreEqual("TestUpdate", entry.Key);
        Expect.AreEqual(new DateTime(2024, 3, 14), entry.Date);
        Expect.ReferencesAreEqual(def.contentList, entry.ContentList);
        Expect.IsNull(entry.Version);
        ExpectSharedFieldsOf(def, entry);
    }

    [Test]
    public void ARegularDefWithoutAValidDateHasNoEntries()
    {
        var def = MakeDef(UpdateMode.Regular);
        def.date = "2025-02-30";
        Expect.IsNotEmpty(def.ConfigErrors());

        Expect.IsEmpty(def.ToUpdateEntries());
    }

    // The game only calls ConfigErrors in dev mode. The date used to be parsed there, so players
    // without dev mode didn't get the update.
    [Test]
    public void ARegularDefHasItsEntryWithoutAConfigErrorCheck()
    {
        var def = MakeDef(UpdateMode.Regular);
        def.date = "2024-03-14";

        Expect.AreEqual("TestUpdate", Keys(def));
    }

    [Test]
    public void ADefWithErrorsHasNoEntriesInEitherMode()
    {
        WriteChangeLog("CHANGELOG.md", "## [1.0.0] - 2025-01-01\n\n- Good.\n");
        var regular = MakeDef(UpdateMode.Regular);
        regular.date = "2024-03-14";
        Expect.IsEmpty(regular.ConfigErrors());
        var changeLog = MakeDef(UpdateMode.ChangeLog);
        Expect.IsNotEmpty(regular.ToUpdateEntries(), "The regular def is valid");
        Expect.IsNotEmpty(changeLog.ToUpdateEntries(), "The changelog def is valid");

        regular.hasErrors = true;
        changeLog.hasErrors = true;

        Expect.IsEmpty(regular.ToUpdateEntries());
        Expect.IsEmpty(changeLog.ToUpdateEntries());
    }

    [Test]
    public void AChangeLogDefHasOneEntryPerReleasedVersion()
    {
        WriteChangeLog(
            "CHANGELOG.md",
            "# Changelog\n\n## [Unreleased]\n\n- Later.\n\n"
                + "## [1.1.0] - 2025-02-03\n\n### Added\n\n- New.\n\n"
                + "## [1.0.0] - 2025-01-01\n\n- First.\n"
        );
        var def = MakeDef(UpdateMode.ChangeLog);

        var entries = def.ToUpdateEntries().ToList();

        Expect.AreEqual(
            "TestUpdate:1.1.0,TestUpdate:1.0.0",
            string.Join(",", entries.Select(entry => entry.Key))
        );
        var newest = entries[0];
        Expect.AreEqual("1.1.0", newest.Version);
        Expect.AreEqual(new DateTime(2025, 2, 3), newest.Date);
        Expect.AreEqual("Added", newest.ContentList.Single().header);
        Expect.AreEqual("- New.", newest.ContentList.Single().text);
        foreach (var entry in entries)
        {
            ExpectSharedFieldsOf(def, entry);
        }
    }

    [Test]
    public void TheChangeLogPathIsRelativeToTheModsRootDirectory()
    {
        WriteChangeLog("CHANGELOG.md", "## [1.0.0] - 2025-01-01\n\n- Default file.\n");
        _ = Directory.CreateDirectory(Path.Combine(rootDir, "Docs"));
        WriteChangeLog("Docs/Changes.md", "## [2.0.0] - 2025-01-01\n\n- Other file.\n");
        var def = MakeDef(UpdateMode.ChangeLog);

        Expect.AreEqual("TestUpdate:1.0.0", Keys(def));

        def.changeLogPath = "Docs/Changes.md";

        Expect.AreEqual("TestUpdate:2.0.0", Keys(def));
    }

    [Test]
    public void FieldsThatChangeLogModeIgnoresAreConfigErrorsButKeepTheEntries()
    {
        WriteChangeLog("CHANGELOG.md", "## [1.0.0] - 2025-01-01\n\n- Good.\n");
        var def = MakeDef(UpdateMode.ChangeLog);
        Expect.IsEmpty(def.ConfigErrors());

        def.date = "2024-03-14";
        def.contentList = [new UpdateContentItem { text = "Something happened" }];
        var errors = def.ConfigErrors().ToList();

        Expect.AreEqual(2, errors.Count);
        Expect.IsTrue(errors[0].Contains("date", StringComparison.Ordinal), errors[0]);
        Expect.IsTrue(errors[1].Contains("contentList", StringComparison.Ordinal), errors[1]);
        Expect.AreEqual("TestUpdate:1.0.0", Keys(def));
    }

    [Test]
    [WarningsAllowed("there is no changelog file at")]
    public void AChangeLogDefWithoutAFileHasNoEntries() =>
        Expect.IsEmpty(MakeDef(UpdateMode.ChangeLog).ToUpdateEntries());

    [Test]
    [WarningsAllowed("'2025-13-01' isn't a valid yyyy-MM-dd date")]
    public void AVersionWithAnInvalidDateIsLeftOut()
    {
        WriteChangeLog(
            "CHANGELOG.md",
            "## [1.1.0] - 2025-13-01\n\n- Bad.\n\n## [1.0.0] - 2025-01-01\n\n- Good.\n"
        );

        Expect.AreEqual("TestUpdate:1.0.0", Keys(MakeDef(UpdateMode.ChangeLog)));
    }

    private const string TwoVersions =
        "## [1.1.0] - 2025-02-03\n\n### Added\n\n- New.\n\n## [1.0.0] - 2025-01-01\n\n- First.\n";

    private void WriteTranslatedChangeLog(string relativePath, string text)
    {
        _ = Directory.CreateDirectory(Path.Combine(rootDir, relativePath, ".."));
        WriteChangeLog(relativePath, text);
    }

    /// <summary>
    /// Makes a language active, with the test mod and then the mods in the subfolders
    /// <paramref name="otherMods"/> loaded last, until the result is disposed.
    /// </summary>
    private StateRestorer UseLanguage(string folderName, params string[] otherMods)
    {
        var restorer = new StateRestorer();
        var runningMods = LoadedModManager.RunningModsListForReading;
        var count = runningMods.Count;
        restorer.OnDispose(() => runningMods.RemoveRange(count, runningMods.Count - count));
        runningMods.Add(MakeModContentPack());
        runningMods.AddRange(otherMods.Select(MakeModContentPack));
        restorer.Set(
            () => LanguageDatabase.activeLanguage,
            v => LanguageDatabase.activeLanguage = v,
            new LoadedLanguage(folderName)
        );
        return restorer;
    }

    private static string Texts(UpdateDef def) =>
        string.Join(",", def.ToUpdateEntries().Select(entry => entry.ContentList.Single().text));

    [Test]
    public void AChangeLogTranslatedToTheActiveLanguageReplacesTheContent()
    {
        WriteChangeLog("CHANGELOG.md", TwoVersions);
        WriteTranslatedChangeLog(
            "Languages/Testish/ChangeLogs/TestUpdate.md",
            "## [1.1.0] - 2025-02-03\n\n### Lagt til\n\n- Ny.\n\n## [1.0.0] - 2025-01-01\n\n- Første.\n"
        );
        var def = MakeDef(UpdateMode.ChangeLog);

        using (UseLanguage("Testish"))
        {
            Expect.AreEqual("- Ny.,- Første.", Texts(def));
            var newest = def.ToUpdateEntries().First();
            Expect.AreEqual("Lagt til", newest.ContentList.Single().header);
            Expect.AreEqual("1.1.0", newest.Version);
            ExpectSharedFieldsOf(def, newest);
        }
        using (UseLanguage("Otherish"))
        {
            Expect.AreEqual("- New.,- First.", Texts(def), "Another language");
        }
    }

    [Test]
    public void VersionsMissingFromTheTranslatedChangeLogAreShownUntranslated()
    {
        WriteChangeLog("CHANGELOG.md", TwoVersions);
        WriteTranslatedChangeLog(
            "Languages/Testish/ChangeLogs/TestUpdate.md",
            "## [1.0.0] - 2025-01-01\n\n- Første.\n"
        );
        using var language = UseLanguage("Testish");
        var def = MakeDef(UpdateMode.ChangeLog);

        Expect.AreEqual("- New.,- Første.", Texts(def));
    }

    // The keys are saved when the player marks updates as read, and the dates are compared to the
    // cutoff date, so neither may depend on the language.
    [Test]
    public void TheOriginalChangeLogDecidesTheVersionsAndDates()
    {
        WriteChangeLog("CHANGELOG.md", TwoVersions);
        WriteTranslatedChangeLog(
            "Languages/Testish/ChangeLogs/TestUpdate.md",
            "## [9.0.0] - 2026-01-01\n\n- Ukjent.\n\n## [1.0.0] - 2020-12-31\n\n- Første.\n"
        );
        using var language = UseLanguage("Testish");
        var def = MakeDef(UpdateMode.ChangeLog);

        Expect.AreEqual("TestUpdate:1.1.0,TestUpdate:1.0.0", Keys(def));
        var oldest = def.ToUpdateEntries().Last();
        Expect.AreEqual("- Første.", oldest.ContentList.Single().text);
        Expect.AreEqual(new DateTime(2025, 1, 1), oldest.Date);
    }

    [Test]
    public void ATranslatedChangeLogIsFoundInTheModsLoadFolders()
    {
        WriteChangeLog("CHANGELOG.md", "## [1.0.0] - 2025-01-01\n\n- First.\n");
        var def = MakeDef(UpdateMode.ChangeLog);
        using var language = UseLanguage("Testish");

        WriteTranslatedChangeLog(
            "Common/Languages/Testish/ChangeLogs/TestUpdate.md",
            "## [1.0.0] - 2025-01-01\n\n- Common.\n"
        );
        Expect.AreEqual("- Common.", Texts(def));

        WriteTranslatedChangeLog(
            "1.7/Languages/Testish/ChangeLogs/TestUpdate.md",
            "## [1.0.0] - 2025-01-01\n\n- Versioned.\n"
        );
        Expect.AreEqual("- Versioned.", Texts(def), "The first load folder wins");
    }

    // A translation mod is usually updated after the mod it translates.
    [Test]
    public void ATranslationModTranslatesTheVersionsItHas()
    {
        WriteChangeLog("CHANGELOG.md", TwoVersions);
        WriteTranslatedChangeLog(
            "Translation/Languages/Testish/ChangeLogs/TestUpdate.md",
            "## [1.0.0] - 2025-01-01\n\n- Første.\n"
        );
        WriteTranslatedChangeLog(
            "Translation/Languages/Testish/ChangeLogs/OtherUpdate.md",
            "## [1.1.0] - 2025-02-03\n\n- Fra en annen mod.\n"
        );
        WriteTranslatedChangeLog(
            "Translation/CHANGELOG.md",
            "## [1.1.0] - 2025-02-03\n\n- Oversettelsens egen.\n"
        );
        using var language = UseLanguage("Testish", "Translation");
        var def = MakeDef(UpdateMode.ChangeLog);

        Expect.AreEqual("- New.,- Første.", Texts(def));
        ExpectSharedFieldsOf(def, def.ToUpdateEntries().Last());
    }

    [Test]
    public void TranslationsFromSeveralModsAreCombinedAndTheLastLoadedModWins()
    {
        WriteChangeLog("CHANGELOG.md", TwoVersions);
        WriteTranslatedChangeLog(
            "Languages/Testish/ChangeLogs/TestUpdate.md",
            "## [1.1.0] - 2025-02-03\n\n- Own 1.1.\n\n## [1.0.0] - 2025-01-01\n\n- Own 1.0.\n"
        );
        WriteTranslatedChangeLog(
            "Translation/Languages/Testish/ChangeLogs/TestUpdate.md",
            "## [1.0.0] - 2025-01-01\n\n- Translation 1.0.\n"
        );
        using var language = UseLanguage("Testish", "Translation");

        Expect.AreEqual("- Own 1.1.,- Translation 1.0.", Texts(MakeDef(UpdateMode.ChangeLog)));
    }

    [Test]
    public void ATranslatedChangeLogIsFoundUnderTheShortNameOfTheLanguage()
    {
        WriteChangeLog("CHANGELOG.md", "## [1.0.0] - 2025-01-01\n\n- First.\n");
        WriteTranslatedChangeLog(
            "Languages/Testish/ChangeLogs/TestUpdate.md",
            "## [1.0.0] - 2025-01-01\n\n- Første.\n"
        );
        using var language = UseLanguage("Testish (Testisk)");
        var def = MakeDef(UpdateMode.ChangeLog);

        Expect.AreEqual("- Første.", Texts(def));
    }

    [Test]
    [WarningsAllowed("'2025-13-01' isn't a valid yyyy-MM-dd date")]
    public void ATranslatedVersionWithAnInvalidDateIsShownUntranslatedWithAWarning()
    {
        WriteChangeLog("CHANGELOG.md", "## [1.0.0] - 2025-01-01\n\n- First.\n");
        WriteTranslatedChangeLog(
            "Languages/Testish/ChangeLogs/TestUpdate.md",
            "## [1.0.0] - 2025-13-01\n\n- Første.\n"
        );
        using var language = UseLanguage("Testish");
        var def = MakeDef(UpdateMode.ChangeLog);

        var messages = LogCapture
            .Run(() => Expect.AreEqual("- First.", Texts(def)))
            .Where(m => m.Message.Contains(def.defName, StringComparison.Ordinal))
            .ToList();

        Expect.AreEqual(1, messages.Count, "Messages");
        var file = Path.Combine("Languages", "Testish", "ChangeLogs", "TestUpdate.md");
        Expect.IsTrue(
            messages[0].Message.Contains(file, StringComparison.Ordinal),
            messages[0].Message
        );
    }

    // The game sets no mod on a def that an XML patch adds. That used to be logged as a
    // NullReferenceException.
    private void ExpectOneWarningWithoutAMod(UpdateMode mode)
    {
        var def = MakeDef(mode);
        def.date = "2024-03-14";
        def.modContentPack = null;

        var messages = LogCapture
            .Run(() =>
            {
                for (var i = 0; i < 2; i++)
                {
                    Expect.IsEmpty(def.ToUpdateEntriesOrNone());
                }
            })
            .Where(m => m.Message.Contains(def.defName, StringComparison.Ordinal))
            .ToList();

        Expect.AreEqual(1, messages.Count, "Messages");
        var (message, type) = messages[0];
        Expect.AreEqual(LogType.Warning, type, message);
        Expect.IsTrue(
            message.Contains("doesn't belong to a mod", StringComparison.Ordinal),
            message
        );
    }

    [Test]
    [WarningsAllowed("doesn't belong to a mod")]
    public void ARegularDefWithoutAModIsLeftOutWithOneWarning() =>
        ExpectOneWarningWithoutAMod(UpdateMode.Regular);

    [Test]
    [WarningsAllowed("doesn't belong to a mod")]
    public void AChangeLogDefWithoutAModIsLeftOutWithOneWarning() =>
        ExpectOneWarningWithoutAMod(UpdateMode.ChangeLog);
}
