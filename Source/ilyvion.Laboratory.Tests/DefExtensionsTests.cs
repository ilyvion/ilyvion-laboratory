// DefExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class DefExtensionsTests
{
    private const string DefName = "ilyvion_Laboratory_TestShortHash";

    private sealed class DerivedThingDef : ThingDef;

    /// <summary>A def type without any defs, so the game has given out no short hashes for it.</summary>
    private sealed class UnusedDef : Def;

    /// <summary>
    /// Adds the def to the database, and removes it with its short hash when the restorer is
    /// disposed.
    /// </summary>
    private static TDef Add<TDef>(StateRestorer restorer, TDef def)
        where TDef : Def
    {
        DefDatabase<TDef>.Add(def);
        restorer.OnDispose(() =>
        {
            DefDatabase<TDef>.Remove(def);
            if (DefDatabase<TDef>.GetByShortHash(def.shortHash) == def)
            {
                _ = DefDatabase<TDef>.defsByShortHash.Remove(def.shortHash);
                _ = ShortHashGiver.takenHashesPerDeftype[typeof(TDef)].Remove(def.shortHash);
            }
        });
        return def;
    }

    private static ushort FreeThingHash()
    {
        var taken = ShortHashGiver.takenHashesPerDeftype[typeof(ThingDef)];
        return (ushort)Enumerable.Range(1, ushort.MaxValue).First(h => !taken.Contains((ushort)h));
    }

    [Test]
    public static void ADefIsFoundByTheShortHashItIsGiven()
    {
        using var restorer = new StateRestorer();
        var def = Add(restorer, new ThingDef { defName = DefName });

        def.GiveShortHash();

        Expect.IsTrue(def.shortHash != 0, "It has a short hash");
        Expect.IsTrue(DefDatabase<ThingDef>.GetByShortHash(def.shortHash) == def, "It is found");
        Expect.AreEqual(
            1,
            DefDatabase<ThingDef>.AllDefs.Count(d => d.shortHash == def.shortHash),
            "The number of defs with the short hash"
        );
    }

    [Test]
    public static void AShortHashThatIsTakenIsNotGivenAgain()
    {
        using var restorer = new StateRestorer();
        var def = Add(restorer, new ThingDef { defName = DefName });
        def.GiveShortHash();
        var preferred = def.shortHash;
        // The short hash that the def's name leads to stays taken, as if another def had it.
        _ = DefDatabase<ThingDef>.defsByShortHash.Remove(preferred);
        restorer.OnDispose(() =>
            _ = ShortHashGiver.takenHashesPerDeftype[typeof(ThingDef)].Remove(preferred)
        );
        def.shortHash = 0;

        def.GiveShortHash();

        Expect.IsTrue(def.shortHash != 0, "It has a short hash");
        Expect.IsTrue(def.shortHash != preferred, "It isn't the one that is taken");
        Expect.IsTrue(DefDatabase<ThingDef>.GetByShortHash(def.shortHash) == def, "It is found");
    }

    [Test]
    public static void ACopyOfAnotherDefGetsAShortHashOfItsOwn()
    {
        using var restorer = new StateRestorer();
        var steelHash = ThingDefOf.Steel.shortHash;
        var def = Add(restorer, new ThingDef { defName = DefName, shortHash = steelHash });

        def.GiveShortHash();

        Expect.IsTrue(def.shortHash != steelHash, "The copy has another short hash");
        Expect.IsTrue(DefDatabase<ThingDef>.GetByShortHash(def.shortHash) == def, "It is found");
        Expect.AreEqual(steelHash, ThingDefOf.Steel.shortHash, "The original's short hash");
        Expect.IsTrue(
            DefDatabase<ThingDef>.GetByShortHash(steelHash) == ThingDefOf.Steel,
            "The original is still found"
        );
    }

    [Test]
    public static void ADefKeepsItsShortHashWhenACopyOfItHasTheSame()
    {
        using var restorer = new StateRestorer();
        var steelHash = ThingDefOf.Steel.shortHash;
        _ = Add(restorer, new ThingDef { defName = DefName, shortHash = steelHash });
        // The copy isn't in the hash dictionary, so the restorer leaves the entry of steel alone.

        ThingDefOf.Steel.GiveShortHash();

        Expect.AreEqual(steelHash, ThingDefOf.Steel.shortHash);
    }

    [Test]
    public static void ASecondCallChangesNothing()
    {
        using var restorer = new StateRestorer();
        var def = Add(restorer, new ThingDef { defName = DefName });
        def.GiveShortHash();
        var shortHash = def.shortHash;

        def.GiveShortHash();

        Expect.AreEqual(shortHash, def.shortHash);
    }

    [Test]
    public static void AShortHashThatOtherCodeGaveIsKeptAndFound()
    {
        using var restorer = new StateRestorer();
        var shortHash = FreeThingHash();
        var def = Add(restorer, new ThingDef { defName = DefName, shortHash = shortHash });

        def.GiveShortHash();

        Expect.AreEqual(shortHash, def.shortHash);
        Expect.IsTrue(DefDatabase<ThingDef>.GetByShortHash(shortHash) == def, "It is found");
        Expect.IsTrue(
            ShortHashGiver.takenHashesPerDeftype[typeof(ThingDef)].Contains(shortHash),
            "It isn't given to another def"
        );
    }

    [Test]
    public static void ADefOfADerivedClassIsFoundInTheDatabaseOfTheGamesClass()
    {
        using var restorer = new StateRestorer();
        var def = Add<ThingDef>(restorer, new DerivedThingDef { defName = DefName });

        def.GiveShortHash();

        Expect.IsTrue(DefDatabase<ThingDef>.GetByShortHash(def.shortHash) == def, "It is found");
    }

    [Test]
    public static void ADefThatIsOnlyInTheDatabaseOfADerivedClassIsRefused()
    {
        using var restorer = new StateRestorer();
        var def = Add(restorer, new DerivedThingDef { defName = DefName });

        _ = Expect.Throws<ArgumentException>(def.GiveShortHash);

        Expect.IsTrue(def.shortHash == 0, "It has no short hash");
    }

    [Test]
    public static void ADefThatIsNotInTheDatabaseIsRefused()
    {
        var def = new ThingDef { defName = DefName };

        _ = Expect.Throws<ArgumentException>(def.GiveShortHash);
        _ = Expect.Throws<ArgumentNullException>(() => ((Def)null!).GiveShortHash());
    }

    [Test]
    public static void TheFirstDefOfATypeIsFound()
    {
        using var restorer = new StateRestorer();
        var def = Add(restorer, new UnusedDef { defName = DefName });

        def.GiveShortHash();

        Expect.IsTrue(def.shortHash != 0, "It has a short hash");
        Expect.IsTrue(DefDatabase<UnusedDef>.GetByShortHash(def.shortHash) == def, "It is found");
    }

    // The game logs an error for a def that has a short hash when it gives them out.
    [Test]
    public static void ItIsLeftToTheGameBeforeTheGameGivesOutShortHashes()
    {
        using var restorer = new StateRestorer();
        var def = Add(restorer, new UnusedDef { defName = DefName });
        restorer.OnDispose(() => PlayDataLoader.loadedInt = true);
        PlayDataLoader.loadedInt = false;

        def.GiveShortHash();

        Expect.IsTrue(def.shortHash == 0);
    }
}
