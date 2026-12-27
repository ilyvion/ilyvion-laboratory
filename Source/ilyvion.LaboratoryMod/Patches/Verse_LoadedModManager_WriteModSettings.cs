// Verse_LoadedModManager_WriteModSettings.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The game saves a mod's settings when the player closes its settings page, which can happen in the
/// middle of a change. Finishing it before they are saved also saves what its callback changes.
/// </summary>
[HarmonyPatch(typeof(LoadedModManager), nameof(LoadedModManager.WriteModSettings))]
internal static class Verse_LoadedModManager_WriteModSettings
{
    private static void Prefix(ModSettings settings) =>
        (settings as DeclaredSettings)?.FinishChanges();
}
