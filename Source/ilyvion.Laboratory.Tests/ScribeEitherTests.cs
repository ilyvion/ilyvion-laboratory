// ScribeEitherTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using RimWorld.Planet;

namespace ilyvion.Laboratory.Tests;

// Regression suite for commit 0bf0f96 ("fix(either): address scribe data loss, BodyPart null
// handling and incorrect docs"). Before that fix, Scribe_Either.LookValue called the various
// Scribe_X.Look(ref localVar, ...) helpers for the Reference/LocalTargetInfo/TargetInfo/
// GlobalTargetInfo/BodyPart lookmodes but never wrote localVar back into the `value` parameter
// (itself a `ref either._left`/`ref either._right`), so anything loaded through those lookmodes
// was silently dropped: the Either kept whatever default it started with instead of the value
// Scribe just resolved. These tests drive a real Scribe save/load/cross-ref-resolve cycle (via
// ilyvion.Laboratory's CustomStream Scribe helpers, so no on-disk save file is needed) and assert
// the round-tripped Either actually carries the resolved value.
[TestFixture(TestType.MainMenu)]
internal sealed class ScribeEitherTests
{
    /// <summary>
    /// A minimal cross-referenceable object usable with <see cref="LookMode.Reference"/> without
    /// needing a real <see cref="Thing"/>/map.
    /// </summary>
    private sealed class FakeReferenceable : IExposable, ILoadReferenceable
    {
        public string LoadId = Guid.NewGuid().ToString();

        public string GetUniqueLoadID() => LoadId;

        public void ExposeData() { }
    }

    private static int _nextThingId = 1;

    /// <summary>
    /// A <see cref="Thing"/> stand-in with a no-op <see cref="ExposeData"/>, used as a
    /// <see cref="LocalTargetInfo"/>/<see cref="TargetInfo"/>/<see cref="GlobalTargetInfo"/>
    /// target without needing a real <see cref="Thing"/>/map. Two things need bypassing to make a
    /// Thing usable outside a loaded Game: <see cref="Thing.PostMake"/> calls
    /// <see cref="ThingIDMaker.GiveIDTo(Thing)"/>, which needs <see cref="Find.UniqueIDsManager"/>
    /// (worked around by never calling <see cref="ThingMaker.MakeThing(ThingDef, ThingDef)"/>, and
    /// setting <see cref="Thing.thingIDNumber"/> directly instead); and the real
    /// <see cref="Thing.ExposeData"/> touches further game state (e.g.
    /// <see cref="Find.FactionManager"/>) when Scribe re-invokes it during
    /// <see cref="CrossRefHandler.ResolveAllCrossReferences"/> (worked around by this no-op
    /// override — its own field data isn't what these tests are exercising).
    /// </summary>
    private sealed class FakeThing : Thing
    {
        public override void ExposeData() { }
    }

    private static FakeThing MakeBareThing(ThingDef def) =>
        new() { def = def, thingIDNumber = _nextThingId++ };

    /// <summary>
    /// Drives <see cref="Scribe_Either.Look{TLeft, TRight}"/> through a full save, then a
    /// load/resolve-cross-refs/post-load-init cycle, entirely in memory. Registers the referenced
    /// objects for cross-ref resolution while loading, so that lookmodes like
    /// <see cref="LookMode.Reference"/> can find them.
    /// </summary>
    private sealed class ScribeRoundTripHarness<TLeft, TRight>(
        string label,
        LookMode leftLookMode,
        LookMode rightLookMode,
        IReadOnlyList<ILoadReferenceable> extraCrossRefs
    ) : IExposable
    {
        public Either<TLeft, TRight>? Value;

        public void ExposeData()
        {
#pragma warning disable IDE0001 // Simplify Names
            Scribe_Either.Look<TLeft, TRight>(
                ref Value,
                label,
                leftLookMode: leftLookMode,
                rightLookMode: rightLookMode
            );
#pragma warning restore IDE0001 // Simplify Names

            if (Scribe.mode == LoadSaveMode.Saving)
            {
                // Extra cross-refs are never actually deep-saved anywhere in this harness's
                // document (they're kept alive in test memory across the round trip instead), so
                // tell the DevMode diagnostic checker not to warn about that.
                foreach (var extraCrossRef in extraCrossRefs)
                {
                    Scribe.saver.loadIDsErrorsChecker.RegisterDeepSaved(extraCrossRef, label);
                }
            }
            else if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                foreach (var extraCrossRef in extraCrossRefs)
                {
                    Scribe.loader.crossRefs.RegisterForCrossRefResolve((IExposable)extraCrossRef);
                }
            }
        }

