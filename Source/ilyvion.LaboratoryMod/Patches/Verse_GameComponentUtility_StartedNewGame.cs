// Verse_GameComponentUtility_StartedNewGame.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch(typeof(GameComponentUtility), nameof(GameComponentUtility.StartedNewGame))]
internal static class Verse_GameComponentUtility_StartedNewGame
{
    private static void Postfix() => GameLifecycle.Notify_NewGameStarted();
}
