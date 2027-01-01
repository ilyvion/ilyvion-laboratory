// Verse_LoadedModManager_ClearDestroy.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The game calls this before it loads all mods again as new objects, such as when the player changes
/// the language. It draws no windows until they are loaded.
/// </summary>
[HarmonyPatch(typeof(LoadedModManager), nameof(LoadedModManager.ClearDestroy))]
internal static class Verse_LoadedModManager_ClearDestroy
{
    internal static void Postfix()
    {
        RunningModHealth.Forget();
        RunningVersionChecks.Forget();
        RunningLoadOrder.Forget();
        RunningHarmonyReferences.Forget();
        RunningInjectedFields.Forget();
        GameEndClearing.Forget();
        InvolvedPatches.ForgetNames();
    }
}
