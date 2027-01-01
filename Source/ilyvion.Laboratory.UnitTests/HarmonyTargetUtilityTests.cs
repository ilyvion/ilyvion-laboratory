// HarmonyTargetUtilityTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class HarmonyTargetUtilityTests
{
    private static class Outer
    {
        public static int OuterTarget() => 0;

        public static Func<int> WithLocalFunction(int captured)
        {
            return CapturingLocalTarget;

            int CapturingLocalTarget()
            {
                return captured++;
            }
        }

        private static class Middle
        {
            public static void MiddleTarget() { }

            private static class Inner
            {
                public static void InnerTarget() { }

                public static void InnerOther() { }
            }
        }
    }

    private static List<string> Names(IEnumerable<MethodInfo> methods) =>
        [.. methods.Select(m => m.Name).OrderBy(n => n, StringComparer.Ordinal)];

    [Fact]
    public static void FindsMethodsOnTypeAndNestedTypesAtAnyDepth()
    {
        var result = HarmonyTargetUtility.FindMethods(typeof(Outer), "Target");

        Assert.Equal(4, result.Count);
        var names = Names(result);
        Assert.Contains("OuterTarget", names);
        Assert.Contains("MiddleTarget", names);
        Assert.Contains("InnerTarget", names);
        Assert.Contains(names, n => n.Contains("CapturingLocalTarget", StringComparison.Ordinal));
    }

    [Fact]
    public static void FindsCompilerGeneratedLocalFunction()
    {
        var result = HarmonyTargetUtility.FindMethods(typeof(Outer), "CapturingLocalTarget");

        _ = Assert.Single(result);
        Assert.True(result[0].DeclaringType != typeof(Outer));
    }

    [Fact]
    public static void RequiresEveryNameFragment()
    {
        var result = HarmonyTargetUtility.FindMethods(typeof(Outer), "Inner", "Target");

        _ = Assert.Single(result);
        Assert.Equal("InnerTarget", result[0].Name);
    }

    [Fact]
    public static void NameFragmentsAreCaseSensitive()
    {
        var result = HarmonyTargetUtility.FindMethods(typeof(Outer), "innertarget");

        Assert.Empty(result);
    }

    [Fact]
    public static void FindsMethodsMatchingPredicate()
    {
        var result = HarmonyTargetUtility.FindMethods(
            typeof(Outer),
            m => m.Name.StartsWith("Inner", StringComparison.Ordinal)
        );

        Assert.Equal(2, result.Count);
        var names = Names(result);
        Assert.Equal("InnerOther", names[0]);
        Assert.Equal("InnerTarget", names[1]);
    }

    [Fact]
    public static void ExpectSingleAcceptsOneMethodWithoutLogging()
    {
        List<string> errors = [];

        var result = HarmonyTargetUtility.ExpectSingle(
            HarmonyTargetUtility.FindMethods(typeof(Outer), "InnerTarget"),
            "patch Outer.InnerTarget",
            errors.Add
        );

        Assert.True(result);
        Assert.Empty(errors);
    }

    [Fact]
    public static void ExpectSingleRejectsNoMethodsAndLogs()
    {
        List<string> errors = [];

        var result = HarmonyTargetUtility.ExpectSingle(
            HarmonyTargetUtility.FindMethods(typeof(Outer), "Missing"),
            "patch Outer.Missing",
            errors.Add
        );

        Assert.False(result);
        _ = Assert.Single(errors);
        Assert.Equal(
            "Could not patch Outer.Missing, expected exactly one target method but found 0",
            errors[0]
        );
    }

    [Fact]
    public static void ExpectSingleRejectsSeveralMethodsAndLogsThem()
    {
        List<string> errors = [];

        var result = HarmonyTargetUtility.ExpectSingle(
            HarmonyTargetUtility.FindMethods(typeof(Outer), "Inner"),
            "patch Outer.Inner",
            errors.Add
        );

        Assert.False(result);
        _ = Assert.Single(errors);
        Assert.StartsWith(
            "Could not patch Outer.Inner, expected exactly one target method but found 2: ",
            errors[0],
            StringComparison.Ordinal
        );
        Assert.True(errors[0].Contains(".InnerTarget", StringComparison.Ordinal));
        Assert.True(errors[0].Contains(".InnerOther", StringComparison.Ordinal));
    }

    private static class Generic<T>
    {
        internal static Type First() => typeof(T);

        internal static Type Second() => typeof(T);
    }

    [Fact]
    public static void ExpectSingleNamesTheTypesOfSeveralMethodsAsInCode()
    {
        List<string> errors = [];

        _ = HarmonyTargetUtility.ExpectSingle(
            [
                ((Func<Type>)Generic<int>.First).Method,
                ((Func<Type>)Generic<List<string>>.Second).Method,
            ],
            "patch Generic",
            errors.Add
        );

        const string className = "ilyvion.Laboratory.UnitTests.HarmonyTargetUtilityTests";
        Assert.Equal(
            "Could not patch Generic, expected exactly one target method but found 2: "
                + $"{className}.Generic<int>.First, {className}.Generic<List<string>>.Second",
            Assert.Single(errors)
        );
    }

    [Fact]
    public static void PreventInliningRejectsNull() =>
        _ = Assert.Throws<ArgumentNullException>(() => HarmonyTargetUtility.PreventInlining(null!));

    [Fact]
    public static void PreventInliningAddsNoPatchesToTheMethod()
    {
        using InliningSample sample = new();

        HarmonyTargetUtility.PreventInlining(sample.Small);

        Assert.Empty(AppliedPatches.GetPatchesOn(sample.Small));
        Assert.Equal(InliningSample.Original, sample.CallSmall());
        Assert.Equal(InliningSample.Original, sample.CallOuterCaller());
    }

#if v1_7_OR_GREATER
    [Fact]
    public static void PreventInliningLeavesTheMethodAlone()
    {
        using InliningSample sample = new();

        HarmonyTargetUtility.PreventInlining(sample.Small);

        Assert.Null(Harmony.GetPatchInfo(sample.Small));
    }
#else
    [Fact]
    public static void PreventInliningMakesALaterPatchWorkForCallersThatRanBeforeIt()
    {
        using InliningSample sample = new();
        HarmonyTargetUtility.PreventInlining(sample.Small);
        _ = sample.CallCaller();
        _ = sample.CallOuterCaller();

        sample.PatchSmall();
        Assert.Equal(InliningSample.Patched, sample.CallCaller());
        Assert.Equal(InliningSample.Patched, sample.CallOuterCaller());

        sample.Unpatch(sample.Small);
        Assert.Equal(InliningSample.Original, sample.CallCaller());
        Assert.Equal(InliningSample.Original, sample.CallOuterCaller());

        sample.PatchSmall();
        Assert.Equal(InliningSample.Patched, sample.CallCaller());
        Assert.Equal(InliningSample.Patched, sample.CallOuterCaller());
    }

    [Fact]
    public static void PreventInliningKeepsThePatchesThatTheMethodHas()
    {
        using InliningSample sample = new();
        sample.PatchSmall();

        HarmonyTargetUtility.PreventInlining(sample.Small);

        _ = Assert.Single(AppliedPatches.GetPatchesOn(sample.Small));
        Assert.Equal(InliningSample.Patched, sample.CallCaller());
    }

    [Fact]
    public static void PreventInliningWorksForAMethodWhosePatchesWereRemoved()
    {
        using InliningSample sample = new();
        sample.PatchSmall();
        sample.Unpatch(sample.Small);

        HarmonyTargetUtility.PreventInlining(sample.Small);
        Assert.Equal(InliningSample.Original, sample.CallCaller());

        sample.PatchSmall();
        Assert.Equal(InliningSample.Patched, sample.CallCaller());
    }
#endif
}
