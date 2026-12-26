// DiagnosticsRegistryTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Reflection.Emit;

namespace ilyvion.Laboratory.UnitTests;

public sealed class DiagnosticsRegistryTests : IDisposable
{
    private static readonly Assembly _testAssembly = typeof(DiagnosticsRegistryTests).Assembly;
    private static readonly Assembly _otherAssembly = typeof(Harmony).Assembly;
    private static readonly Assembly _systemAssembly = typeof(List<string>).Assembly;

    private readonly DiagnosticsRegistry _original = DiagnosticsRegistry.Current;
    private readonly DiagnosticsRegistry _registry = new();

    public DiagnosticsRegistryTests()
    {
        DiagnosticsRegistry.Current = _registry;
    }

    public void Dispose() => DiagnosticsRegistry.Current = _original;

    // Stands in for a mod class, whose LogError method is inherited from the library's.
    private class ModBase
    {
        public List<string> Errors { get; } = [];

        public void LogError(string error) => Errors.Add(error);
    }

    private sealed class CallingMod : ModBase;

    private static void FailToPatch(
        string target,
        string detail = "[pop] not found.",
        Action<string>? logError = null
    ) =>
        _ = TranspilerUtility.PatchOrOriginal(
            [new CodeInstruction(OpCodes.Ret)],
            target,
            logError ?? (_ => { }),
            _ => throw new TranspilerMismatchException(detail)
        );

    private static TranspilerFallbackEvent Fallback(string target, params Assembly[] sources) =>
        new(target, "detail", unavailableFeature: null, sources);

    private string[] ReportTexts() => [.. _registry.GetEvents().Select(e => e.ReportText)];

    [Fact]
    public void AFallbackToTheOriginalIsRecordedWithTheTextThatIsLogged()
    {
        List<string> errors = [];

        FailToPatch("patch Target", logError: errors.Add);

        var recorded = Assert.IsType<TranspilerFallbackEvent>(Assert.Single(_registry.GetEvents()));
        Assert.Equal("patch Target", recorded.Subject);
        Assert.Equal(
            "Could not patch Target, IL does not match expectations: [pop] not found.",
            recorded.ReportText
        );
        Assert.Equal(recorded.ReportText, Assert.Single(errors));
    }

    [Fact]
    public void AMatchingTranspilerRecordsNothing()
    {
        _ = TranspilerUtility.PatchOrOriginal(
            [new CodeInstruction(OpCodes.Ret)],
            "patch Target",
            _ => { },
            _ => { }
        );

        Assert.Empty(_registry.GetEvents());
    }

    [Fact]
    public void AFallbackComesFromTheAssemblyOfTheTranspilerBody()
    {
        FailToPatch("patch Target", logError: new List<string>().Add);

        Assert.Equal(_testAssembly, _registry.GetEvents().Single().Sources[0]);
    }

    [Fact]
    public void AMismatchThatMakesAFeatureUnavailableSaysSoInTheReportButNotInTheLog()
    {
        List<string> errors = [];

        var matched = TranspilerUtility.TryPatch(
            [new CodeInstruction(OpCodes.Ret)],
            "reverse patch Target",
            errors.Add,
            _ => throw new TranspilerMismatchException("[pop] not found."),
            generator: null,
            unavailableFeature: "SomeFeature",
            out var result
        );

        Assert.False(matched);
        Assert.Equal(OpCodes.Ret, Assert.Single(result).opcode);
        const string LogText =
            "Could not reverse patch Target, IL does not match expectations: [pop] not found.";
        Assert.Equal(LogText, Assert.Single(errors));
        Assert.Equal($"{LogText} SomeFeature is unavailable.", Assert.Single(ReportTexts()));
    }

    [Fact]
    public void ASkippedPatchIsRecordedWithTheMethodsFound()
    {
        List<string> errors = [];
        MethodInfo[] methods =
        [
            AccessTools.Method(typeof(ModBase), nameof(ModBase.LogError)),
            AccessTools.Method(typeof(DiagnosticsRegistryTests), nameof(Dispose)),
        ];

        _ = HarmonyTargetUtility.ExpectSingle(methods, "patch Several", errors.Add);
        _ = HarmonyTargetUtility.ExpectSingle([], "patch Missing", errors.Add);

        Assert.All(_registry.GetEvents(), e => Assert.IsType<SkippedPatchEvent>(e));
        Assert.Equal(errors, ReportTexts());
        Assert.Contains("found 2: ", errors[0], StringComparison.Ordinal);
        Assert.Contains(".LogError, ", errors[0], StringComparison.Ordinal);
        Assert.EndsWith(".Dispose", errors[0], StringComparison.Ordinal);
        Assert.EndsWith("found 0", errors[1], StringComparison.Ordinal);
    }

