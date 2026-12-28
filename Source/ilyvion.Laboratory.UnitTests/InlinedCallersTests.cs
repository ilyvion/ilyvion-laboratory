// InlinedCallersTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

/// <summary>
/// What the runtime and Harmony do when a method is patched after a caller that inlined it was
/// compiled. For RimWorld 1.7 this is .NET without the changes in the game's own runtime, which the
/// in-game tests of the same name run on.
/// </summary>
public sealed class InlinedCallersTests : IDisposable
{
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
        Assert.Equal(InliningSample.Original, _sample.CallCaller());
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

        Assert.Equal(InliningSample.Original, _sample.CallCaller());
    }

    [Fact]
    public void ACallerThatInlinedTheCallerHasToBePatchedItself()
    {
        _ = _sample.CallOuterCaller();
        _sample.PatchSmall();

        _sample.PatchWithNothing(_sample.Caller);
        Assert.Equal(InliningSample.Original, _sample.CallOuterCaller());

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
