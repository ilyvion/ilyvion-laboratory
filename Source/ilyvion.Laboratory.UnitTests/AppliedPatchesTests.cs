// AppliedPatchesTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class AppliedPatchesTests : IDisposable
{
    private const string FirstId = "ilyvion.laboratory.unittests.applied.first";
    private const string SecondId = "ilyvion.laboratory.unittests.applied.second";
    private const string ClassName = "ilyvion.Laboratory.UnitTests.AppliedPatchesTests";

    private static readonly Assembly _assembly = typeof(AppliedPatchesTests).Assembly;

    private readonly Harmony _first = new(FirstId);
    private readonly Harmony _second = new(SecondId);

    public void Dispose()
    {
        foreach (var harmony in new[] { _first, _second })
        {
            foreach (var method in harmony.GetPatchedMethods().ToList())
            {
                harmony.Unpatch(method, HarmonyPatchType.All, harmony.Id);
            }
        }
    }

    private static void Prefix() { }

    private static void Postfix() { }

    private static bool ReplacingPrefix() => false;

    private static HarmonyMethod PatchMethod(string name) => new(typeof(AppliedPatchesTests), name);

    private static MethodInfo Method(string name) =>
        AccessTools.Method(typeof(AppliedPatchesTests), name)!;

    private static int Current() => 1;

    [Obsolete("Use Current.")]
    internal static int Old() => 1;

    [Obsolete("Use another property.")]
    internal static int OldProperty => 1;

    internal static int CurrentProperty => 1;

    [Obsolete("Use another event.")]
    internal static event Action OldEvent
    {
        add { }
        remove { }
    }

    [Obsolete("Use another class.")]
    private static class OldClass
    {
        internal static class Nested
        {
            internal static int Get() => 1;
        }
    }

    [Fact]
    public void ThePatchesOnAMethodAreGroupedByHarmonyId()
    {
        var method = Method(nameof(Current));
        _ = _first.Patch(
            method,
            prefix: PatchMethod(nameof(Prefix)),
            postfix: PatchMethod(nameof(Postfix))
        );
        _ = _second.Patch(method, postfix: PatchMethod(nameof(Postfix)));

        Assert.Equal(
            [
                new PatchesOnMethod(_assembly, FirstId, "prefix, postfix", false),
                new PatchesOnMethod(_assembly, SecondId, "postfix", false),
            ],
            AppliedPatches.GetPatchesOn(method).OrderBy(p => p.HarmonyId, StringComparer.Ordinal)
        );
    }

    [Fact]
    public void OnlyThePatchesWithAPrefixThatAlwaysReturnsFalseAlwaysReplaceTheMethod()
    {
        var method = Method(nameof(Current));
        _ = _first.Patch(method, prefix: PatchMethod(nameof(Prefix)));
        _ = _second.Patch(
            method,
            prefix: PatchMethod(nameof(ReplacingPrefix)),
            postfix: PatchMethod(nameof(Postfix))
        );
        PatchSet first = new(_assembly, FirstId);
        PatchSet second = new(_assembly, SecondId);

        Assert.Equal(
            [
                new PatchesOnMethod(_assembly, FirstId, "prefix", false),
                new PatchesOnMethod(_assembly, SecondId, "prefix, postfix", true),
            ],
            AppliedPatches.GetPatchesOn(method).OrderBy(p => p.HarmonyId, StringComparer.Ordinal)
        );
        var described = AppliedPatches.Describe([first, second]);
        Assert.False(Assert.Single(described[first]).AlwaysReplaced);
        Assert.True(Assert.Single(described[second]).AlwaysReplaced);
    }

    [Fact]
    public void AMethodWithoutPatchesHasNone() =>
        Assert.Empty(AppliedPatches.GetPatchesOn(Method(nameof(Current))));

    [Fact]
    public void APatchedMethodIsDescribedWithTheKindsOfItsOwnPatchSet()
    {
        var method = Method(nameof(Current));
        PatchSet set = new(_assembly, FirstId);
        _ = _first.Patch(method, prefix: PatchMethod(nameof(Prefix)));
        _ = _second.Patch(method, postfix: PatchMethod(nameof(Postfix)));

        Assert.Equal(
            new PatchedMethod(method, $"{ClassName}.Current(): prefix", null, false),
            Assert.Single(AppliedPatches.Describe([set])[set])
        );
    }

    private static class Generic<T>
    {
        internal static void TakeMany(
            int number,
            float? optional,
            List<string> list,
            T[] array,
            T value
        ) => _ = (number, optional, list, array, value);
    }

    private static void TakeReferences(
        ref int changed,
        in float? read,
        out List<string>[] made,
        ref (int, string) pair
    )
    {
        changed++;
        made = [];
        pair = ((int)(read ?? 0), "");
    }

    [Fact]
    public void TheTypesInTheNameOfAMethodAreWrittenAsInCode()
    {
        Assert.Equal(
            $"{ClassName}.Generic<string>.TakeMany(int, float?, List<string>, string[], string)",
            AppliedPatches.NameOf(
                AccessTools.Method(typeof(Generic<string>), nameof(Generic<>.TakeMany))!
            )
        );
        Assert.Equal(
            $"{ClassName}.Generic<>.TakeMany(int, float?, List<string>, T[], T)",
            AppliedPatches.NameOf(
                AccessTools.Method(typeof(Generic<>), nameof(Generic<>.TakeMany))!
            )
        );
        Assert.Equal(
            $"{ClassName}.TakeReferences(ref int, in float?, out List<string>[], ref (int, string))",
            AppliedPatches.NameOf(Method(nameof(TakeReferences)))
        );
    }

    [Fact]
    public void APatchedMethodThatIsObsoleteIsMarked()
    {
        PatchSet set = new(_assembly, FirstId);
        _ = _first.Patch(Method("Old"), prefix: PatchMethod(nameof(Prefix)));

        Assert.Equal(
            "Use Current.",
            Assert.Single(AppliedPatches.Describe([set])[set]).Obsolete?.Message
        );
    }

    [Theory]
    [InlineData("Old", "Use Current.")]
    [InlineData("get_OldProperty", "Use another property.")]
    [InlineData("add_OldEvent", "Use another event.")]
    [InlineData("remove_OldEvent", "Use another event.")]
    [InlineData("Current", null)]
    [InlineData("get_CurrentProperty", null)]
    public void AMethodIsObsoleteIfItOrItsPropertyOrEventIs(string name, string? message) =>
        Assert.Equal(message, AppliedPatches.ObsoleteAttributeOf(Method(name))?.Message);

    [Fact]
    public void AMethodOfATypeInAnObsoleteOneIsObsolete()
    {
        var nested = typeof(AppliedPatchesTests)
            .GetNestedType("OldClass", AccessTools.all)!
            .GetNestedType("Nested", AccessTools.all)!;

        Assert.Equal(
            "Use another class.",
            AppliedPatches.ObsoleteAttributeOf(AccessTools.Method(nested, "Get")!)?.Message
        );
    }
}