        public static Either<TLeft, TRight>? RoundTrip(
            Either<TLeft, TRight>? value,
            LookMode leftLookMode = LookMode.Undefined,
            LookMode rightLookMode = LookMode.Undefined,
            params ILoadReferenceable[] extraCrossRefs
        )
        {
            const string label = "either";

            var saveHarness = new ScribeRoundTripHarness<TLeft, TRight>(
                label,
                leftLookMode,
                rightLookMode,
                extraCrossRefs
            )
            {
                Value = value,
            };
            var loadHarness = new ScribeRoundTripHarness<TLeft, TRight>(
                label,
                leftLookMode,
                rightLookMode,
                extraCrossRefs
            );
            ScribeRoundTrip.Run(saveHarness, loadHarness);

            return loadHarness.Value;
        }
    }

    [Test]
    public static void ReferenceLookModeRoundTripsLeftValue()
    {
        // Regression guard: previously the resolved reference was computed but never written
        // back into `either._left`, so the loaded Either kept its default (null) left value.
        var referenced = new FakeReferenceable();
        var original = Either<FakeReferenceable, FakeReferenceable>.Left(referenced);

        var loaded = ScribeRoundTripHarness<FakeReferenceable, FakeReferenceable>.RoundTrip(
            original,
            leftLookMode: LookMode.Reference,
            rightLookMode: LookMode.Reference,
            referenced
        );

        Expect.IsTrue(loaded != null);
        if (loaded == null)
        {
            return;
        }
        Expect.IsTrue(loaded.IsLeft);
        Expect.IsTrue(ReferenceEquals(loaded.UnwrapLeft(), referenced));
    }

    [Test]
    public static void ReferenceLookModeRoundTripsRightValue()
    {
        var referenced = new FakeReferenceable();
        var original = Either<FakeReferenceable, FakeReferenceable>.Right(referenced);

        var loaded = ScribeRoundTripHarness<FakeReferenceable, FakeReferenceable>.RoundTrip(
            original,
            leftLookMode: LookMode.Reference,
            rightLookMode: LookMode.Reference,
            referenced
        );

        Expect.IsTrue(loaded != null);
        if (loaded == null)
        {
            return;
        }
        Expect.IsTrue(loaded.IsRight);
        Expect.IsTrue(ReferenceEquals(loaded.UnwrapRight(), referenced));
    }

    [Test]
    public static void LocalTargetInfoLookModeRoundTripsThingTarget()
    {
        var thing = MakeBareThing(ThingDefOf.Silver);
        LocalTargetInfo target = thing;
        var original = Either<LocalTargetInfo, int>.Left(target);

        var loaded = ScribeRoundTripHarness<LocalTargetInfo, int>.RoundTrip(
            original,
            leftLookMode: LookMode.LocalTargetInfo,
            rightLookMode: LookMode.Value,
            thing
        );

        Expect.IsTrue(loaded != null);
        if (loaded == null)
        {
            return;
        }
        Expect.IsTrue(loaded.IsLeft);
        Expect.IsTrue(ReferenceEquals(loaded.UnwrapLeft().Thing, thing));
    }

    [Test]
    public static void TargetInfoLookModeRoundTripsThingTarget()
    {
        var thing = MakeBareThing(ThingDefOf.Silver);
        TargetInfo target = thing;
        var original = Either<TargetInfo, int>.Left(target);

        var loaded = ScribeRoundTripHarness<TargetInfo, int>.RoundTrip(
            original,
            leftLookMode: LookMode.TargetInfo,
            rightLookMode: LookMode.Value,
            thing
        );

        Expect.IsTrue(loaded != null);
        if (loaded == null)
        {
            return;
        }
        Expect.IsTrue(loaded.IsLeft);
        Expect.IsTrue(ReferenceEquals(loaded.UnwrapLeft().Thing, thing));
    }

    [Test]
    public static void GlobalTargetInfoLookModeRoundTripsThingTarget()
    {
        var thing = MakeBareThing(ThingDefOf.Silver);
        GlobalTargetInfo target = thing;
        var original = Either<GlobalTargetInfo, int>.Left(target);

        var loaded = ScribeRoundTripHarness<GlobalTargetInfo, int>.RoundTrip(
            original,
            leftLookMode: LookMode.GlobalTargetInfo,
            rightLookMode: LookMode.Value,
            thing
        );

        Expect.IsTrue(loaded != null);
        if (loaded == null)
        {
            return;
        }
        Expect.IsTrue(loaded.IsLeft);
        Expect.IsTrue(ReferenceEquals(loaded.UnwrapLeft().Thing, thing));
    }

    [Test]
    public static void BodyPartLookModeRoundTripsNonNullValue()
    {
        var corePart = BodyDefOf.Human.corePart;
        var original = Either<BodyPartRecord, int>.Left(corePart);

        var loaded = ScribeRoundTripHarness<BodyPartRecord, int>.RoundTrip(
            original,
            leftLookMode: LookMode.BodyPart,
            rightLookMode: LookMode.Value
        );

        Expect.IsTrue(loaded != null);
        if (loaded == null)
        {
            return;
        }
        Expect.IsTrue(loaded.IsLeft);
        Expect.IsTrue(ReferenceEquals(loaded.UnwrapLeft(), corePart));
    }

    [Test]
    public static void BodyPartLookModeAcceptsNullValue()
    {
        // Regression guard: the old `value is not BodyPartRecord bodyPartRecord` pattern match
        // rejected null (a type pattern never matches null), so saving/loading a null
        // BodyPartRecord under LookMode.BodyPart threw InvalidOperationException. The fixed
        // pattern (`value is not null and not BodyPartRecord`) lets null through.
        BodyPartRecord? nullPart = null;
        var original = Either<BodyPartRecord?, int>.Left(nullPart);

        var loaded = ScribeRoundTripHarness<BodyPartRecord?, int>.RoundTrip(
            original,
            leftLookMode: LookMode.BodyPart,
            rightLookMode: LookMode.Value
        );

        Expect.IsTrue(loaded != null);
        if (loaded == null)
        {
            return;
        }
        Expect.IsTrue(loaded.IsLeft);
        Expect.IsTrue(loaded.UnwrapLeft() is null);
    }

    [Test]
    public static void DefLookModeRoundTripsLeftValue()
    {
        var loaded = ScribeRoundTripHarness<ThingDef, int>.RoundTrip(
            Either<ThingDef, int>.Left(ThingDefOf.Silver),
            leftLookMode: LookMode.Def,
            rightLookMode: LookMode.Value
        );

        Expect.IsTrue(loaded is { IsLeft: true });
        Expect.IsTrue(ReferenceEquals(loaded!.UnwrapLeft(), ThingDefOf.Silver));
    }

    [Test]
    public static void DefLookModeRoundTripsDifferentDefTypesOnEachSide()
    {
        var left = ScribeRoundTripHarness<ThingDef, BodyDef>.RoundTrip(
            Either<ThingDef, BodyDef>.Left(ThingDefOf.Silver),
            leftLookMode: LookMode.Def,
            rightLookMode: LookMode.Def
        );
        var right = ScribeRoundTripHarness<ThingDef, BodyDef>.RoundTrip(
            Either<ThingDef, BodyDef>.Right(BodyDefOf.Human),
            leftLookMode: LookMode.Def,
            rightLookMode: LookMode.Def
        );

        Expect.IsTrue(left is { IsLeft: true });
        Expect.IsTrue(ReferenceEquals(left!.UnwrapLeft(), ThingDefOf.Silver));
        Expect.IsTrue(right is { IsRight: true });
        Expect.IsTrue(ReferenceEquals(right!.UnwrapRight(), BodyDefOf.Human));
    }

    [Test]
    public static void DefLookModeRoundTripsNullValue()
    {
        var loaded = ScribeRoundTripHarness<ThingDef?, int>.RoundTrip(
            Either<ThingDef?, int>.Left(null),
            leftLookMode: LookMode.Def,
            rightLookMode: LookMode.Value
        );

        Expect.IsTrue(loaded is { IsLeft: true });
        Expect.IsTrue(loaded!.UnwrapLeft() is null);
    }

