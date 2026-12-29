// Verse_GameDataSaveLoader_LoadGame.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.Coroutines;

namespace ilyvion.LaboratoryMod;

// The FileInfo overload calls this one.
[HarmonyPatch(typeof(GameDataSaveLoader), nameof(GameDataSaveLoader.LoadGame), [typeof(string)])]
internal static class Verse_GameDataSaveLoader_LoadGame
{
    // Last, so that __runOriginal tells whether another mod's prefix keeps the player in the game.
    [HarmonyPriority(Priority.Last)]
    private static void Prefix(bool __runOriginal)
    {
        if (__runOriginal)
        {
            GameLifecycle.Notify_LeavingCurrentGame();
            MultiTickCoroutineManager.Notify_LeavingCurrentGame();
        }
    }
}
