// RepeatedFailureEvent.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// An exception in something that a mod does while the game runs, which can happen many times. The
/// <see cref="DiagnosticsRegistry"/> counts the times and keeps the latest exception, as text so that
/// it doesn't keep any of the game's objects alive.
/// </summary>
/// <param name="subject"><inheritdoc cref="DiagnosticEvent" path="/param[@name='subject']"/></param>
/// <param name="exception">What was thrown.</param>
/// <param name="sources"><inheritdoc cref="DiagnosticEvent" path="/param[@name='sources']"/></param>
/// <param name="code"><inheritdoc cref="DiagnosticEvent" path="/param[@name='code']"/></param>
internal abstract class RepeatedFailureEvent(
    string subject,
    Exception exception,
    IEnumerable<Assembly> sources,
    MemberInfo? code = null
) : DiagnosticEvent(subject, sources, code)
{
    private readonly string _exceptionText = ExceptionText.Of(exception);
    private readonly string _messages = PatchAllFailedEvent.MessagesOf(exception);
    private readonly InvolvedPatches _involvedPatches = new(exception);

    /// <summary>How many times it has failed since the game was started.</summary>
    internal int Count { get; private set; } = 1;

    /// <summary>
    /// The place of the latest failure among all that were recorded. Set by the registry.
    /// </summary>
    internal long RecordingNumber { get; set; }

    /// <summary>What failed, in English, as the start of a sentence that ends with how often.</summary>
    protected abstract string ReportIntroduction { get; }

    /// <summary>
    /// What failed, how often and why, translated.
    /// </summary>
    /// <param name="name">The name of what failed, to pass to the translation.</param>
    /// <param name="messages">The messages of the latest exception, to pass to it.</param>
    /// <returns>The translation with <paramref name="name"/> and <paramref name="messages"/>.</returns>
    protected abstract string GetDisplayDescription(string name, string messages);

    /// <summary>The name of what failed, without its <see cref="DiagnosticEvent.Number"/>.</summary>
    protected abstract string Name { get; }

    internal sealed override string ReportText =>
        _involvedPatches.AddToReportText(
            Count == 1
                ? $"{ReportIntroduction}:\n{_exceptionText}"
                : $"{ReportIntroduction} ({Count} times, this is the latest):\n{_exceptionText}",
            Sources
        );

    internal sealed override string DisplayText
    {
        get
        {
            VerbatimDetails details = new();
            var description = details.InsertInto(
                GetDisplayDescription(details.Add(Numbered(Name)), details.Add(_messages))
            );
            return _involvedPatches.AddToDisplayText(description, Sources);
        }
    }

    internal override void Continue(DiagnosticEvent earlier) =>
        Count += ((RepeatedFailureEvent)earlier).Count;
}

/// <summary>The part of a coroutine that threw an exception.</summary>
internal enum CoroutinePart
{
    /// <summary>The code of the coroutine itself.</summary>
    Body,

    /// <summary>What the coroutine was waiting for.</summary>
    ResumeCondition,

    /// <summary>The callback for when the coroutine has ended.</summary>
    FinishedCallback,

    /// <summary>The callback for when the coroutine has failed.</summary>
    FailedCallback,

    /// <summary>
    /// The <see langword="finally"/> blocks of the coroutine, run because it ended early.
    /// </summary>
    Cleanup,
}

/// <summary>
/// A coroutine that failed, or whose callback or <see langword="finally"/> block threw an exception.
/// </summary>
/// <param name="name">The coroutine's <see cref="Coroutines.CoroutineHandle.Name"/>.</param>
/// <param name="part">What threw the exception.</param>
/// <param name="exception">What was thrown.</param>
/// <param name="sources"><inheritdoc cref="DiagnosticEvent" path="/param[@name='sources']"/></param>
/// <param name="code"><inheritdoc cref="DiagnosticEvent" path="/param[@name='code']"/></param>
internal sealed class CoroutineFailedEvent(
    CodeName name,
    CoroutinePart part,
    Exception exception,
    IEnumerable<Assembly> sources,
    MemberInfo? code = null
) : RepeatedFailureEvent($"{part} of {name.ForAllTypes}", exception, sources, code)
{
    internal override HealthStatus Status => HealthStatus.Broken;

    protected override string ReportIntroduction =>
        part switch
        {
            CoroutinePart.Body => $"Coroutine {Numbered(name.WithTypes)} failed",
            CoroutinePart.ResumeCondition =>
                $"The resume condition of coroutine {Numbered(name.WithTypes)} failed",
            CoroutinePart.FinishedCallback =>
                $"The finished callback of coroutine {Numbered(name.WithTypes)} failed",
            CoroutinePart.FailedCallback =>
                $"The failed callback of coroutine {Numbered(name.WithTypes)} failed",
            CoroutinePart.Cleanup => $"Disposing coroutine {Numbered(name.WithTypes)} failed",
            _ => throw new InvalidOperationException($"Unknown part {part}"),
        };

    protected override string Name => name.WithTypes;

    protected override string GetDisplayDescription(string name, string messages) =>
        LanguageData.Diagnostics.CoroutineFailed(part, name, Count, messages);
}

