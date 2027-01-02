// FailureGuardTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class FailureGuardTests : IDisposable
{
    private readonly DiagnosticsRegistry _original = DiagnosticsRegistry.Current;
    private readonly DiagnosticsRegistry _registry = new();
    private readonly List<string> _errors = [];

    public FailureGuardTests()
    {
        DiagnosticsRegistry.Current = _registry;
        // The default needs the game.
        InvolvedPatches.NameOfMod = _ => null;
    }

    public void Dispose()
    {
        DiagnosticsRegistry.Current = _original;
        InvolvedPatches.ResetNameOfMod();
    }

    // Stands in for a mod's, whose assembly the failures belong to.
    private void LogError(string error) => _errors.Add(error);

    private FailureGuard Guard(int maxFailures = 3) => new("Radar", LogError, maxFailures);

    private static InvalidOperationException Expected(string message = "expected") => new(message);

    private FeatureFailedEvent Recorded() =>
        Assert.IsType<FeatureFailedEvent>(Assert.Single(_registry.GetEvents()));

    [Fact]
    public void AFeatureRunsUntilItHasFailedTooOften()
    {
        var guard = Guard();
        List<bool> shouldRun = [guard.ShouldRun];

        for (var i = 0; i < 4; i++)
        {
            guard.Fail(Expected());
            shouldRun.Add(guard.ShouldRun);
        }

        Assert.Equal([true, true, true, false, false], shouldRun);
    }

    [Fact]
    public void OnlyTheFirstFailureAndTurningTheFeatureOffAreLogged()
    {
        var guard = Guard();
        guard.Fail(Expected("first"));
        guard.Fail(Expected("second"));

        Assert.Contains("first", Assert.Single(_errors), StringComparison.Ordinal);

        guard.Fail(Expected("third"));
        guard.Fail(Expected("fourth"));

        Assert.Equal(2, _errors.Count);
        Assert.StartsWith("Radar is turned off", _errors[1], StringComparison.Ordinal);
    }

    [Fact]
    public void AGuardThatAllowsNoSecondFailureStillLogsTheException()
    {
        var guard = Guard(maxFailures: 1);

        guard.Fail(Expected());

        Assert.False(guard.ShouldRun);
        Assert.Equal(2, _errors.Count);
        Assert.Contains("expected", _errors[0], StringComparison.Ordinal);
    }

    [Fact]
    public void AModIsBrokenWhileTheFeatureFailsAndIncompleteOnceItIsOff()
    {
        var guard = Guard();
        guard.Fail(Expected("first"));
        guard.Fail(Expected("second"));

        Assert.Equal(HealthStatus.Broken, Recorded().Status);
        Assert.Equal(typeof(FailureGuardTests).Assembly, Assert.Single(Recorded().Sources));
        Assert.StartsWith(
            "Radar failed (2 times, this is the latest):\nSystem.InvalidOperationException: second",
            Recorded().ReportText,
            StringComparison.Ordinal
        );

        guard.Fail(Expected("third"));

        Assert.Equal(HealthStatus.Degraded, Recorded().Status);
        Assert.StartsWith(
            "Radar is turned off until the game is restarted, because it failed "
                + "(3 times, this is the latest):\nSystem.InvalidOperationException: third",
            Recorded().ReportText,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void AFeatureThatIsOffIsNotHiddenByAnotherGuardWithTheSameName()
    {
        Guard(maxFailures: 1).Fail(Expected());
        Guard().Fail(Expected());

        Assert.Equal(HealthStatus.Degraded, Recorded().Status);
        Assert.Equal(2, Recorded().Count);
    }

    // Regression guard: on RimWorld 1.6 and earlier, the log only had a reference to the stack trace,
    // since the health report had asked for it first, and a second failure took it from the report.
    [Fact]
    public void TheLogAndTheReportBothHaveAStackTraceThatHarmonyOnlyGivesOnce()
    {
        HarmonyTraceException.ForgetTraces();
        const string Frame = "at Radar.Draw ()";
        var guard = Guard();

        guard.Fail(new HarmonyTraceException("first", Frame));

        Assert.Contains(Frame, Assert.Single(_errors), StringComparison.Ordinal);
        Assert.Contains(Frame, Recorded().ReportText, StringComparison.Ordinal);

        guard.Fail(new HarmonyTraceException("second", Frame));

        Assert.Contains("second", Recorded().ReportText, StringComparison.Ordinal);
        Assert.Contains(Frame, Recorded().ReportText, StringComparison.Ordinal);
    }

    [Fact]
    public void InvalidArgumentsAreRejected()
    {
        _ = Assert.Throws<ArgumentNullException>(() => new FailureGuard(null!, _errors.Add));
        _ = Assert.Throws<ArgumentNullException>(() => new FailureGuard("Radar", null!));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => Guard(maxFailures: 0));
        _ = Assert.Throws<ArgumentNullException>(() => Guard().Fail(null!));
    }
}
