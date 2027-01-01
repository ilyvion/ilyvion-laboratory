// CoroutineSnapshot.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory.Coroutines;

/// <summary>
/// The state an unfinished coroutine was in when
/// <see cref="MultiTickCoroutineManager.GetCoroutineSnapshots"/> was called. Doesn't change
/// afterwards.
/// </summary>
[SinceVersion(0, 34, 0)]
public sealed class CoroutineSnapshot
{
    /// <inheritdoc cref="CoroutineHandle.DebugHandle"/>
    [SinceVersion(0, 34, 0)]
    public string DebugHandle { get; }

    /// <summary>
    /// Whether the coroutine has run up to its first yield.
    /// </summary>
    [SinceVersion(0, 34, 0)]
    public bool IsStarted { get; }

    /// <inheritdoc cref="CoroutineHandle.IsPaused"/>
    [SinceVersion(0, 34, 0)]
    public bool IsPaused { get; }

    /// <summary>
    /// The type of the resume condition that the coroutine waits for, or <see langword="null"/> if
    /// it hasn't started or is running. For a condition with a timeout, this is the type of the
    /// condition that <see cref="ResumeConditionExtensions.WithTimeout"/> was called on.
    /// </summary>
    [SinceVersion(0, 34, 0)]
    public Type? ResumeConditionType { get; }

    /// <summary>
    /// The <see cref="CoroutineHandle.DebugHandle"/> of the coroutine that this one waits for with
    /// <see cref="ResumeWhenOtherCoroutineIsCompleted"/> or
    /// <see cref="ResumeWhenOtherCoroutineSucceeds"/>, or <see langword="null"/> if it doesn't. See
    /// <see cref="AwaitedDebugHandles"/> for the other resume conditions that wait for coroutines.
    /// </summary>
    [SinceVersion(0, 34, 0)]
    public string? AwaitedDebugHandle { get; }

    /// <summary>
    /// The <see cref="CoroutineHandle.DebugHandle"/>s of the unfinished coroutines that this one
    /// waits for with <see cref="ResumeWhenAll"/>, <see cref="ResumeWhenAny"/>,
    /// <see cref="ResumeWhenOtherCoroutineIsCompleted"/> or
    /// <see cref="ResumeWhenOtherCoroutineSucceeds"/>. Empty if it doesn't wait for any.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    public IReadOnlyList<string> AwaitedDebugHandles { get; }

    /// <summary>
    /// The class and name of the method given to the <see cref="ResumeWhenTrue"/> that the
    /// coroutine waits for, or of the method it is written in if it is a lambda.
    /// <see langword="null"/> if the coroutine doesn't wait for a <see cref="ResumeWhenTrue"/>.
    /// </summary>
    [SinceVersion(0, 34, 0)]
    public string? PredicateName { get; }

    /// <summary>
    /// The coroutine itself, whose state can have changed since.
    /// </summary>
    internal CoroutineHandle Handle { get; }

    /// <inheritdoc cref="CoroutineHandle.IsPausedItself"/>
    internal bool IsPausedItself { get; }

    /// <summary>
    /// The <see cref="CoroutineHandle.DebugHandle"/> of the coroutine's
    /// <see cref="CoroutineHandle.PausedAncestor"/>, or <see langword="null"/> if it has none.
    /// </summary>
    internal string? PausedAncestorDebugHandle { get; }

    /// <inheritdoc cref="CoroutineHandle.IsDelayedCall"/>
    internal bool IsDelayedCall { get; }

    /// <inheritdoc cref="CoroutineHandle.OwnerAssembly"/>
    internal Assembly OwnerAssembly { get; }

    /// <summary>
    /// How many game ticks have passed since the coroutine was started.
    /// </summary>
    internal int TicksAlive { get; }

    /// <summary>
    /// How long the coroutine runs on average each time it is resumed, in milliseconds, or
    /// <see langword="null"/> if it hasn't run while its scheduler had a
    /// <see cref="CoroutineScheduler.CostMeter"/>.
    /// </summary>
    internal double? AverageMilliseconds { get; }

    internal CoroutineSnapshot(CoroutineHandle handle, CoroutineScheduler scheduler)
    {
        Handle = handle;
        IsPausedItself = handle.IsPausedItself;
        PausedAncestorDebugHandle = handle.PausedAncestor?.DebugHandle;
        IsDelayedCall = handle.IsDelayedCall;
        OwnerAssembly = handle.OwnerAssembly;
        TicksAlive = scheduler.TickCount - handle.StartTick;
        AverageMilliseconds = scheduler.CostMeter?.GetAverageMilliseconds(handle);
        var resumeCondition = handle.CurrentResumeCondition;
        while (resumeCondition is ResumeWithTimeout { Condition: var condition })
        {
            resumeCondition = condition;
        }
        DebugHandle = handle.DebugHandle;
        IsStarted = handle.IsStarted;
        IsPaused = handle.IsPaused;
        ResumeConditionType = resumeCondition?.GetType();
        var coroutineCondition = resumeCondition as ICoroutineResumeCondition;
        AwaitedDebugHandle = coroutineCondition is null or ResumeWhenAll or ResumeWhenAny
            ? null
            : coroutineCondition.AwaitedCoroutines[0].DebugHandle;
        AwaitedDebugHandles = coroutineCondition is { IsWaiting: true }
            ?
            [
                .. coroutineCondition
                    .AwaitedCoroutines.Where(awaited => !awaited.IsCompleted)
                    .Select(awaited => awaited.DebugHandle),
            ]
            : [];
        PredicateName = resumeCondition is ResumeWhenTrue { PredicateMethod: var method }
            ? method.GetReadableName()
            : null;
    }
}
