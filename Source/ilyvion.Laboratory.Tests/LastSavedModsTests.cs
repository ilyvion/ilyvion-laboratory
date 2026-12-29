// LastSavedModsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class LastSavedModsTests
{
    private static readonly ModSnapshot _mod = new("Some mod", "author.some", "1.0", null);
    private static readonly ModSnapshot _other = new("Other mod", "author.other", null, 5);

    /// <summary>
    /// Has the versions kept in a file that doesn't exist yet, in a folder that doesn't either.
    /// Returns its path.
    /// </summary>
    internal static string UseTempFile(StateRestorer restorer)
    {
        var path = Path.Combine(SavedHealthReportsTests.UseTempFolder(restorer), "mods.xml");
        restorer.Set(
            () => LastSavedMods.Current,
            v => LastSavedMods.Current = v,
            new LastSavedMods(path)
        );
        return path;
    }

    private static StateRestorer PinMods(out string path, params ModSnapshot[] running)
    {
        var restorer = new StateRestorer();
        path = UseTempFile(restorer);
        restorer.Set(
            () => SavedModVersions.RunningMods,
            v => SavedModVersions.RunningMods = v,
            running
        );
        return restorer;
    }

    private static void SaveGameFile(string path, string rootNodeName, Action save) =>
        SafeSaver.Save(Path.Combine(Path.GetDirectoryName(path)!, "game.rws"), rootNodeName, save);

    /// <summary>The messages that the next start of the game logs with the given mods.</summary>
    private static List<string> LoggedAtStart(string path, params ModSnapshot[] running)
    {
        SavedModVersions.RunningMods = running;
        // Log.Messages combines a repeated message with the one before it.
        Log.Clear();
        new LastSavedMods(path).LogUpdates();
        return [.. Log.Messages.Select(message => message.text)];
    }

    [Test]
    public static void UpdatesSinceTheLastSaveAreLoggedInOneMessage()
    {
        using var restorer = PinMods(out var path, _mod, _other);
        LastSavedMods.Current!.Save();

        var logged = LoggedAtStart(
            path,
            new ModSnapshot(_mod.Name, _mod.PackageId, "1.1", null),
            _other with
            {
                WriteTime = 6,
            }
        );

        Expect.AreEqual(1, logged.Count, "Messages");
        Expect.IsTrue(
            logged[0]
                .EndsWith(
                    ":\n- Some mod [author.some]: 1.0 -> 1.1\n"
                        + "- Other mod [author.other]: files changed",
                    StringComparison.Ordinal
                ),
            logged[0]
        );
    }

    [Test]
    public static void NothingIsLoggedAfterSwitchingToAnotherModList()
    {
        using var restorer = PinMods(out var path, _mod, _other);
        LastSavedMods.Current!.Save();

        Expect.IsEmpty(
            LoggedAtStart(path, _mod, new ModSnapshot("New mod", "author.new", "2.0", null))
        );
    }

    [Test]
    public static void NothingIsLoggedWithoutChanges()
    {
        using var restorer = PinMods(out var path, _mod, _other);
        LastSavedMods.Current!.Save();

        Expect.IsEmpty(LoggedAtStart(path, _mod, _other));
    }

    [Test]
    public static void NothingIsLoggedBeforeAGameWasSaved()
    {
        using var restorer = PinMods(out var path);

        Expect.IsEmpty(LoggedAtStart(path, _mod));
    }

    // A meta header would have the game log a warning about the version when it loads the file.
    [Test]
    public static void AnUpdateOfTheGameIsLoggedWithoutAWarning()
    {
        using var restorer = PinMods(out var path, _mod);
        LastSavedMods.Current!.Save();
        var text = File.ReadAllText(path);
        var version = VersionControl.CurrentVersionStringWithRev;
        Expect.IsTrue(text.Contains(version, StringComparison.Ordinal), text);
        File.WriteAllText(path, text.Replace(version, "1.2.3 rev4", StringComparison.Ordinal));

        var logged = LoggedAtStart(path, _mod);

        Expect.AreEqual(1, logged.Count, "Messages");
        Expect.IsTrue(
            logged[0].EndsWith($":\n- RimWorld: 1.2.3 rev4 -> {version}", StringComparison.Ordinal),
            logged[0]
        );
    }

    [Test]
    [ErrorsAllowed("Exception while init loading using custom StreamReader")]
    [WarningsAllowed("Could not compare the mods")]
    public static void AFileThatCannotBeReadDoesNotStopTheGame()
    {
        using var restorer = PinMods(out var path);
        _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "not XML");

        var logged = LoggedAtStart(path, _mod);

        Expect.IsTrue(
            logged.Any(text =>
                text.Contains("Could not compare the mods", StringComparison.Ordinal)
            )
        );
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    [Test]
    [WarningsAllowed("Could not save the versions of the mods")]
    public static void FailingToKeepTheVersionsDoesNotFailTheSave()
    {
        using var restorer = PinMods(out var path, _mod);
        // A folder where the file should be.
        _ = Directory.CreateDirectory(path);

        SaveGameFile(path, Verse_SafeSaver_Save.SavedGame, () => { });

        Expect.IsTrue(Directory.Exists(path));
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    [Test]
    public static void OnlySavingAGameKeepsTheVersions()
    {
        using var restorer = PinMods(out var path, _mod);
        _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        SaveGameFile(path, "savedscenario", () => { });
        Expect.IsFalse(File.Exists(path), "After saving something else");

        SaveGameFile(path, Verse_SafeSaver_Save.SavedGame, () => { });
        Expect.IsTrue(File.Exists(path), "After saving a game");
    }

    [Test]
    [WarningsAllowed("An exception was thrown during saving")]
    public static void AFailedSaveDoesNotKeepTheVersions()
    {
        using var restorer = PinMods(out var path, _mod);
        _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        List<Window> windows = [.. Find.WindowStack.Windows];

        _ = Expect.Throws<InvalidOperationException>(() =>
            SaveGameFile(
                path,
                Verse_SafeSaver_Save.SavedGame,
                () => throw new InvalidOperationException("boom")
            )
        );

        // The game tells the player about it in a dialog.
        foreach (var window in Find.WindowStack.Windows.Except(windows).ToList())
        {
            _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
        }
        Expect.IsFalse(File.Exists(path));
    }
}
