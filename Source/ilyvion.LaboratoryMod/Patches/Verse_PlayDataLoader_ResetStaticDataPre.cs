// Verse_PlayDataLoader_ResetStaticDataPre.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Merges the <see cref="IMergeableDefEntry"/>s of all defs once per loading of the defs, when their
/// cross-references have been filled in and before any def resolves its references, which the game
/// does on several threads for some kinds of defs.
/// </summary>
#if v1_5_OR_GREATER
[HarmonyPatch(typeof(PlayDataLoader), nameof(PlayDataLoader.ResetStaticDataPre))]
#else
// RimWorld 1.3 and 1.4 have the contents of ResetStaticDataPre inline, right after this call.
[HarmonyPatch(typeof(DefOfHelper), nameof(DefOfHelper.RebindAllDefOfs))]
#endif
internal static class Verse_PlayDataLoader_ResetStaticDataPre
{
#if v1_5_OR_GREATER
    private static void Prefix() => MergeAll();
#else
    private static void Postfix(bool earlyTryMode)
    {
        if (!earlyTryMode)
        {
            MergeAll();
        }
    }
#endif

    internal static void MergeAll()
    {
        DeepProfiler.Start("ilyvion's Laboratory: merge comps and mod extensions");
        try
        {
            foreach (var defType in GenDefDatabase.AllDefTypesWithDatabases())
            {
                foreach (var def in GenDefDatabase.GetAllDefsInDatabaseForDef(defType))
                {
                    MergeableDefEntries.Merge(def.modExtensions, def);
                    MergeableDefEntries.Merge(CompsOf(def), def);
                }
            }
        }
        finally
        {
            DeepProfiler.End();
        }
    }

    private static IList? CompsOf(Def def) =>
        def switch
        {
            ThingDef thing => thing.comps,
            HediffDef hediff => hediff.comps,
            AbilityDef ability => ability.comps,
            PreceptDef precept => precept.comps,
            RitualOutcomeEffectDef outcome => outcome.comps,
            RitualVisualEffectDef visual => visual.comps,
            StorytellerDef storyteller => storyteller.comps,
            WorldObjectDef worldObject => worldObject.comps,
            _ => null,
        };
}