/// <summary>What failed of a call that is made once after a delay.</summary>
internal enum DelayedCallFailure
{
    /// <summary>The callback itself.</summary>
    Failed,

    /// <summary>The callback for when the call has failed.</summary>
    FailedCallback,
}

/// <summary>
/// A callback for <see cref="Coroutines.TickCallbacks.RunAfter"/> that failed, or whose failed
/// callback did.
/// </summary>
/// <param name="name">The readable name of the callback.</param>
/// <param name="failure">What failed.</param>
/// <param name="exception">What was thrown.</param>
/// <param name="sources"><inheritdoc cref="DiagnosticEvent" path="/param[@name='sources']"/></param>
/// <param name="code"><inheritdoc cref="DiagnosticEvent" path="/param[@name='code']"/></param>
internal sealed class DelayedCallFailedEvent(
    CodeName name,
    DelayedCallFailure failure,
    Exception exception,
    IEnumerable<Assembly> sources,
    MemberInfo? code = null
) : RepeatedFailureEvent($"{failure} of {name.ForAllTypes}", exception, sources, code)
{
    internal override HealthStatus Status => HealthStatus.Broken;

    protected override string ReportIntroduction =>
        failure switch
        {
            DelayedCallFailure.Failed => $"A delayed call of {Numbered(name.WithTypes)} failed",
            DelayedCallFailure.FailedCallback =>
                $"The failed callback of {Numbered(name.WithTypes)} failed",
            _ => throw new InvalidOperationException($"Unknown failure {failure}"),
        };

    protected override string Name => name.WithTypes;

    protected override string GetDisplayDescription(string name, string messages) =>
        LanguageData.Diagnostics.DelayedCallFailed(failure, name, Count, messages);
}

/// <summary>What happened to a callback that is called again and again.</summary>
internal enum RecurringCallbackFailure
{
    /// <summary>It threw an exception, and is still called.</summary>
    Failed,

    /// <summary>It threw an exception, and is no longer called because of that.</summary>
    Stopped,

    /// <summary>The callback that decides whether to go on after a failure threw an exception.</summary>
    FailedCallback,
}

/// <summary>
/// A callback for <see cref="Coroutines.TickCallbacks.RunEvery"/> that failed, or whose failed
/// callback did. Callbacks with the same method, such as one for each thing of a kind, share an event,
/// which says that calls were stopped once that is so for any.
/// </summary>
/// <param name="name">The readable name of the callback.</param>
/// <param name="failure">What happened.</param>
/// <param name="exception">What was thrown.</param>
/// <param name="sources"><inheritdoc cref="DiagnosticEvent" path="/param[@name='sources']"/></param>
/// <param name="code"><inheritdoc cref="DiagnosticEvent" path="/param[@name='code']"/></param>
internal sealed class RecurringCallbackFailedEvent(
    CodeName name,
    RecurringCallbackFailure failure,
    Exception exception,
    IEnumerable<Assembly> sources,
    MemberInfo? code = null
)
    : RepeatedFailureEvent(
        failure == RecurringCallbackFailure.FailedCallback
            ? $"failed callback of {name.ForAllTypes}"
            : name.ForAllTypes,
        exception,
        sources,
        code
    )
{
    private RecurringCallbackFailure _failure = failure;

    internal override HealthStatus Status => HealthStatus.Broken;

    protected override string ReportIntroduction =>
        _failure switch
        {
            RecurringCallbackFailure.Failed =>
                $"A regular call of {Numbered(name.WithTypes)} failed",
            RecurringCallbackFailure.Stopped =>
                $"The regular calls of {Numbered(name.WithTypes)} were stopped, because it failed",
            RecurringCallbackFailure.FailedCallback =>
                $"The failed callback of {Numbered(name.WithTypes)} failed",
            _ => throw new InvalidOperationException($"Unknown failure {_failure}"),
        };

    protected override string Name => name.WithTypes;

    protected override string GetDisplayDescription(string name, string messages) =>
        LanguageData.Diagnostics.RecurringCallbackFailed(_failure, name, Count, messages);

    internal override void Continue(DiagnosticEvent earlier)
    {
        base.Continue(earlier);
        if (((RecurringCallbackFailedEvent)earlier)._failure == RecurringCallbackFailure.Stopped)
        {
            _failure = RecurringCallbackFailure.Stopped;
        }
    }
}