    [Fact]
    public void ExpectSingleRecordsNothingForOneMethod()
    {
        _ = HarmonyTargetUtility.ExpectSingle(
            [AccessTools.Method(typeof(ModBase), nameof(ModBase.LogError))],
            "patch Target",
            _ => { }
        );

        Assert.Empty(_registry.GetEvents());
    }

    [Fact]
    public void ASkippedPatchComesFromTheAssemblyOfTheModThatLogsIt()
    {
        _ = HarmonyTargetUtility.ExpectSingle([], "patch Target", new CallingMod().LogError);

        Assert.Equal(_testAssembly, Assert.Single(_registry.GetEvents().Single().Sources));
    }

    [Fact]
    public void TheLibraryIsNotASource()
    {
        // A method of this assembly, called on an object of the library.
        var callback = (Action)
            Delegate.CreateDelegate(
                typeof(Action),
                new DiagnosticsRegistry(),
                AccessTools.Method(typeof(DiagnosticsRegistryTests), nameof(CalledOnTheLibrary))
            );

        Assert.Equal(_testAssembly, Assert.Single(DiagnosticEvent.SourcesOf(callback)));
    }

    private static void CalledOnTheLibrary(object registry) => _ = registry;

    [Fact]
    public void ARepeatedProblemIsKeptOnceWithItsLatestDetail()
    {
        FailToPatch("patch First", "old detail");
        FailToPatch("patch Second");
        FailToPatch("patch First", "new detail");

        var texts = ReportTexts();
        Assert.Equal(2, texts.Length);
        Assert.EndsWith(
            "patch First, IL does not match expectations: new detail",
            texts[0],
            StringComparison.Ordinal
        );
        Assert.Contains("patch Second", texts[1], StringComparison.Ordinal);
    }

    [Fact]
    public void TheSameTargetIsKeptForEachSourceAndKindOfEvent()
    {
        _registry.Record(Fallback("patch Target", _testAssembly));
        _registry.Record(Fallback("patch Target", _otherAssembly));
        _registry.Record(new SkippedPatchEvent("patch Target", [], [_testAssembly]));

        Assert.Equal(3, _registry.GetEvents().Count);
    }

    private static string? ModOf(Assembly assembly) =>
        assembly == _testAssembly ? "Test mod"
        : assembly == _otherAssembly ? "Other mod"
        : null;

    [Fact]
    public void EventsAreGroupedByTheFirstSourceThatIsAModWithUnknownModsLast()
    {
        var groups = DiagnosticsRegistry.GroupByMod(
            [
                Fallback("a", _systemAssembly),
                Fallback("b", _systemAssembly, _otherAssembly, _testAssembly),
                Fallback("c", _testAssembly),
                Fallback("d", _otherAssembly),
                Fallback("e"),
            ],
            ModOf
        );

        Assert.Equal(
            "Other mod:b,d;Test mod:c;:a,e",
            string.Join(
                ";",
                groups.Select(g => $"{g.Key}:{string.Join(",", g.Select(e => e.Subject))}")
            )
        );
    }

    [Fact]
    public void TheReportListsEveryEventUnderItsMod()
    {
        var groups = DiagnosticsRegistry.GroupByMod(
            [
                Fallback("patch A", _systemAssembly),
                Fallback("patch B", _testAssembly),
                Fallback("patch C", _testAssembly),
            ],
            ModOf
        );

        Assert.Equal(
            "TEST MOD:\n"
                + "- Could not patch B, IL does not match expectations: detail\n"
                + "- Could not patch C, IL does not match expectations: detail\n"
                + "\n"
                + "Unknown mod:\n"
                + "- Could not patch A, IL does not match expectations: detail\n",
            DiagnosticsRegistry.FormatReport(groups, name => name.ToUpperInvariant())
        );
    }
}
