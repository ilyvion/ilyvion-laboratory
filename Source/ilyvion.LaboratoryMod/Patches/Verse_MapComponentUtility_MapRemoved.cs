// Verse_MapComponentUtility_MapRemoved.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch(typeof(MapComponentUtility), nameof(MapComponentUtility.MapRemoved))]
internal static class Verse_MapComponentUtility_MapRemoved
{
    private static void Postfix(Map map) => GameLifecycle.Notify_MapRemoved(map);
}
