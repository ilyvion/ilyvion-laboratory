// Verse_Game_LoadGame.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch(typeof(Game), nameof(Game.LoadGame))]
internal static class Verse_Game_LoadGame
{
    private static void Prefix() => BackCompatConversions.Current.BeginLoading();

    // Also runs when loading fails.
    private static void Finalizer() => BackCompatConversions.Current.EndLoading();
}
