// InlinedCallersTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

/// <summary>
/// What the runtime and Harmony do when a method is patched after a caller that inlined it was
/// compiled. The tests for RimWorld 1.7 run on the game's own runtime where the game is installed,
/// and otherwise, as in CI, on standard .NET, where only the callers differ that
/// <see cref="_unrefreshed"/> is for.
/// </summary>
public sealed class InlinedCallersTests : IDisposable
{
    /// <summary>
    /// What a caller returns that inlined the method before it was patched, and that wasn't patched
    /// itself since. On the game's runtime for 1.7, which Harmony patches through this assembly,
    /// such a caller uses the patch.
    /// </summary>
    private static readonly int _unrefreshed = AppDomain
        .CurrentDomain.GetAssemblies()
        .Any(assembly => assembly.GetName().Name == "HarmonyMod.RuntimeIL")
        ? InliningSample.Patched
        : InliningSample.Original;

    private readonly InliningSample _sample = new();

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void ACallerCompiledAfterThePatchUsesIt()
    {
        _sample.PatchSmall();

        Assert.Equal(InliningSample.Patched, _sample.CallCaller());
    }

    [Fact]
    public void ACallerCompiledBeforeThePatchIgnoresIt()
    {
        _ = _sample.CallCaller();

        _sample.PatchSmall();

        Assert.Equal(InliningSample.Patched, _sample.CallSmall());
        Assert.Equal(_unrefreshed, _sample.CallCaller());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PatchingTheCallerAfterwardsMakesItUseThePatch(bool withEmptyPrefix)
    {
        _ = _sample.CallCaller();
        _sample.PatchSmall();

        if (withEmptyPrefix)
        {
            _sample.PatchWithEmptyPrefix(_sample.Caller);
        }
        else
        {
            _sample.PatchWithNothing(_sample.Caller);
        }

        Assert.Equal(InliningSample.Patched, _sample.CallCaller());
    }

    [Fact]
    public void ARefreshedCallerFollowsThePatchBeingRemovedAndAppliedAgain()
    {
        _ = _sample.CallCaller();
        _sample.PatchSmall();
        _sample.PatchWithEmptyPrefix(_sample.Caller);
        _sample.Unpatch(_sample.Caller);
        Assert.Equal(InliningSample.Patched, _sample.CallCaller());

        _sample.Unpatch(_sample.Small);
        Assert.Equal(InliningSample.Original, _sample.CallCaller());

        _sample.PatchSmall();
        Assert.Equal(InliningSample.Patched, _sample.CallCaller());
    }

    [Fact]
    public void PatchingTheCallerFirstDoesNotHelp()
    {
        _ = _sample.CallCaller();
        _sample.PatchWithNothing(_sample.Caller);
        _ = _sample.CallCaller();

        _sample.PatchSmall();

        Assert.Equal(_unrefreshed, _sample.CallCaller());
    }

    [Fact]
    public void ACallerThatInlinedTheCallerHasToBePatchedItself()
    {
        _ = _sample.CallOuterCaller();
        _sample.PatchSmall();

        _sample.PatchWithNothing(_sample.Caller);
        Assert.Equal(_unrefreshed, _sample.CallOuterCaller());

        _sample.PatchWithNothing(_sample.OuterCaller);
        Assert.Equal(InliningSample.Patched, _sample.CallOuterCaller());
    }

    [Fact]
    public void PatchingTheMethodWithNothingBeforeACallerIsCompiledKeepsItFromBeingInlined()
    {
        _sample.PatchWithNothing(_sample.Small);
        Assert.Equal(InliningSample.Original, _sample.CallOuterCaller());

        _sample.PatchSmall();

        Assert.Equal(InliningSample.Patched, _sample.CallOuterCaller());
    }

#if v1_7_OR_GREATER
    [Fact]
    public void ACallerThatWasNotOptimizedYetUsesThePatch()
    {
        using InliningSample sample = new(optimizeAtOnce: false);
        _ = sample.CallCaller();

        sample.PatchSmall();

        Assert.Equal(InliningSample.Patched, sample.CallCaller());
    }
#endif
}
