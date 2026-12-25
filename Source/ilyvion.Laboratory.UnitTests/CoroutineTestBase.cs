// CoroutineTestBase.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using Xunit.Sdk;

namespace ilyvion.Laboratory.UnitTests;

/// <summary>
/// Patterns that the warnings logged by a test of a <see cref="CoroutineTestBase"/> have to match.
/// Each pattern has to match at least one.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class WarningsExpectedAttribute(params string[] patterns) : BeforeAfterTestAttribute
{
    public string[] Patterns { get; } = patterns;

    public override void Before(MethodInfo methodUnderTest) =>
        CoroutineTestBase.ExpectedWarnings = Patterns;
}

/// <summary>
/// Patterns that the errors logged by a test of a <see cref="CoroutineTestBase"/> have to match.
/// Each pattern has to match at least one.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class ErrorsExpectedAttribute(params string[] patterns) : BeforeAfterTestAttribute
{
    public string[] Patterns { get; } = patterns;

    public override void Before(MethodInfo methodUnderTest) =>
        CoroutineTestBase.ExpectedErrors = Patterns;
}

/// <summary>
/// Stands in for the game: there is no current game outside <see cref="WithScheduler"/>, the game's
/// tick stays at 0, and a test fails if it logs other warnings or errors than the expected ones.
/// </summary>
public abstract class CoroutineTestBase : IDisposable
{
    // Set by the attributes, which xunit applies after it has constructed the test class.
    internal static string[] ExpectedWarnings { get; set; } = [];
    internal static string[] ExpectedErrors { get; set; } = [];

    protected List<string> LoggedWarnings { get; } = [];
    private readonly List<string> _loggedErrors = [];

    protected CoroutineTestBase()
    {
        ExpectedWarnings = [];
        ExpectedErrors = [];
        Logger.WarningOutput = LoggedWarnings.Add;
        Logger.ErrorOutput = _loggedErrors.Add;
        CoroutineScheduler.GetCurrentScheduler = () => null;
        CacheClock.CurrentTick = () => 0;
        CacheClock.CurrentGame = () => this;
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        Logger.ResetOutputs();
        CoroutineScheduler.ResetGetCurrentScheduler();
        CacheClock.ResetCurrentTick();
        CacheClock.ResetCurrentGame();

        AssertLogged(ExpectedWarnings, LoggedWarnings);
        AssertLogged(ExpectedErrors, _loggedErrors);
    }

    private static void AssertLogged(string[] patterns, List<string> messages)
    {
        Assert.All(
            messages,
            message => Assert.Contains(patterns, pattern => Regex.IsMatch(message, pattern))
        );
        Assert.All(
            patterns,
            pattern => Assert.Contains(messages, message => Regex.IsMatch(message, pattern))
        );
    }

    /// <summary>
    /// Makes a new scheduler the current game's while the action runs.
    /// </summary>
    private protected static void WithScheduler(Action<CoroutineScheduler> action)
    {
        var previous = CoroutineScheduler.GetCurrentScheduler;
        CoroutineScheduler scheduler = new();
        CoroutineScheduler.GetCurrentScheduler = () => scheduler;
        try
        {
            action(scheduler);
        }
        finally
        {
            CoroutineScheduler.GetCurrentScheduler = previous;
        }
    }
}
