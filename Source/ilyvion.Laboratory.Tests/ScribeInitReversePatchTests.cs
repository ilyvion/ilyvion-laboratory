// ScribeInitReversePatchTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Reflection.Emit;
using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

// Regression guard: the transpilers' 'IL does not match expectations' errors were logged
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

    // Regression guard: one of the saving patch's errors named ScribeLoader.InitLoading.
    [Test]
    public static void InitSavingMismatchErrorsNameThePatchedMethod() =>
        ExpectMismatchErrorsName(
            typeof(Verse_ScribeSaver_InitSaving_Reverse),
            "ScribeSaver.InitSaving"
        );

    private static void UnmatchedInitLoading(ScribeLoader loader, string filePath)
    {
        _ = loader;
        _ = filePath;
    }

    private static void UnmatchedInitSaving(
        ScribeSaver saver,
        string filePath,
        string documentElementName,
        bool useIndentation
    )
    {
        _ = saver;
        _ = filePath;
        _ = documentElementName;
        _ = useIndentation;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void InitLoadingStandIn(ScribeLoader loader, StreamReader reader) =>
        throw new NotSupportedException($"Not patched: {loader}, {reader}");

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void InitSavingStandIn(
        ScribeSaver saver,
        Stream stream,
        string documentElementName,
        bool useIndentation
    ) =>
        throw new NotSupportedException(
            $"Not patched: {saver}, {stream}, {documentElementName}, {useIndentation}"
        );

    private static void ReversePatch(string original, string standIn, Type patchType) =>
        _ = Harmony.ReversePatch(
            AccessTools.Method(typeof(ScribeInitReversePatchTests), original),
            new HarmonyMethod(typeof(ScribeInitReversePatchTests), standIn),
            TranspilerOf(patchType)
        );

    // Regression guard: after a mismatch, calling the reverse patch ran the game's own code with a
    // stream where that code expects a file path.
    [Test]
    [ErrorsAllowed("Could not reverse patch ScribeLoader.InitLoading")]
    public static void InitLoadingThrowsWhenItCouldNotBePatched()
    {
        ReversePatch(
            nameof(UnmatchedInitLoading),
            nameof(InitLoadingStandIn),
            typeof(Verse_ScribeLoader_InitLoading_Reverse)
        );

        using var reader = new StreamReader(new MemoryStream());
        var exception = Expect.Throws<InvalidOperationException>(() =>
            InitLoadingStandIn(Scribe.loader, reader)
        );
        Expect.IsTrue(
            exception?.Message.Contains(
                nameof(CustomStreamReaderScribeLoader),
                StringComparison.Ordinal
            ) == true
        );
    }

    [Test]
    [ErrorsAllowed("Could not reverse patch ScribeSaver.InitSaving")]
    public static void InitSavingThrowsWhenItCouldNotBePatched()
    {
        ReversePatch(
            nameof(UnmatchedInitSaving),
            nameof(InitSavingStandIn),
            typeof(Verse_ScribeSaver_InitSaving_Reverse)
        );

        using var stream = new MemoryStream();
        var exception = Expect.Throws<InvalidOperationException>(() =>
            InitSavingStandIn(Scribe.saver, stream, "root", true)
        );
        Expect.IsTrue(
            exception?.Message.Contains(nameof(CustomStreamScribeSaver), StringComparison.Ordinal)
                == true
        );
    }

    private static void ExpectMissingInitializationMessage(
        InvalidOperationException? exception,
        string feature
    ) =>
        Expect.IsTrue(
            exception?.Message.StartsWith(
                $"{feature} is not properly initialized.",
                StringComparison.Ordinal
            ) == true
        );

    // Regression guard: without the companion mod, InitLoading and InitSaving only logged an error,
    // so callers went on to use a Scribe that was never initialized.
    [Test]
    public static void InitLoadingThrowsWithoutTheCompanionMod()
    {
        using var restorer = new StateRestorer();
        restorer.Set(
            () => CustomStreamReaderScribeLoader.initLoadingWithCustomStreamReader,
            v => CustomStreamReaderScribeLoader.initLoadingWithCustomStreamReader = v,
            null
        );

        using var reader = new StreamReader(new MemoryStream());
        var exception = Expect.Throws<InvalidOperationException>(() =>
            CustomStreamReaderScribeLoader.InitLoading(reader)
        );
        ExpectMissingInitializationMessage(exception, nameof(CustomStreamReaderScribeLoader));
    }

    [Test]
    public static void InitSavingThrowsWithoutTheCompanionMod()
    {
        using var restorer = new StateRestorer();
        restorer.Set(
            () => CustomStreamScribeSaver.initSavingWithCustomStream,
            v => CustomStreamScribeSaver.initSavingWithCustomStream = v,
            null
        );

        using var stream = new MemoryStream();
        var exception = Expect.Throws<InvalidOperationException>(() =>
            CustomStreamScribeSaver.InitSaving(stream, "root")
        );
        ExpectMissingInitializationMessage(exception, nameof(CustomStreamScribeSaver));
    }

    // Cuts the game's method off right after it stores the caught exception, so that the
    // transpiler only finds the mismatch after having modified the instructions.
    private static void ExpectOnlyThrowsOnLateMismatch(
        Type patchType,
        MethodBase original,
        OpCode storeException
    )
    {
        var instructions = PatchProcessor.GetOriginalInstructions(original, out var generator);
        var storeIndex = instructions.FindLastIndex(i => i.opcode == storeException);
        Expect.GreaterThan(storeIndex, 0);

        var result =
            TranspilerOf(patchType)
                .Invoke(null, [instructions.Take(storeIndex + 1).ToList(), generator])
            as IEnumerable<CodeInstruction>;

        OpCode[] expected = [OpCodes.Ldstr, OpCodes.Newobj, OpCodes.Throw];
        Expect.IsTrue(result?.Select(i => i.opcode).SequenceEqual(expected) == true);
    }

    [Test]
    [ErrorsAllowed("accessing this not found after storing Exception")]
    public static void InitLoadingDiscardsPartialPatchOnLateMismatch() =>
        ExpectOnlyThrowsOnLateMismatch(
            typeof(Verse_ScribeLoader_InitLoading_Reverse),
            AccessTools.Method(typeof(ScribeLoader), nameof(ScribeLoader.InitLoading)),
            OpCodes.Stloc_3
        );

    [Test]
    [ErrorsAllowed("accessing this not found after storing Exception")]
    public static void InitSavingDiscardsPartialPatchOnLateMismatch() =>
        ExpectOnlyThrowsOnLateMismatch(
            typeof(Verse_ScribeSaver_InitSaving_Reverse),
            AccessTools.Method(typeof(ScribeSaver), nameof(ScribeSaver.InitSaving)),
            OpCodes.Stloc_2
        );
}