#if v1_7_OR_GREATER
    // Regression guard: every call looked Scribe_Defs.Look up and invoked it through reflection.
    [Test]
    public static void LookDefAllocatesNothingAfterTheFirstCall()
    {
        // Scribe_Defs.Look itself does nothing while Scribe is inactive.
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
        var def = ThingDefOf.Silver;
        Scribe_Either.LookDef(ref def, "def");

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            Scribe_Either.LookDef(ref def, "def");
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Expect.AreEqual(0L, allocated);
        Expect.IsTrue(ReferenceEquals(def, ThingDefOf.Silver));
    }
#endif

    private sealed class UnresolvableLookModeValue;

    // Regression guard: this error was logged without the mod-name prefix.
    [Test]
    [ErrorsAllowed("must have lookMode set explicitly")]
    public static void UnresolvableLookModeErrorHasModNamePrefix()
    {
        _ = ScribeRoundTripHarness<UnresolvableLookModeValue, int>.RoundTrip(
            Either<UnresolvableLookModeValue, int>.Left(new UnresolvableLookModeValue()),
            rightLookMode: LookMode.Value
        );

        var error =
            $"Scribe_Either.Look call with a value of type '{typeof(UnresolvableLookModeValue)}' must have lookMode set explicitly.";
        var texts = LogAssertions.LoggedTexts(error);
        Expect.IsNotEmpty(texts);
        Expect.All(texts, t => t == $"[ilyvion's Laboratory] {error}");
    }
}
