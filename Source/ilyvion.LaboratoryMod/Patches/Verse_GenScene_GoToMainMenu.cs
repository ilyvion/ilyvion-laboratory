using ilyvion.Laboratory.Coroutines;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch(typeof(GenScene), nameof(GenScene.GoToMainMenu))]
internal static class Verse_GenScene_GoToMainMenu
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
