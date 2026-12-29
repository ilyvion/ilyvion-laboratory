// Verse_LoadedModManager_ClearCachedPatches.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The game calls this after it has applied the XML patches, to log the failed ones and drop all of
/// them.
/// </summary>
[HarmonyPatch(typeof(LoadedModManager), nameof(LoadedModManager.ClearCachedPatches))]
internal static class Verse_LoadedModManager_ClearCachedPatches
{
    internal static void Prefix() => RunningXmlPatches.FindFailures();
}
