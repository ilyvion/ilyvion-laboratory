// Verse_Root_Update.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// This method runs once per frame on the main thread, in the main menu as well as in a game.
/// </summary>
[HarmonyPatch(typeof(Root), nameof(Root.Update))]
internal static class Verse_Root_Update
{
    private static void Postfix(Root __instance)
    {
        // A destroyed root is about to be replaced by the next scene's, and until that has started,
        // the game that is being left can still be the current one.
        if (!__instance.destroyed)
        {
            MainThreadDispatcher.Drain();
            Debouncer.UpdateAll();
            if (PlayDataLoader.Loaded && !LongEventHandler.AnyEventNowOrWaiting)
            {
                SavedHealthReports.Current?.Update(Time.realtimeSinceStartup);
            }
        }
    }
}
