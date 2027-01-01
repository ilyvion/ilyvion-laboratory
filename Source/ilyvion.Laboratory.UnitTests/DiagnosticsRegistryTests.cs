// DiagnosticsRegistryTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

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

    private static FeatureFailedEvent FeatureFailure(string name, bool isTurnedOff) =>
        new(name, new InvalidOperationException("expected"), isTurnedOff, [_testAssembly]);

    [Fact]
    public void TheProblemVersionOnlyChangesForNewProblemsAndNewStatuses()
    {
        Assert.Equal(0, _registry.ProblemVersion);

        _registry.Record(FeatureFailure("Radar", isTurnedOff: false));
        var first = _registry.ProblemVersion;
        Assert.NotEqual(0, first);

        _registry.Record(FeatureFailure("Radar", isTurnedOff: false));
        Assert.Equal(first, _registry.ProblemVersion);

        _registry.Record(FeatureFailure("Radar", isTurnedOff: true));
        var turnedOff = _registry.ProblemVersion;
        Assert.NotEqual(first, turnedOff);

        _registry.Record(FeatureFailure("Sonar", isTurnedOff: false));
        Assert.NotEqual(turnedOff, _registry.ProblemVersion);
    }

    [Fact]
    public void TheLastRecordingNumberChangesEachTimeAKnownFailureHappensAgain()
    {
        Assert.Equal(0, _registry.LastRecordingNumber);

        _registry.Record(FeatureFailure("Radar", isTurnedOff: false));
        Assert.Equal(1, _registry.LastRecordingNumber);

        _registry.Record(FeatureFailure("Radar", isTurnedOff: false));
        Assert.Equal(2, _registry.LastRecordingNumber);
    }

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
            AccessTools.Method(typeof(ModBase), nameof(ModBase.LogError))!,
            AccessTools.Method(typeof(DiagnosticsRegistryTests), nameof(Dispose))!,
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
            [AccessTools.Method(typeof(ModBase), nameof(ModBase.LogError))!],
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
                AccessTools.Method(typeof(DiagnosticsRegistryTests), nameof(CalledOnTheLibrary))!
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

    private static TranspilerFallbackEvent Unavailable(string target, params Assembly[] sources) =>
        new(target, "detail", "SomeFeature", sources);

    // The mods with their status and events, in order.
    private static string Describe(params DiagnosticEvent[] events) =>
        string.Join(
            "; ",
            ModHealth
                .ForMods(["Zebra mod", "healthy mod"], events, ModOf, name => name)
                .Select(health =>
                    $"{health.Mod ?? "?"} {health.Status}:"
                    + string.Join(",", health.Events.Select(e => e.Subject))
                )
        );

    [Fact]
    public void EventsBelongToTheFirstSourceThatIsAModWithUnknownModsLast() =>
        Assert.Equal(
            "Other mod Degraded:b,d; Test mod Degraded:c; ? Degraded:a,e; "
                + "healthy mod Healthy:; Zebra mod Healthy:",
            Describe(
                Fallback("a", _systemAssembly),
                Fallback("b", _systemAssembly, _otherAssembly, _testAssembly),
                Fallback("c", _testAssembly),
                Fallback("d", _otherAssembly),
                Fallback("e")
            )
        );

    [Fact]
    public void TheWorstEventDecidesAModsStatusAndTheWorstModsComeFirst() =>
        Assert.Equal(
            "Test mod Broken:b,c; ? Broken:d; Other mod Degraded:a; "
                + "healthy mod Healthy:; Zebra mod Healthy:",
            Describe(
                Fallback("a", _otherAssembly),
                Unavailable("b", _testAssembly),
                Fallback("c", _testAssembly),
                Unavailable("d")
            )
        );

    [Fact]
    public void AnEventGivenWithItsModBelongsToThatMod()
    {
        var healths = ModHealth.ForMods(
            ["Test mod"],
            [Fallback("a", _testAssembly)],
            ModOf,
            name => name,
            [("Test mod", Fallback("b")), (null, Fallback("c"))]
        );

        Assert.Equal(
            "Test mod:a,b; ?:c",
            string.Join(
                "; ",
                healths.Select(health =>
                    $"{health.Mod ?? "?"}:{string.Join(",", health.Events.Select(e => e.Subject))}"
                )
            )
        );
    }

    [Fact]
    public void OnlyAProblemThatMakesSomethingFailIsBroken()
    {
        Assert.Equal(HealthStatus.Degraded, Fallback("patch Target").Status);
        Assert.Equal(
            HealthStatus.Degraded,
            new SkippedPatchEvent("patch Target", [], [_testAssembly]).Status
        );
        Assert.Equal(HealthStatus.Broken, Unavailable("reverse patch Target").Status);
        Assert.Equal(HealthStatus.Broken, PatchAllFailed("some.id").Status);
        Assert.Equal(HealthStatus.Degraded, IntegrationFailed(_testAssembly).Status);
        Assert.Equal(HealthStatus.Degraded, IntegrationTooOld().Status);
    }

    private static readonly Exception _nestedException = new InvalidOperationException(
        "outer",
        new ArgumentException("inner")
    );

    private static PatchAllFailedEvent PatchAllFailed(string harmonyId) =>
        new(new PatchSet(_testAssembly, harmonyId), _nestedException);

    private static IntegrationFailedEvent IntegrationFailed(params Assembly[] sources) =>
        new("other.mod", "Other mod", _nestedException, sources);

    private static IntegrationTooOldEvent IntegrationTooOld() =>
        new("other.mod", "Other mod", "1.2.0", "1.1.9-beta", [_testAssembly]);

    [Fact]
    public void AFailureToApplyPatchesIsReportedWithTheWholeException()
    {
        var patches = PatchAllFailed("some.id");
        var integration = IntegrationFailed(_testAssembly);

        Assert.Equal(
            $"Could not apply the patches in {_testAssembly.GetName().Name} as some.id:\n"
                + _nestedException,
            patches.ReportText
        );
        Assert.Equal(_testAssembly, Assert.Single(patches.Sources));
        Assert.Equal(
            "Integration with Other mod (other.mod) is disabled, its patches could not be applied:\n"
                + _nestedException,
            integration.ReportText
        );
    }

    [Fact]
    public void AnIntegrationThatDidNotFindWhatItNeedsIsReportedWithTheWholeException()
    {
        var notBound = new IntegrationNotBoundEvent(
            "other.mod",
            "Other mod",
            _nestedException,
            [_testAssembly]
        );

        Assert.Equal(HealthStatus.Degraded, notBound.Status);
        Assert.Equal(
            "Integration with Other mod (other.mod) is disabled, it did not find what it needs in "
                + $"the mod:\n{_nestedException}",
            notBound.ReportText
        );
    }

    [Fact]
    public void AnIntegrationWithATooOldModIsReportedWithBothVersions() =>
        Assert.Equal(
            "Integration with Other mod (other.mod) is skipped, it needs at least version 1.2.0 "
                + "of the mod, but 1.1.9-beta is installed",
            IntegrationTooOld().ReportText
        );

    [Fact]
    public void TheMessagesOfAnExceptionIncludeThoseInsideItOnce() =>
        Assert.Equal(
            "outer\ninner",
            PatchAllFailedEvent.MessagesOf(new InvalidOperationException("outer", _nestedException))
        );

    [Fact]
    public void FailuresOfDifferentPatchesAreKeptApart()
    {
        _registry.Record(PatchAllFailed("some.id"));
        _registry.Record(PatchAllFailed("other.id"));
        _registry.Record(IntegrationFailed(_testAssembly));
        _registry.Record(IntegrationFailed(_testAssembly, _otherAssembly));

        Assert.Equal(4, _registry.GetEvents().Count);
    }

    [Fact]
    public void PatchesAppliedTwiceAreKeptOnce()
    {
        _registry.Record(new PatchSet(_testAssembly, "some.id"));
        _registry.Record(new PatchSet(_testAssembly, "some.id"));
        _registry.Record(new PatchSet(_testAssembly, "other.id"));

        Assert.Equal(["some.id", "other.id"], _registry.GetPatchSets().Select(s => s.HarmonyId));
    }
}
