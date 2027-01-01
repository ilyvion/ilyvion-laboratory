// InvolvedPatchesTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Xml;

namespace ilyvion.Laboratory.UnitTests;

public sealed class InvolvedPatchesTests : IDisposable
{
    private const string HarmonyId = "ilyvion.laboratory.unittests.involved";
    private const string Heading =
        "\nPatches of other mods on the methods above, which may be involved:\n";
    private const string ModsHeading = "\nOther mods with methods above, which may be involved:\n";
    private const string ThrowingMethod =
        "ilyvion.Laboratory.UnitTests.InvolvedPatchesTests.Throws()";
    private const string PatchedMethod =
        "ilyvion.Laboratory.UnitTests.InvolvedPatchesTests.Throws(): prefix, postfix";

    private static readonly Assembly _patchingAssembly = typeof(InvolvedPatchesTests).Assembly;

    // Any assembly that has none of the patches.
    private static readonly Assembly _failingAssembly = typeof(Harmony).Assembly;

    private readonly Harmony _harmony = new(HarmonyId);

    public InvolvedPatchesTests()
    {
        InvolvedPatches.NameOfMod = assembly =>
            assembly == _patchingAssembly ? "Patching mod"
            : assembly == _failingAssembly ? "Failing mod"
            : null;
        HarmonyMethod patch = new(typeof(InvolvedPatchesTests), nameof(Patch));
        _ = _harmony.Patch(
            AccessTools.Method(typeof(InvolvedPatchesTests), nameof(Throws))!,
            prefix: patch,
            postfix: patch
        );
        _ = _harmony.Patch(
            AccessTools.Method(typeof(InvolvedPatchesTests), nameof(NotCalled))!,
            prefix: patch
        );
    }

    public void Dispose()
    {
        _harmony.UnpatchAll(HarmonyId);
        InvolvedPatches.ResetNameOfMod();
    }

