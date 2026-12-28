// MergeableDefEntriesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// Finding the comps and mod extensions of the game's defs that have to be merged. How they are
/// merged is covered by the unit tests.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class MergeableDefEntriesTests
{
    private interface ISummed : IMergeableDefEntry
    {
        int Value { get; set; }
    }

    private static void Add(ISummed target, IMergeableDefEntry other) =>
        target.Value += ((ISummed)other).Value;

    private sealed class Extension : DefModExtension, ISummed
    {
        public int Value { get; set; }
        public int Priority => 0;

        public bool CanMerge(IMergeableDefEntry other) => true;

        public void Merge(IMergeableDefEntry other) => Add(this, other);
    }

    private sealed class ThingProps : CompProperties, ISummed
    {
        public int Value { get; set; }
        public int Priority => 0;

        public bool CanMerge(IMergeableDefEntry other) => true;

        public void Merge(IMergeableDefEntry other) => Add(this, other);
    }

    private sealed class HediffProps : HediffCompProperties, ISummed
    {
        public int Value { get; set; }
        public int Priority => 0;

        public bool CanMerge(IMergeableDefEntry other) => true;

        public void Merge(IMergeableDefEntry other) => Add(this, other);
    }

    private sealed class AbilityProps : AbilityCompProperties, ISummed
    {
        public int Value { get; set; }
        public int Priority => 0;

        public bool CanMerge(IMergeableDefEntry other) => true;

        public void Merge(IMergeableDefEntry other) => Add(this, other);
    }

    private sealed class SummedPreceptComp : PreceptComp, ISummed
    {
        public int Value { get; set; }
        public int Priority => 0;

        public bool CanMerge(IMergeableDefEntry other) => true;

        public void Merge(IMergeableDefEntry other) => Add(this, other);
    }

    private sealed class SummedOutcomeComp : RitualOutcomeComp, ISummed
    {
        public int Value { get; set; }
        public int Priority => 0;

        public bool CanMerge(IMergeableDefEntry other) => true;

        public void Merge(IMergeableDefEntry other) => Add(this, other);

        public override bool Applies(LordJob_Ritual ritual) => false;
    }

    private sealed class VisualEffectProps : CompProperties_RitualVisualEffect, ISummed
    {
        public int Value { get; set; }
        public int Priority => 0;

        public bool CanMerge(IMergeableDefEntry other) => true;

        public void Merge(IMergeableDefEntry other) => Add(this, other);
    }

    private sealed class StorytellerProps : StorytellerCompProperties, ISummed
    {
        public int Value { get; set; }
        public int Priority => 0;

        public bool CanMerge(IMergeableDefEntry other) => true;

        public void Merge(IMergeableDefEntry other) => Add(this, other);
    }

    private sealed class WorldObjectProps : WorldObjectCompProperties, ISummed
    {
        public int Value { get; set; }
        public int Priority => 0;

        public bool CanMerge(IMergeableDefEntry other) => true;

        public void Merge(IMergeableDefEntry other) => Add(this, other);
    }

    private static void AddDef<TDef>(StateRestorer restorer, TDef def)
        where TDef : Def, new()
    {
        def.defName = "ilyvion_Laboratory_TestMerge";
        def.modExtensions = [new Extension { Value = 1 }, new Extension { Value = 2 }];
        DefDatabase<TDef>.Add(def);
        restorer.OnDispose(() => DefDatabase<TDef>.Remove(def));
    }

    private static void ExpectMerged(Def def, System.Collections.IList entries)
    {
        Expect.AreEqual(1, entries.Count, $"The entries of the {def.GetType().Name}");
        Expect.AreEqual(3, ((ISummed)entries[0]!).Value, $"The sum of the {def.GetType().Name}");
    }

    [Test]
    public static void ModExtensionsAndCompsOfEveryKindOfDefAreMerged()
    {
        using var restorer = new StateRestorer();
        var thing = new ThingDef
        {
            comps = [new ThingProps { Value = 1 }, new ThingProps { Value = 2 }],
        };
        var hediff = new HediffDef
        {
            comps = [new HediffProps { Value = 1 }, new HediffProps { Value = 2 }],
        };
        var ability = new AbilityDef
        {
            comps = [new AbilityProps { Value = 1 }, new AbilityProps { Value = 2 }],
        };
        var precept = new PreceptDef
        {
            comps = [new SummedPreceptComp { Value = 1 }, new SummedPreceptComp { Value = 2 }],
        };
        var outcome = new RitualOutcomeEffectDef
        {
            comps = [new SummedOutcomeComp { Value = 1 }, new SummedOutcomeComp { Value = 2 }],
        };
        var visual = new RitualVisualEffectDef
        {
            comps = [new VisualEffectProps { Value = 1 }, new VisualEffectProps { Value = 2 }],
        };
        var storyteller = new StorytellerDef
        {
            comps = [new StorytellerProps { Value = 1 }, new StorytellerProps { Value = 2 }],
        };
        var worldObject = new WorldObjectDef
        {
            comps = [new WorldObjectProps { Value = 1 }, new WorldObjectProps { Value = 2 }],
        };
        AddDef(restorer, thing);
        AddDef(restorer, hediff);
        AddDef(restorer, ability);
        AddDef(restorer, precept);
        AddDef(restorer, outcome);
        AddDef(restorer, visual);
        AddDef(restorer, storyteller);
        AddDef(restorer, worldObject);

        Verse_PlayDataLoader_ResetStaticDataPre.MergeAll();

        Expect.AreEqual(3, thing.GetModExtension<Extension>().Value);
        ExpectMerged(thing, thing.comps);
        ExpectMerged(hediff, hediff.comps);
        ExpectMerged(ability, ability.comps);
        ExpectMerged(precept, precept.comps);
        ExpectMerged(outcome, outcome.comps);
        ExpectMerged(visual, visual.comps);
        ExpectMerged(storyteller, storyteller.comps);
        ExpectMerged(worldObject, worldObject.comps);
        foreach (
            var def in new Def[]
            {
                thing,
                hediff,
                ability,
                precept,
                outcome,
                visual,
                storyteller,
                worldObject,
            }
        )
        {
            ExpectMerged(def, def.modExtensions);
        }
    }

    [Test]
    public static void DefsAreMergedWhenTheGameLoadsThem()
    {
        var patches = Harmony.GetPatchInfo(
            AccessTools.Method(typeof(PlayDataLoader), "ResetStaticDataPre")!
        );

        Expect.IsTrue(
            patches != null
                && patches.Prefixes.Any(p =>
                    p.PatchMethod.DeclaringType == typeof(Verse_PlayDataLoader_ResetStaticDataPre)
                ),
            "The patch is not applied"
        );
    }
}
