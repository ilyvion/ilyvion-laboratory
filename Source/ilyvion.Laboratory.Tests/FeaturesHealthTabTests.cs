// FeaturesHealthTabTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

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
                $"{typeof(FeaturesHealthTabTests).FullName}.Throws (GameLoaded)",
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
            _ => "lower-case mod"
        );

        var text = FailInAPatchedMethod().DisplayText;

        Expect.IsTrue(text.Contains("lower-case mod", StringComparison.Ordinal), text);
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