    private static void Patch() { }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Throws() => throw new InvalidOperationException("expected");

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CallsThrows()
    {
        Throws();
        NotCalled();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void NotCalled() { }

    private static Exception Catch(Action action) =>
        Record.Exception(action) ?? throw new InvalidOperationException("Nothing was thrown");

    private static string AddTo(Exception exception, params Assembly[] sources) =>
        new InvolvedPatches(exception).AddToReportText("text", sources);

    [Fact]
    public void TheMethodsAndPatchesOfOtherModsOnTheStackAreListed() =>
        Assert.Equal(
            $"text{ModsHeading}  Patching mod: {ThrowingMethod}"
                + $"{Heading}  Patching mod [{HarmonyId}]: {PatchedMethod}",
            AddTo(Catch(Throws), _failingAssembly)
        );

    [Fact]
    public void ThePatchesOnTheStackOfAnInnerExceptionAreListed() =>
        Assert.Contains(
            PatchedMethod,
            AddTo(new InvalidOperationException("outer", Catch(Throws)), _failingAssembly),
            StringComparison.Ordinal
        );

    [Fact]
    public void APatchOfNoKnownModIsListedWithItsHarmonyId()
    {
        InvolvedPatches.NameOfMod = _ => null;

        Assert.Contains(
            $"  Unknown mod [{HarmonyId}]: ",
            AddTo(Catch(Throws), _failingAssembly),
            StringComparison.Ordinal
        );
    }

    private const string ReplacedMethod =
        "ilyvion.Laboratory.UnitTests.InvolvedPatchesTests.Replaced()";

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Replaced() { }

    private static bool ReplaceAndThrow()
    {
        new CancellationToken(canceled: true).ThrowIfCancellationRequested();
        return false;
    }

    private void ReplaceWithFailingPrefix() =>
        _ = _harmony.Patch(
            AccessTools.Method(typeof(InvolvedPatchesTests), nameof(Replaced))!,
            prefix: new(typeof(InvolvedPatchesTests), nameof(ReplaceAndThrow))
        );

    [Fact]
    public void OnlyThePatchesThatAlwaysReplaceTheMethodAreListedAsDoingSo()
    {
        const string otherId = HarmonyId + ".other";
        Harmony other = new(otherId);
        ReplaceWithFailingPrefix();
        try
        {
            _ = other.Patch(
                AccessTools.Method(typeof(InvolvedPatchesTests), nameof(Replaced))!,
                postfix: new(typeof(InvolvedPatchesTests), nameof(Patch))
            );

            Assert.EndsWith(
                $"{Heading}  Patching mod [{HarmonyId}]: {ReplacedMethod}: prefix; "
                    + "a prefix always returns false\n"
                    + $"  Patching mod [{otherId}]: {ReplacedMethod}: postfix",
                AddTo(Catch(Replaced), _failingAssembly),
                StringComparison.Ordinal
            );
        }
        finally
        {
            other.UnpatchAll(otherId);
        }
    }

    [Fact]
    public void TheModsOwnPatchesAreLeftOut()
    {
        Assert.Equal("text", AddTo(Catch(Throws), _patchingAssembly));

        // Another assembly of the same mod.
        InvolvedPatches.NameOfMod = _ => "Same mod";
        Assert.Equal("text", AddTo(Catch(Throws), _failingAssembly));
    }

    [Fact]
    public void AnExceptionThatPassedNoMethodOfAModAddsNothing()
    {
        Assert.Equal("text", AddTo(new InvalidOperationException("not thrown"), _failingAssembly));
        // Thrown and caught by methods that belong to no mod, like those of the game.
        Assert.Equal(
            "text",
            AddTo(
                Catch(new CancellationToken(canceled: true).ThrowIfCancellationRequested),
                _failingAssembly
            )
        );
    }

    [Fact]
    public void AModIsListedOnceWithTheMethodClosestToTheThrow()
    {
        var text = AddTo(Catch(CallsThrows), _failingAssembly);

        Assert.Contains(
            $"{ModsHeading}  Patching mod: {ThrowingMethod}\n",
            text,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain(nameof(CallsThrows), text, StringComparison.Ordinal);
    }

    [Fact]
    public void AModWhoseMethodThrewAnInnerExceptionIsListed() =>
        Assert.Contains(
            $"{ModsHeading}  Patching mod: {ThrowingMethod}",
            AddTo(new InvalidOperationException("outer", Catch(Throws)), _failingAssembly),
            StringComparison.Ordinal
        );

    // Harmony makes the call that throws, so its method is the closest one that can be named.
    private static void ThrowInHarmony() => _ = new Harmony(null!);

    [Fact]
    public void ALibraryIsNotListedButTheModThatCalledItIs()
    {
        var exception = Catch(ThrowInHarmony);
        Assert.Contains("HarmonyLib.Harmony..ctor", exception.ToString(), StringComparison.Ordinal);

        Assert.Equal(
            $"text{ModsHeading}  Patching mod: "
                + "ilyvion.Laboratory.UnitTests.InvolvedPatchesTests.ThrowInHarmony()",
            AddTo(exception)
        );
    }

    [Fact]
    public void AModThatOnlyCalledTheMethodThatThrewIsNotListed() =>
        // Harmony's method threw, and is the failing mod's here.
        Assert.Equal("text", AddTo(Catch(ThrowInHarmony), _failingAssembly));

    private const string LogModsHeading =
        "\nOther mods with methods above, which may be involved: ";
    private const string LogPatchesHeading =
        "\nOther mods with patches on the methods above, which may be involved: ";

    [Fact]
    public void TheLogNamesEachOtherModOnceWithoutItsMethodsAndPatches() =>
        Assert.Equal(
            $"text{LogModsHeading}Patching mod{LogPatchesHeading}Patching mod",
            InvolvedPatches.AddToLogText("text", Catch(CallsThrows), _failingAssembly)
        );

    [Fact]
    public void TheLogOnlyNamesAModThatAlwaysReplacesAMethod()
    {
        ReplaceWithFailingPrefix();

        Assert.EndsWith(
            $"{LogPatchesHeading}Patching mod",
            InvolvedPatches.AddToLogText("text", Catch(Replaced), _failingAssembly),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void TheLogNamesAPatchOfNoKnownModByItsHarmonyId()
    {
        InvolvedPatches.NameOfMod = _ => null;

        Assert.Equal(
            $"text{LogPatchesHeading}{HarmonyId}",
            InvolvedPatches.AddToLogText("text", Catch(Throws), _failingAssembly)
        );
    }

    [Fact]
    public void TheLogDoesNotNameTheModThatLogsTheException()
    {
        Assert.Equal(
            "text",
            InvolvedPatches.AddToLogText("text", Catch(Throws), _patchingAssembly)
        );
        Assert.Equal(
            "text",
            InvolvedPatches.AddToLogText(
                "text",
                new InvalidOperationException("not thrown"),
                _failingAssembly
            )
        );
    }

    [Fact]
    public void ThePatchesOfAMethodAreOnlyReadAgainForTheLogWhenTheyChange()
    {
        const string otherId = HarmonyId + ".other";
        Harmony other = new(otherId);
        var method = AccessTools.Method(typeof(InvolvedPatchesTests), nameof(Throws))!;
        var before = AppliedPatches.DescribePatchesOf(method, readPrefixes: false);
        Assert.Same(before, AppliedPatches.DescribePatchesOf(method, readPrefixes: false));

        try
        {
            _ = other.Patch(method, postfix: new(typeof(InvolvedPatchesTests), nameof(Patch)));

            Assert.Equal(
                [HarmonyId, otherId],
                AppliedPatches
                    .DescribePatchesOf(method, readPrefixes: false)
                    .Select(patches => patches.HarmonyId)
            );
        }
        finally
        {
            other.Unpatch(method, HarmonyPatchType.All, otherId);
        }

        Assert.Equal(before, AppliedPatches.DescribePatchesOf(method, readPrefixes: false));
    }

    private static string LogText() =>
        InvolvedPatches.AddToLogText("text", Catch(Throws), _failingAssembly);

    [Fact]
    public void TheLogNamesPatchesThatWereAppliedAfterAnEarlierError()
    {
        InvolvedPatches.NameOfMod = _ => null;
        const string otherId = HarmonyId + ".other";
        Harmony other = new(otherId);
        var method = AccessTools.Method(typeof(InvolvedPatchesTests), nameof(Throws))!;
        Assert.Equal($"text{LogPatchesHeading}{HarmonyId}", LogText());

        try
        {
            _ = other.Patch(method, postfix: new(typeof(InvolvedPatchesTests), nameof(Patch)));

            Assert.Equal($"text{LogPatchesHeading}{HarmonyId}, {otherId}", LogText());
        }
        finally
        {
            other.Unpatch(method, HarmonyPatchType.All, otherId);
        }

        Assert.Equal($"text{LogPatchesHeading}{HarmonyId}", LogText());
    }

    [Fact]
    public void AnErrorWhileFindingTheNamesLeavesTheLoggedTextAsItIs()
    {
        InvolvedPatches.NameOfMod = _ => throw new InvalidOperationException("no names");

        Assert.Equal("text", InvolvedPatches.AddToLogText("text", Catch(Throws), _failingAssembly));
    }

    [Fact]
    public void ARepeatedFailureIsReportedWithTheInvolvedPatches() =>
        Assert.EndsWith(
            $"{Heading}  Patching mod [{HarmonyId}]: {PatchedMethod}",
            new FeatureFailedEvent(
                "Radar",
                Catch(Throws),
                isTurnedOff: false,
                [_failingAssembly]
            ).ReportText,
            StringComparison.Ordinal
        );

    [Fact]
    public void AFailedBackCompatReplacementIsReportedWithTheInvolvedPatches()
    {
        // A function of this class would make the patches the mod's own.
        DynamicMethod method = new(
            "Replace",
            typeof(Type),
            [typeof(Type), typeof(string), typeof(XmlNode)]
        );
        var generator = method.GetILGenerator();
        generator.Emit(OpCodes.Ldnull);
        generator.Emit(OpCodes.Ret);
        var replacement = (GetBackCompatibleType)
            method.CreateDelegate(typeof(GetBackCompatibleType));

        Assert.EndsWith(
            $"{Heading}  Patching mod [{HarmonyId}]: {PatchedMethod}",
            new BackCompatFailedEvent(replacement, typeof(object), "Old", Catch(Throws)).ReportText,
            StringComparison.Ordinal
        );
    }
}
