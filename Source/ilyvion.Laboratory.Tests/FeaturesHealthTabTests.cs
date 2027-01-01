// FeaturesHealthTabTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class FeaturesHealthTabTests
{
    private const string EventKeys = "ilyvion.Laboratory.Diagnostics.";

    private static ModContentPack Laboratory => IlyvionsLaboratoryMod._mod.Content;

    private static string TabTitle => Translated(HealthKeys + "Tab.Features");

    private static FailureGuard Guard() =>
        new("Radar", IlyvionsLaboratoryMod._mod.LogError, maxFailures: 2);

    [Test]
    [ErrorsAllowed("Radar failed", "Radar is turned off")]
    public static IEnumerator AFailingFeatureIsRedAndAmberOnceItIsOff()
    {
        using var restorer = PinState();
        var guard = Guard();
        guard.Fail(new InvalidOperationException("first"));

        yield return Draw(new HealthWindow());

        ExpectDetails(
            Laboratory.Name,
            Translated(EventKeys + "Feature.Failed", "Radar", 1, "first"),
            TabTitle
        );
        Expect.IsTrue(_labels.Contains(Translated(HealthKeys + "Summary.Broken", 1, 0)), "Red");

        guard.Fail(new InvalidOperationException("second"));

        yield return Draw(new HealthWindow());

        ExpectDetails(
            Laboratory.Name,
            Translated(EventKeys + "Feature.TurnedOff", "Radar", 2, "second"),
            TabTitle
        );
        Expect.IsTrue(_labels.Contains(Translated(HealthKeys + "Summary.Degraded", 1)), "Amber");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Throws() => throw new InvalidOperationException("expected");

    // Only a FailureGuard turns anything off, and the text used to say it for these too.
    [Test]
    [ErrorsAllowed("GameLoaded", "queued to run on the main thread")]
    public static IEnumerator AFailedCallbackOrActionIsNotSaidToBeTurnedOff()
    {
        using var restorer = PinState();
        LifecycleCallbacks.Run<Action>("GameLoaded", [Throws], callback => callback());
        MainThreadDispatcher.EnqueueAlways(Throws);
        MainThreadDispatcher.Drain();

        yield return Draw(new HealthWindow());

        ExpectDetails(
            Laboratory.Name,
            Translated(
                EventKeys + "Feature.FailedWithoutGuard",
                "FeaturesHealthTabTests.Throws (GameLoaded)",
                1,
                "expected"
            ),
            Translated(
                EventKeys + "Feature.FailedWithoutGuard",
                "FeaturesHealthTabTests.Throws (queued to run on the main thread)",
                1,
                "expected"
            ),
            TabTitle
        );
    }

    // They used to be shown as one problem with only the latest error.
    [Test]
    [ErrorsAllowed("GameLoaded")]
    public static IEnumerator FailedLambdasInTheSameMethodAreNumbered()
    {
        using var restorer = PinState();
        LifecycleCallbacks.Run<Action>(
            "GameLoaded",
            [
                () => throw new InvalidOperationException("first"),
                () => throw new InvalidOperationException("second"),
            ],
            callback => callback()
        );
        var name = DiagnosticsRegistry.Current.GetEvents()[0].Subject;

        yield return Draw(new HealthWindow());

        ExpectDetails(
            Laboratory.Name,
            Translated(EventKeys + "Feature.FailedWithoutGuard", name, 1, "first"),
            Translated(EventKeys + "Feature.FailedWithoutGuard", $"{name} #2", 1, "second"),
            TabTitle
        );
    }

    private sealed class FailedCache : IFailableCache
    {
        public bool IsFailed { get; set; } = true;
    }

    [Test]
    public static void EveryTextAboutAFailureHasTheNumberOfItsProblem()
    {
        var exception = new InvalidOperationException("expected");
        var recovered = new FailedCache() { IsFailed = false };
        List<DiagnosticEvent> problems =
        [
            .. Enum.GetValues<CoroutinePart>()
                .Select(part => new CoroutineFailedEvent("Some.Name", part, exception, [])),
            .. Enum.GetValues<DelayedCallFailure>()
                .Select(failure => new DelayedCallFailedEvent("Some.Name", failure, exception, [])),
            .. Enum.GetValues<RecurringCallbackFailure>()
                .Select(failure => new RecurringCallbackFailedEvent(
                    "Some.Name",
                    failure,
                    exception,
                    []
                )),
            new FeatureFailedEvent("Some.Name", exception, isTurnedOff: false, []),
            new FeatureFailedEvent("Some.Name", exception, isTurnedOff: true, []),
            new FeatureFailedEvent("Some.Name", exception, isTurnedOff: false, [], hasGuard: true),
            new CacheUpdateFailedEvent(new FailedCache(), "Some.Name", exception, []),
            new CacheUpdateFailedEvent(recovered, "Some.Name", exception, []),
        ];

        foreach (var problem in problems)
        {
            problem.Number = 2;
            foreach (var text in new[] { problem.DisplayText, problem.ReportText })
            {
                Expect.IsTrue(text.Contains("Some.Name #2", StringComparison.Ordinal), text);
            }
        }

        var replacement = new BackCompatFailedEvent(
            (_, _, _) => null,
            typeof(object),
            "Some.Class",
            exception
        )
        {
            Number = 2,
        };
        Expect.IsTrue(
            replacement.DisplayText.Contains($"{replacement.Subject} #2", StringComparison.Ordinal),
            replacement.DisplayText
        );
    }

    private static void EmptyPrefix() { }

    // The method and its patch are the Laboratory's, so the failure belongs to no known mod here.
    private static DiagnosticEvent FailInAPatchedMethod()
    {
        using var hook = new ScopedMethodHook(
            AccessTools.Method(typeof(FeaturesHealthTabTests), nameof(Throws)),
            prefix: new HarmonyMethod(typeof(FeaturesHealthTabTests), nameof(EmptyPrefix))
        );
        try
        {
            Throws();
        }
        catch (InvalidOperationException e)
        {
            DiagnosticsRegistry.Current.Record(
                new FeatureFailedEvent("Radar", e, isTurnedOff: false, [])
            );
        }

        // Read while the method is patched, since the patches are only looked up then.
        var problem = DiagnosticsRegistry.Current.GetEvents().Single();
        _ = problem.DisplayText;
        return problem;
    }

    [Test]
    public static void NamesOfModsWithPatchesInTheStackTraceAreShownUnchanged()
    {
        using var restorer = PinState();
        restorer.Set(
            () => InvolvedPatches.NameOfMod,
            v => InvolvedPatches.NameOfMod = v,
            _ => "author: lower-case mod"
        );

        var text = FailInAPatchedMethod().DisplayText;

        Expect.AreEqual(2, text.Split(["(author: lower-case mod)"], default).Length - 1, text);
    }

    private static bool ReplacingPrefix()
    {
        ThrowInPrefix();
        return false;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowInPrefix() => throw new InvalidOperationException("expected");

    [Test]
    public static void OnlyAModThatAlwaysReplacesAMethodInTheStackTraceIsCalledALikelierCause()
    {
        // In lower case, to check that it is shown unchanged.
        const string replacingId = "ilyvion.laboratory.tests.replacing";
        using var restorer = PinState();
        // Without mod names, patches are shown with their Harmony ids, which tell the two apart.
        restorer.Set(
            () => InvolvedPatches.NameOfMod,
            v => InvolvedPatches.NameOfMod = v,
            _ => null
        );
        Harmony harmony = new(replacingId);
        restorer.OnDispose(() => harmony.UnpatchAll(replacingId));
        _ = harmony.Patch(
            AccessTools.Method(typeof(FeaturesHealthTabTests), nameof(Throws))!,
            prefix: new HarmonyMethod(typeof(FeaturesHealthTabTests), nameof(ReplacingPrefix))
        );

        var lines = FailInAPatchedMethod().DisplayText.Split('\n');

        Expect.AreEqual(
            Translated(EventKeys + "ReplacingMods", "NAMES")
                .Replace("NAMES", replacingId, StringComparison.Ordinal),
            lines[^1]
        );
        // The mod with the other patch is only named as one that may be involved.
        var involved = Translated(EventKeys + "InvolvedMods", "NAMES").Split(["NAMES"], default);
        Expect.IsTrue(
            lines[^2].StartsWith(involved[0], StringComparison.Ordinal)
                && lines[^2].Contains(replacingId, StringComparison.Ordinal)
                && lines[^2].Contains(", ", StringComparison.Ordinal),
            lines[^2]
        );
    }

    [Test]
    public static void ModsWithMethodsOrPatchesInTheStackTraceAreNamed()
    {
        using var restorer = PinState();

        var problem = FailInAPatchedMethod();

        Expect.AreEqual(
            Translated(EventKeys + "Feature.FailedWithoutGuard", "Radar", 1, "expected")
                + "\n"
                + Translated(EventKeys + "ThrowingMods", Laboratory.Name)
                + "\n"
                + Translated(EventKeys + "InvolvedMods", Laboratory.Name),
            problem.DisplayText
        );
        var report = RunningHealthReport.Create(RunningModHealth.GetAll());
        Expect.IsTrue(
            report.Contains(
                $"  {Laboratory.Name}: {typeof(FeaturesHealthTabTests).FullName}.Throws()",
                StringComparison.Ordinal
            )
                && report.Contains($"  {Laboratory.Name} [", StringComparison.Ordinal)
                && report.Contains(
                    $"{typeof(FeaturesHealthTabTests).FullName}.Throws(): prefix",
                    StringComparison.Ordinal
                ),
            report
        );
    }
}
