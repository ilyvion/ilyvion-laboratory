// Verse_MemoryUtility_ClearAllMapsAndWorld.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.Coroutines;
using Verse.Profile;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// 'Save and quit to main menu' in commitment mode calls this method on the main thread without
/// going through <see cref="GenScene.GoToMainMenu"/>.
/// </summary>
[HarmonyPatch(typeof(MemoryUtility), nameof(MemoryUtility.ClearAllMapsAndWorld))]
internal static class Verse_MemoryUtility_ClearAllMapsAndWorld
{
    // Last, so that __runOriginal tells whether another mod's prefix keeps the player in the game.
    [HarmonyPriority(Priority.Last)]
    private static void Prefix(bool __runOriginal)
    {
        if (__runOriginal)
        {
            GameLifecycle.Notify_LeavingCurrentGame();
            MultiTickCoroutineManager.Notify_LeavingCurrentGame();
            BackCompatConversions.Current.Clear();
            // After the coroutines, whose finally blocks can still use what this clears.
            GameEndClearing.ClearRunningMods();
            MapComponentCaches.Clear();
        }
    }
}
