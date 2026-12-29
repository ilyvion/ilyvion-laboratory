// Verse_SafeSaver_Save.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Runs after a game was saved. <see cref="GameDataSaveLoader.SaveGame"/> returns normally when saving
/// fails, but this method throws, so that the postfix doesn't run.
/// </summary>
[HarmonyPatch(typeof(SafeSaver), nameof(SafeSaver.Save))]
internal static class Verse_SafeSaver_Save
{
    /// <summary>The root node of a saved game.</summary>
    internal const string SavedGame = "savegame";

    private static void Postfix(string documentElementName)
    {
        if (documentElementName == SavedGame)
        {
            LastSavedMods.Current?.Save();
        }
    }
}
