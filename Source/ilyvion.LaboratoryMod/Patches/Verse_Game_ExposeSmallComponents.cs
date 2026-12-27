// Verse_Game_ExposeSmallComponents.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Runs once when a game is saved and once when it is loaded. <see cref="Game.ExposeData"/> only runs
/// for saving.
/// </summary>
[HarmonyPatch(typeof(Game), nameof(Game.ExposeSmallComponents))]
internal static class Verse_Game_ExposeSmallComponents
{
    private static void Postfix() => SavedModVersions.ExposeWithGame();
}
