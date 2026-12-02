// ScribeInitReversePatchTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

// Regression guard for BO-1: the transpilers' 'IL does not match expectations' errors were logged
// without the mod-name prefix, so they looked like they came from vanilla code.
[TestFixture(TestType.MainMenu)]
internal sealed class ScribeInitReversePatchTests
{
    private const string LoadingError =
        "Could not reverse patch ScribeLoader.InitLoading, IL does not match expectations: instantiation of StreamReader not found [newobj].";
    private const string SavingError =
        "Could not reverse patch ScribeSaver.InitSaving, IL does not match expectations: assignment of Scribe.mode not found.";

    private static MethodInfo TranspilerOf(Type patchType) =>
        HarmonyTargetUtility.FindMethods(patchType, "Transpiler").Single();

    private static void ExpectPrefixedErrorOnMismatch(Type patchType, string error)
    {
        _ = TranspilerOf(patchType).Invoke(null, [new List<CodeInstruction>(), null]);

        IlyvionModTests.ExpectLoggedOnce("[ilyvion's Laboratory]", error);
    }

    private static void ExpectNoDirectLogCalls(Type patchType)
    {
        var calledMethods = PatchProcessor
            .GetOriginalInstructions(TranspilerOf(patchType))
            .Select(i => i.operand)
            .OfType<MethodInfo>()
            .ToList();

        Expect.Any(calledMethods, m => m.DeclaringType == typeof(Logger));
        Expect.None(calledMethods, m => m.DeclaringType == typeof(Log));
    }

    [Test]
    [ErrorsAllowed("Could not reverse patch ScribeLoader.InitLoading")]
    public static void InitLoadingMismatchErrorHasModNamePrefix() =>
        ExpectPrefixedErrorOnMismatch(typeof(Verse_ScribeLoader_InitLoading_Reverse), LoadingError);

    [Test]
    [ErrorsAllowed("Could not reverse patch ScribeSaver.InitSaving")]
    public static void InitSavingMismatchErrorHasModNamePrefix() =>
        ExpectPrefixedErrorOnMismatch(typeof(Verse_ScribeSaver_InitSaving_Reverse), SavingError);

    [Test]
    public static void InitLoadingTranspilerLogsOnlyThroughLogger() =>
        ExpectNoDirectLogCalls(typeof(Verse_ScribeLoader_InitLoading_Reverse));

    [Test]
    public static void InitSavingTranspilerLogsOnlyThroughLogger() =>
        ExpectNoDirectLogCalls(typeof(Verse_ScribeSaver_InitSaving_Reverse));

    private static void ExpectMismatchErrorsName(Type patchType, string patchedMethod)
    {
        var errors = PatchProcessor
            .GetOriginalInstructions(TranspilerOf(patchType))
            .Select(i => i.operand)
            .OfType<string>()
            .Where(s => s.Contains("IL does not match expectations", StringComparison.Ordinal))
            .ToList();

        Expect.IsNotEmpty(errors);
        Expect.All(
            errors,
            e =>
                e.StartsWith(
                    $"Could not reverse patch {patchedMethod}, IL does not match expectations: ",
                    StringComparison.Ordinal
                )
        );
    }

    [Test]
    public static void InitLoadingMismatchErrorsNameThePatchedMethod() =>
        ExpectMismatchErrorsName(
            typeof(Verse_ScribeLoader_InitLoading_Reverse),
            "ScribeLoader.InitLoading"
        );

    // Regression guard for BO-5: one of the saving patch's errors named ScribeLoader.InitLoading.
    [Test]
    public static void InitSavingMismatchErrorsNameThePatchedMethod() =>
        ExpectMismatchErrorsName(
            typeof(Verse_ScribeSaver_InitSaving_Reverse),
            "ScribeSaver.InitSaving"
        );
}
