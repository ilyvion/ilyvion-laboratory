// Verse_GameComponentUtility_LoadedGame.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch(typeof(GameComponentUtility), nameof(GameComponentUtility.LoadedGame))]
internal static class Verse_GameComponentUtility_LoadedGame
{
    private static void Postfix() => GameLifecycle.Notify_GameLoaded();
}
