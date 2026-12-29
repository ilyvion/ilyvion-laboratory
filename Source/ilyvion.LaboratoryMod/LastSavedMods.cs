// LastSavedMods.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Keeps the versions of the active mods from when a game was last saved in a file of its own, and
/// logs what has been updated since then when the game starts. Unlike
/// <see cref="SavedModVersions.Changes"/>, this also helps when the game doesn't get as far as loading
/// a save. Added and removed mods aren't logged, since a player who switches between mod lists would
/// get all of those each time.
/// </summary>
/// <param name="path">The file that the versions are kept in.</param>
internal sealed class LastSavedMods(string path)
{
    private const string RootNodeName = "LastSavedMods";

    private bool _saved;

    /// <summary>
    /// The versions of the running game. Tests substitute their own, or <see langword="null"/> for
    /// none.
    /// </summary>
    internal static LastSavedMods? Current { get; set; }

    /// <summary>
    /// Logs the updates since a game was last saved, and starts keeping the versions. Does nothing
    /// if that has been done since the game was started.
    /// </summary>
    internal static void Start()
    {
        if (Current != null)
        {
            return;
        }
        Current = new LastSavedMods(
            Path.Combine(GenFilePaths.SaveDataFolderPath, "ilyvion.Laboratory", "LastSavedMods.xml")
        );
        Current.LogUpdates();
    }

    /// <summary>Logs what has been updated since the versions were saved, if anything has.</summary>
    internal void LogUpdates()
    {
        try
        {
            var updates = Read()?.ChangesUntilNow().Updates ?? [];
            if (updates.Count > 0)
            {
                IlyvionsLaboratoryMod._mod.LogMessage(
                    "Updates since a game was last saved. They aren't a problem by themselves, but if "
                        + "something stopped working since then, one of them may be the cause:\n- "
                        + string.Join("\n- ", updates)
                );
            }
        }
#pragma warning disable CA1031 // Do not catch general exception types - this must not stop the mod from loading
        catch (Exception e)
#pragma warning restore CA1031
        {
            IlyvionsLaboratoryMod._mod.LogWarning(
                $"Could not compare the mods with those from when a game was last saved: {e}"
            );
        }
    }

    private SavedModVersions? Read()
    {
        if (!File.Exists(path))
        {
            return null;
        }
        SavedModVersions? versions = null;
        ScribeFileUtility.LoadFromString(File.ReadAllText(path), () => Look(ref versions));
        return versions;
    }

    /// <summary>
    /// Saves the versions of the running mods. They stay the same until the game is restarted, so
    /// this only does something the first time.
    /// </summary>
    internal void Save()
    {
        if (_saved)
        {
            return;
        }
        _saved = true;

        try
        {
            if (Path.GetDirectoryName(path) is { } folder)
            {
                _ = Directory.CreateDirectory(folder);
            }
            var versions = new SavedModVersions();
            // With a meta header, loading the file after an update of the game would log a warning.
            ScribeFileUtility.Save(
                path,
                RootNodeName,
                () => Look(ref versions),
                withMetaHeader: false
            );
        }
#pragma warning disable CA1031 // Do not catch general exception types - the player's game has been saved, so this must not look like a failure of that
        catch (Exception e)
#pragma warning restore CA1031
        {
            IlyvionsLaboratoryMod._mod.LogWarning(
                $"Could not save the versions of the mods for the next start of the game: {e}"
            );
        }
    }

    private static void Look(ref SavedModVersions? versions) =>
        Scribe_Deep.Look(ref versions, "versions");
}
