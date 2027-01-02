// FailureGuard.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Turns a feature of a mod off once it has failed a number of times, so that an error in something
/// that runs every tick or frame, such as a patch or a callback, doesn't happen forever. The mod
/// health window shows the failures, and whether the feature is off.
/// </summary>
/// <remarks>
/// Keep the guard in a static field: it is what remembers that the feature is off. Check
/// <see cref="ShouldRun"/> before running the feature, and pass what it throws to
/// <see cref="Fail"/>:
/// <code>
/// private static readonly FailureGuard Guard = new("Radar overlay", MyMod.Instance.LogError);
///
/// private static void Postfix()
/// {
///     if (!Guard.ShouldRun)
///     {
///         return;
///     }
///     try
///     {
///         DrawRadar();
///     }
///     catch (Exception e)
///     {
///         Guard.Fail(e);
///     }
/// }
/// </code>
/// The guard's own state can be used from any thread. <see cref="Fail"/> also logs, on the thread it
/// is called on, which is only as safe as the <c>logError</c> that the guard was given. The game's
/// own <see cref="Log"/> has a lock, except on RimWorld 1.3, where two threads must not log at the
/// same time.
/// </remarks>
[SinceVersion(0, 37, 0)]
public sealed class FailureGuard
{
    private readonly Action<string> _logError;
    private readonly Assembly[] _sources;
    private int _failureCount;

    /// <param name="name">
    /// What the feature is called in the log and the mod health window. The failures of all guards
    /// of a mod with the same name are shown together.
    /// </param>
    /// <param name="logError">
    /// Where to log errors, e.g. the mod's <c>LogError</c>. The mod that it belongs to is the one
    /// the failures are shown for.
    /// </param>
    /// <param name="maxFailures">How many failures turn the feature off.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="name"/> or <paramref name="logError"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="maxFailures"/> is less than 1.
    /// </exception>
    [SinceVersion(0, 37, 0)]
    public FailureGuard(string name, Action<string> logError, int maxFailures = 3)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(logError);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxFailures, 1);

        Name = name;
        MaxFailures = maxFailures;
        _logError = logError;
        _sources = [.. DiagnosticEvent.SourcesOf(logError)];
    }

    /// <summary>What the feature is called in the log and the mod health window.</summary>
    [SinceVersion(0, 37, 0)]
    public string Name { get; }

    /// <summary>How many failures turn the feature off.</summary>
    [SinceVersion(0, 37, 0)]
    public int MaxFailures { get; }

    /// <summary>
    /// Whether the feature is on. It is <see langword="false"/> from the failure that reaches
    /// <see cref="MaxFailures"/> until the game is restarted.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public bool ShouldRun => Volatile.Read(ref _failureCount) < MaxFailures;

    /// <summary>
    /// Counts a failure of the feature. Logs the exception of the first one, and that the feature is
    /// turned off when this is the one that does so.
    /// </summary>
    /// <param name="exception">What the feature threw.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="exception"/> is <see langword="null"/>.
    /// </exception>
    [SinceVersion(0, 37, 0)]
    public void Fail(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var count = Interlocked.Increment(ref _failureCount);
        DiagnosticsRegistry.Current.Record(
            new FeatureFailedEvent(
                Name,
                exception,
                isTurnedOff: count >= MaxFailures,
                _sources,
                hasGuard: true
            )
        );
        if (count == 1)
        {
            _logError(
                $"{Name} failed. Further errors in it are not logged:\n{ExceptionText.ForLog(exception)}"
            );
        }
        if (count == MaxFailures)
        {
            _logError(
                $"{Name} is turned off until the game is restarted, because of errors in it "
                    + $"(count: {count}). The mod's other features are not affected."
            );
        }
    }
}
