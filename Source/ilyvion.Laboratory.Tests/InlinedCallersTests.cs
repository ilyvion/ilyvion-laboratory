// InlinedCallersTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UnitTests;

namespace ilyvion.Laboratory.Tests;

// The unit tests of the same name cover more cases, but not with the game's runtime and Harmony.
[TestFixture(TestType.MainMenu)]
internal sealed class InlinedCallersTests
{
#if v1_7_OR_GREATER
    [Test]
    public static void CallersThatInlinedTheMethodUseThePatch()
    {
        using InliningSample sample = new();
        Expect.IsTrue(InliningSample.HasInlinedSmall(sample.CallCaller), "Caller");
        Expect.IsTrue(InliningSample.HasInlinedSmall(sample.CallOuterCaller), "OuterCaller");

        sample.PatchSmall();
        Expect.AreEqual(InliningSample.Patched, sample.CallCaller());
        Expect.AreEqual(InliningSample.Patched, sample.CallOuterCaller());

        sample.Unpatch(sample.Small);
        Expect.AreEqual(InliningSample.Original, sample.CallCaller());
        Expect.AreEqual(InliningSample.Original, sample.CallOuterCaller());
    }
#else
    [Test]
    public static void ACallerCompiledBeforeThePatchIgnoresItUntilItIsPatched()
    {
        using InliningSample sample = new();
        _ = sample.CallCaller();

        sample.PatchSmall();
        Expect.AreEqual(InliningSample.Patched, sample.CallSmall());
        Expect.AreEqual(InliningSample.Original, sample.CallCaller());

        sample.PatchWithNothing(sample.Caller);
        Expect.AreEqual(InliningSample.Patched, sample.CallCaller());
    }

    [Test]
    public static void ACallerThatInlinedTheCallerHasToBePatchedItself()
    {
        using InliningSample sample = new();
        _ = sample.CallOuterCaller();
        sample.PatchSmall();

        sample.PatchWithNothing(sample.Caller);
        Expect.AreEqual(InliningSample.Original, sample.CallOuterCaller());

        sample.PatchWithNothing(sample.OuterCaller);
        Expect.AreEqual(InliningSample.Patched, sample.CallOuterCaller());
    }

    [Test]
    public static void PatchingTheMethodWithNothingBeforeACallerIsCompiledKeepsItFromBeingInlined()
    {
        using InliningSample sample = new();
        sample.PatchWithNothing(sample.Small);
        Expect.AreEqual(InliningSample.Original, sample.CallOuterCaller());

        sample.PatchSmall();
        Expect.AreEqual(InliningSample.Patched, sample.CallOuterCaller());
    }
#endif
}