/// <summary>
/// A feature of a mod that failed, or was turned off by its <see cref="FailureGuard"/> because it
/// did so too often. Also a callback for <see cref="GameLifecycle"/>, an action of a
/// <see cref="Debouncer"/> or the <see cref="MainThreadDispatcher"/>, or the merging of
/// <see cref="IMergeableDefEntry"/>s of a class that failed.
/// </summary>
/// <param name="name">
/// The guard's <see cref="FailureGuard.Name"/>, or the name of what failed.
/// </param>
/// <param name="exception">What was thrown.</param>
/// <param name="isTurnedOff">Whether the feature is off after this failure.</param>
/// <param name="sources"><inheritdoc cref="DiagnosticEvent" path="/param[@name='sources']"/></param>
/// <param name="code"><inheritdoc cref="DiagnosticEvent" path="/param[@name='code']"/></param>
/// <param name="hasGuard">
/// Whether a <see cref="FailureGuard"/> turns the feature off if it fails too often.
/// </param>
internal sealed class FeatureFailedEvent(
    CodeName name,
    Exception exception,
    bool isTurnedOff,
    IEnumerable<Assembly> sources,
    bool hasGuard = false,
    MemberInfo? code = null
) : RepeatedFailureEvent(name.ForAllTypes, exception, sources, code)
{
    private bool _isTurnedOff = isTurnedOff;

    // A feature that is off causes no more errors; the mod just lacks it.
    internal override HealthStatus Status =>
        _isTurnedOff ? HealthStatus.Degraded : HealthStatus.Broken;

    protected override string ReportIntroduction =>
        _isTurnedOff
            ? $"{Numbered(name.WithTypes)} is turned off until the game is restarted, because it failed"
            : $"{Numbered(name.WithTypes)} failed";

    protected override string Name => name.WithTypes;

    protected override string GetDisplayDescription(string name, string messages) =>
        _isTurnedOff ? LanguageData.Diagnostics.Feature.TurnedOff(name, Count, messages)
        : hasGuard ? LanguageData.Diagnostics.Feature.Failed(name, Count, messages)
        : LanguageData.Diagnostics.Feature.FailedWithoutGuard(name, Count, messages);

    // Another guard with the same name can still be on.
    internal override void Continue(DiagnosticEvent earlier)
    {
        base.Continue(earlier);
        _isTurnedOff |= ((FeatureFailedEvent)earlier)._isTurnedOff;
    }
}

/// <summary>A cache whose updates can fail.</summary>
internal interface IFailableCache
{
    /// <summary>Whether the latest update failed, so that the cache has an old value.</summary>
    bool IsFailed { get; }
}

/// <summary>
/// Updates of a <see cref="MultiTickCachedValue{T}"/> that failed. Values with the same updater, such
/// as one for each map, share an event.
/// </summary>
/// <param name="cache">The cache that kept its previous value.</param>
/// <param name="updaterName">The name of the method that updates it.</param>
/// <param name="exception">Why the update failed.</param>
/// <param name="sources"><inheritdoc cref="DiagnosticEvent" path="/param[@name='sources']"/></param>
/// <param name="code"><inheritdoc cref="DiagnosticEvent" path="/param[@name='code']"/></param>
internal sealed class CacheUpdateFailedEvent(
    IFailableCache cache,
    CodeName updaterName,
    Exception exception,
    IEnumerable<Assembly> sources,
    MemberInfo? code = null
) : RepeatedFailureEvent($"update {updaterName.ForAllTypes}", exception, sources, code)
{
    // Weak, so that a cache that its mod has dropped goes away and no longer counts as failing.
    private readonly List<System.WeakReference<IFailableCache>> _caches = [new(cache)];

    /// <summary>
    /// Whether the latest update of any of the caches failed. It is <see langword="false"/> again
    /// once they have all been updated.
    /// </summary>
    internal bool IsFailing =>
        _caches.Exists(reference => reference.TryGetTarget(out var target) && target.IsFailed);

    internal override HealthStatus Status =>
        IsFailing ? HealthStatus.Degraded : HealthStatus.Healthy;

    protected override string ReportIntroduction =>
        IsFailing
            ? $"Updating the value from {Numbered(updaterName.WithTypes)} fails, its previous value is kept"
            : $"Updating the value from {Numbered(updaterName.WithTypes)} failed, but no longer does";

    protected override string Name => updaterName.WithTypes;

    protected override string GetDisplayDescription(string name, string messages) =>
        IsFailing
            ? LanguageData.Diagnostics.CacheUpdate.Failing(name, Count, messages)
            : LanguageData.Diagnostics.CacheUpdate.Recovered(name, Count, messages);

    internal override void Continue(DiagnosticEvent earlier)
    {
        base.Continue(earlier);
        // Using the constructor's parameter here would keep the cache alive.
        _ = _caches[0].TryGetTarget(out var own);
        _caches.AddRange(
            ((CacheUpdateFailedEvent)earlier)._caches.Where(reference =>
                reference.TryGetTarget(out var target)
                && target.IsFailed
                && !ReferenceEquals(target, own)
            )
        );
    }
}
