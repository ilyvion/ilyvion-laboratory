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
        "Could not reverse patch ScribeLoader.InitLoading, IL does not match expectations: instantiation of StreamReader not found.";
    private const string SavingError =
        "Could not reverse patch ScribeSaver.InitSaving, IL does not match expectations: instantiation of FileStream not found.";

    private static MethodInfo TranspilerOf(Type patchType) =>
        HarmonyTargetUtility.FindMethods(patchType, "Transpiler").Single();

    private static void ExpectPrefixedErrorOnMismatch(Type patchType, string error)
    {
        _ = TranspilerOf(patchType).Invoke(null, [new List<CodeInstruction>(), null]);

        // Other tests in this fixture log the same error.
        var logged = LogAssertions.LoggedTexts(error);
        Expect.IsNotEmpty(logged);
        Expect.All(logged, t => t == $"[ilyvion's Laboratory] {error}");
    }

    [Test]
    [ErrorsAllowed("Could not reverse patch ScribeLoader.InitLoading")]
    public static void InitLoadingMismatchErrorHasModNamePrefix() =>
        ExpectPrefixedErrorOnMismatch(typeof(Verse_ScribeLoader_InitLoading_Reverse), LoadingError);

    [Test]
    [ErrorsAllowed("Could not reverse patch ScribeSaver.InitSaving")]
    public static void InitSavingMismatchErrorHasModNamePrefix() =>
        ExpectPrefixedErrorOnMismatch(typeof(Verse_ScribeSaver_InitSaving_Reverse), SavingError);

    // Cuts the game's method off right before the last use of a member that the transpiler looks for.
    private static void ExpectMismatchWithout(
        Type patchType,
        MethodBase original,
        Type declaringType,
        string memberName,
        string error
    )
    {
        var instructions = PatchProcessor.GetOriginalInstructions(original, out var generator);
        var index = instructions.FindLastIndex(i =>
            i.operand is MemberInfo m && m.DeclaringType == declaringType && m.Name == memberName
        );
        Expect.GreaterThan(index, 0);

        var result = Transpile(patchType, instructions.Take(index), generator);

        OpCode[] throwingBody = [OpCodes.Ldstr, OpCodes.Newobj, OpCodes.Throw];
        Expect.IsTrue(result.Select(i => i.opcode).SequenceEqual(throwingBody));
        var message =
            $"Could not reverse patch {original.DeclaringType?.Name}.{original.Name}, IL does not match expectations: {error} not found.";
        var logged = LogAssertions.LoggedTexts(message);
        Expect.IsNotEmpty(logged);
        Expect.All(logged, t => t == $"[ilyvion's Laboratory] {message}");
    }

    // Regression guard: one of the saving patch's errors named ScribeLoader.InitLoading.
    [TestCase(typeof(StreamReader), ".ctor", "instantiation of StreamReader")]
    [TestCase(typeof(Log), nameof(Log.Error), "call to Log.Error after storing Exception")]
    [ErrorsAllowed("Could not reverse patch ScribeLoader.InitLoading")]
    public static void InitLoadingMismatchIsLoggedAndDiscardsPartialPatch(
        Type declaringType,
        string memberName,
        string error
    ) =>
        ExpectMismatchWithout(
            typeof(Verse_ScribeLoader_InitLoading_Reverse),
            AccessTools.Method(typeof(ScribeLoader), nameof(ScribeLoader.InitLoading))!,
            declaringType,
            memberName,
            error
        );

    [TestCase(typeof(FileStream), ".ctor", "instantiation of FileStream")]
    [TestCase(
        typeof(System.Xml.XmlWriterSettings),
        "set_Indent",
        "assignment of XmlWriterSettings.Indent"
    )]
    [TestCase(typeof(Log), nameof(Log.Error), "call to Log.Error after storing Exception")]
    [ErrorsAllowed("Could not reverse patch ScribeSaver.InitSaving")]
    public static void InitSavingMismatchIsLoggedAndDiscardsPartialPatch(
        Type declaringType,
        string memberName,
        string error
    ) =>
        ExpectMismatchWithout(
            typeof(Verse_ScribeSaver_InitSaving_Reverse),
            AccessTools.Method(typeof(ScribeSaver), nameof(ScribeSaver.InitSaving))!,
            declaringType,
            memberName,
            error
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
            AccessTools.Method(typeof(ScribeInitReversePatchTests), original)!,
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

    private static List<CodeInstruction> Transpile(
        Type patchType,
        IEnumerable<CodeInstruction> instructions,
        ILGenerator generator
    ) =>
        [
            .. TranspilerOf(patchType).Invoke(null, [instructions.ToList(), generator])
                as IEnumerable<CodeInstruction>
                ?? [],
        ];

    private static void SwapLocals(IEnumerable<CodeInstruction> instructions, int a, int b)
    {
        OpCode[] loads = [OpCodes.Ldloc_0, OpCodes.Ldloc_1, OpCodes.Ldloc_2, OpCodes.Ldloc_3];
        OpCode[] stores = [OpCodes.Stloc_0, OpCodes.Stloc_1, OpCodes.Stloc_2, OpCodes.Stloc_3];
        foreach (var opCodes in new[] { loads, stores })
        {
            foreach (var instruction in instructions)
            {
                var index = Array.IndexOf(opCodes, instruction.opcode);
                if (index == a || index == b)
                {
                    instruction.opcode = opCodes[index == a ? b : a];
                }
            }
        }
    }

    private static string Describe(IEnumerable<CodeInstruction> instructions) =>
        string.Join(
            "\n",
            instructions.Select(i => $"{i.opcode} {(i.operand is Label ? "label" : i.operand)}")
        );

    private static void ExpectSamePatchWithSwappedLocals(
        Type patchType,
        MethodBase original,
        int a,
        int b
    )
    {
        var instructions = PatchProcessor.GetOriginalInstructions(original, out var generator);
        var expected = Transpile(patchType, instructions, generator);
        Expect.GreaterThan(expected.Count, 10);

        var swapped = PatchProcessor.GetOriginalInstructions(original, out var swappedGenerator);
        SwapLocals(swapped, a, b);
        var actual = Transpile(patchType, swapped, swappedGenerator);
        SwapLocals(actual, a, b);

        Expect.AreEqual(Describe(expected), Describe(actual));
    }

    // Regression guard: the transpilers looked for hardcoded local variable slots, so a game update
    // that only numbered the locals differently broke them or made them edit the wrong instructions.
    [TestCase(0, 1)]
    [TestCase(1, 2)]
    [TestCase(2, 3)]
    public static void InitLoadingPatchDoesNotDependOnLocalVariableSlots(int a, int b) =>
        ExpectSamePatchWithSwappedLocals(
            typeof(Verse_ScribeLoader_InitLoading_Reverse),
            AccessTools.Method(typeof(ScribeLoader), nameof(ScribeLoader.InitLoading))!,
            a,
            b
        );

    [TestCase(0, 1)]
    [TestCase(1, 2)]
    [TestCase(0, 2)]
    public static void InitSavingPatchDoesNotDependOnLocalVariableSlots(int a, int b) =>
        ExpectSamePatchWithSwappedLocals(
            typeof(Verse_ScribeSaver_InitSaving_Reverse),
            AccessTools.Method(typeof(ScribeSaver), nameof(ScribeSaver.InitSaving))!,
            a,
            b
        );

    [TestCase(true, ExpectedResult = true)]
    [TestCase(false, ExpectedResult = false)]
    public static bool InitSavingIndentsOnlyWhenAskedTo(bool useIndentation)
    {
        using var stream = new MemoryStream();
        CustomStreamScribeSaver.InitSaving(stream, "root", useIndentation);
        try
        {
            var value = 1;
            Scribe_Values.Look(ref value, "value");
            Scribe.saver.FinalizeSaving();
        }
        finally
        {
            if (Scribe.mode != LoadSaveMode.Inactive)
            {
                Scribe.ForceStop();
            }
        }

        var xml = System.Text.Encoding.UTF8.GetString(stream.ToArray());
        Expect.IsTrue(xml.Contains("<value>1</value>", StringComparison.Ordinal));
        return xml.Contains("\n\t<value>", StringComparison.Ordinal);
    }

    private static void ExpectExceptionLogged(string message)
    {
        Expect.Any(
            Log.Messages.ToList(),
            m => m.text.StartsWith($"[ilyvion's Laboratory] {message}:\n", StringComparison.Ordinal)
        );
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    [Test]
    [ErrorsAllowed("Exception while init loading using custom StreamReader")]
    public static void InitLoadingLogsAndRethrowsExceptions()
    {
        using var reader = new StreamReader(new MemoryStream());

        _ = Expect.Throws<System.Xml.XmlException>(() =>
            CustomStreamReaderScribeLoader.InitLoading(reader)
        );

        ExpectExceptionLogged("Exception while init loading using custom StreamReader");
    }

    [Test]
    [ErrorsAllowed("Exception while init saving using custom Stream")]
    public static void InitSavingLogsAndRethrowsExceptions()
    {
        using var stream = new MemoryStream();

        _ = Expect.Throws<ArgumentException>(() => CustomStreamScribeSaver.InitSaving(stream, ""));

        ExpectExceptionLogged("Exception while init saving using custom Stream");
    }
}
