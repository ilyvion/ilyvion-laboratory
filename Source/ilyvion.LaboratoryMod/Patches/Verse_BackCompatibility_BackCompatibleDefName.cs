// Verse_BackCompatibility_BackCompatibleDefName.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;
using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>Applies the def renames of <see cref="MigrationDef"/>s.</summary>
/// <remarks>
/// A <see cref="BackCompatibilityConverter"/> can't do this: since RimWorld 1.6, the game asks none
/// for a save with the same mod list and game build, such as one from before a mod was updated.
/// </remarks>
[HarmonyPatch(typeof(BackCompatibility), nameof(BackCompatibility.BackCompatibleDefName))]
internal static class Verse_BackCompatibility_BackCompatibleDefName
{
    private static void Postfix(Type defType, string defName, XmlNode? node, ref string? __result)
    {
        if (
            __result == null
            || MigrationTable.Current.MigrateDef(defType, __result) is not { } migration
        )
        {
            return;
        }

        __result = migration.NewName;
        // The game only gives the node when it loads the reference. It can look the same one up
        // several times without it.
        if (node != null && (migration.Exists || migration.IsRemoved))
        {
            BackCompatConversions.Current.Record(defType, defName, migration);
        }
    }
}

/// <summary>
/// Keeps the game from logging an error for a missing def that a <see cref="MigrationDef"/> removes.
/// </summary>
[HarmonyPatch(typeof(BackCompatibility), nameof(BackCompatibility.WasDefRemoved))]
internal static class Verse_BackCompatibility_WasDefRemoved
{
    private static void Postfix(string defName, Type type, ref bool __result) =>
        __result =
            __result || MigrationTable.Current.MigrateDef(type, defName) is { IsRemoved: true };
}
