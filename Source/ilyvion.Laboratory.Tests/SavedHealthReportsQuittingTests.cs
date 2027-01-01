// SavedHealthReportsQuittingTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;
using static ilyvion.Laboratory.Tests.SavedHealthReportsTests;

namespace ilyvion.Laboratory.Tests;

/// <summary>Tests for the health report that is saved when the game closes.</summary>
[TestFixture(TestType.MainMenu)]
internal sealed class SavedHealthReportsQuittingTests
{
    /// <summary>
    /// Makes a session the current one that has just saved a report with the problem
    /// 'Saved.Method', so that the next one would have to wait.
    /// </summary>
    private static string UseSessionThatHasJustSaved(StateRestorer restorer)
    {
        var folder = UseTempFolder(restorer);
        var session = Session(folder, _start);
        RecordProblem("Saved.Method");
        session.Update(0f);
        session.Update(HealthReportSchedule.Delay);
        Expect.AreEqual(1, ReportsIn(folder).Count, "Reports before quitting");
        SavedHealthReports.Current = session;
        return folder;
    }

    // Regression guard: a problem that came shortly before the game closed was in no report.
    [Test]
    public static void AProblemRightBeforeQuittingIsSaved()
    {
        using var restorer = PinState();
        var folder = UseSessionThatHasJustSaved(restorer);
        RecordProblem("Last.Method");

        GameLifecycleQuittingTests.SimulateQuitting();

        var saved = ReportsIn(folder).Single().Text;
        Expect.IsTrue(saved.Contains("patch Saved.Method", StringComparison.Ordinal), saved);
        Expect.IsTrue(saved.Contains("patch Last.Method", StringComparison.Ordinal), saved);
    }

    private static void RecordFailure(string message) =>
        DiagnosticsRegistry.Current.Record(
            new FeatureFailedEvent(
                "Radar",
                new InvalidOperationException(message),
                isTurnedOff: false,
                []
            )
        );

    // Regression guard: the report kept the first error and said that it happened once.
    [Test]
    public static void AKnownErrorThatHappenedAgainIsSavedWithItsCountWhenQuitting()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        var session = Session(folder, _start);
        SavedHealthReports.Current = session;
        RecordFailure("first error");
        session.Update(0f);
        session.Update(HealthReportSchedule.Delay);

        RecordFailure("second error");
        RecordFailure("third error");
        session.Update(HealthReportSchedule.KnownProblemInterval);
        var whileRunning = ReportsIn(folder).Single().Text;
        Expect.IsTrue(
            whileRunning.Contains("first error", StringComparison.Ordinal),
            $"Saved soon after the last report: {whileRunning}"
        );

        GameLifecycleQuittingTests.SimulateQuitting();

        var saved = ReportsIn(folder).Single().Text;
        Expect.IsTrue(saved.Contains("(3 times", StringComparison.Ordinal), saved);
        Expect.IsTrue(saved.Contains("third error", StringComparison.Ordinal), saved);
    }

    // Regression guard: after a crash, the report had the first error and said that it happened once.
    [Test]
    public static void AKnownErrorThatHappenedAgainIsSavedWithItsCountWithoutQuitting()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        var session = Session(folder, _start);
        RecordFailure("first error");
        session.Update(0f);
        session.Update(HealthReportSchedule.Delay);

        RecordFailure("second error");
        RecordFailure("third error");
        session.Update(HealthReportSchedule.Delay + HealthReportSchedule.KnownProblemInterval);

        var saved = ReportsIn(folder).Single().Text;
        Expect.IsTrue(saved.Contains("(3 times", StringComparison.Ordinal), saved);
        Expect.IsTrue(saved.Contains("third error", StringComparison.Ordinal), saved);
    }

    private static void FailWhenQuitting() =>
        throw new InvalidOperationException("Test failure while quitting");

    // Regression guard: the report was only saved while the game ran, so not after these callbacks.
    [Test]
    [ErrorsAllowed("Test failure while quitting")]
    public static void AFailedCallbackForQuittingIsSaved()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        SavedHealthReports.Current = Session(folder, _start);
        GameLifecycle.Quitting += FailWhenQuitting;
        restorer.OnDispose(() => GameLifecycle.Quitting -= FailWhenQuitting);

        GameLifecycleQuittingTests.SimulateQuitting();

        var saved = string.Join("\n", ReportsIn(folder).Select(report => report.Text));
        Expect.IsTrue(
            saved.Contains("Test failure while quitting", StringComparison.Ordinal),
            $"Saved: '{saved}'"
        );
    }

    [Test]
    public static void QuittingSavesNothingWithoutANewProblem()
    {
        using var restorer = PinState();
        var folder = UseSessionThatHasJustSaved(restorer);
        Directory.Delete(folder, recursive: true);

        GameLifecycleQuittingTests.SimulateQuitting();

        Expect.AreEqual(0, ReportsIn(folder).Count, "Reports");
    }

    // The player can close the window during a loading screen.
    [TestCase("defs")]
    [TestCase("long event")]
    public static void QuittingSavesNothingWhileTheGameIsLoading(string loading)
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        SavedHealthReports.Current = Session(folder, _start);
        RecordProblem("Some.Method");
        if (loading == "defs")
        {
            restorer.Set(() => PlayDataLoader.loadedInt, v => PlayDataLoader.loadedInt = v, false);
        }
        else
        {
            restorer.OnDispose(LongEventHandler.ClearQueuedEvents);
            LongEventHandler.QueueLongEvent(
                () => { },
                "Test",
                doAsynchronously: false,
                exceptionHandler: null
            );
        }

        GameLifecycleQuittingTests.SimulateQuitting();

        Expect.AreEqual(0, ReportsIn(folder).Count, "Reports");
    }

    [Test]
    [ErrorsAllowed(GuardName)]
    public static void AReportThatCannotBeSavedDoesNotKeepTheGameFromClosing()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        // A file where the folder should be.
        File.WriteAllText(folder, "");
        restorer.OnDispose(() => File.Delete(folder));
        SavedHealthReports.Current = Session(folder, _start);
        RecordProblem("Some.Method");

        // Fails the test if it throws.
        GameLifecycleQuittingTests.SimulateQuitting();

        Expect.AreEqual(
            1,
            DiagnosticsRegistry.Current.GetEvents().OfType<FeatureFailedEvent>().Count(),
            "Failures"
        );
    }
}
