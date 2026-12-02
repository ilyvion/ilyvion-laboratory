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
            MultiTickCoroutineManager.Notify_LeavingCurrentGame();
        }
    }
}
