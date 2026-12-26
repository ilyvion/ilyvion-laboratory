// Verse_MapGenerator_GenerateMap.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch(typeof(MapGenerator), nameof(MapGenerator.GenerateMap))]
internal static class Verse_MapGenerator_GenerateMap
{
    // The result is null if another mod keeps the map from being generated.
    private static void Postfix(Map? __result)
    {
        if (__result != null)
        {
            GameLifecycle.Notify_MapGenerated(__result);
        }
    }
}
