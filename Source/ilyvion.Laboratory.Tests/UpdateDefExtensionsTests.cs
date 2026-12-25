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
    private ModContentPack MakeModContentPack()
    {
#if v1_7_OR_GREATER
        var mod = (ModContentPack)RuntimeHelpers.GetUninitializedObject(typeof(ModContentPack));
#else
        var mod = (ModContentPack)
            System.Runtime.Serialization.FormatterServices.GetUninitializedObject(
                typeof(ModContentPack)
            );
#endif
        mod.rootDirInt = new DirectoryInfo(rootDir);
        mod.nameInt = ModName;
        mod.packageIdPlayerFacingInt = PackageId;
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
