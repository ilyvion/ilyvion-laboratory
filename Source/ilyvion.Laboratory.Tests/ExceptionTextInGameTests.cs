// ExceptionTextInGameTests.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

/// <summary>Tests the text of exceptions together with the Harmony mod, which changes it.</summary>
[TestFixture(TestType.MainMenu)]
internal sealed class ExceptionTextInGameTests
{
    private readonly List<string> _errors = [];

    private void LogError(string error) => _errors.Add(error);

    // Regression guard: on RimWorld 1.6 and earlier, neither the log nor the report had the stack
    // trace of an error once it had happened twice, since the Harmony mod writes each only once.
    [Test]
    public void TheLogAndTheReportHaveTheStackTraceOfAnErrorThatHappensAgain()
    {
        using var restorer = new StateRestorer();
        DiagnosticsRegistry registry = new();
        restorer.Set(
            () => DiagnosticsRegistry.Current,
            v => DiagnosticsRegistry.Current = v,
            registry
        );
        var guard = new FailureGuard("Sample", LogError);

        for (var count = 1; count <= 2; count++)
        {
            try
            {
                ThrowSampleFailure();
            }
            catch (InvalidOperationException e)
            {
                guard.Fail(e);
            }

            var report = registry.GetEvents().Single().ReportText;
            Expect.IsTrue(
                report.Contains(nameof(ThrowSampleFailure), StringComparison.Ordinal),
                $"The report after failure {count}: {report}"
            );
        }

        var error = _errors.Single();
        Expect.IsTrue(error.Contains(nameof(ThrowSampleFailure), StringComparison.Ordinal), error);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowSampleFailure() => throw new InvalidOperationException("expected");
}
