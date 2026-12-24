using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;

namespace ilyvion.Laboratory.Coroutines;

// This stuff is loosely based on Unity's Coroutines, but adapted to work on a
// tick-by-tick basis instead of a frame-by-frame basis.

/// <summary>
/// GameComponent responsible for orchestrating the execution of multi-tick coroutines. The main
/// purpose of these coroutines is to spread a heavy task across multiple ticks to reduce the
/// performance cost of the task.
/// </summary>
/// <remarks>
/// It's important to keep in mind that coroutine state is not saved across games, so if the
/// task cannot be interrupted safely, you must either have your own mechanism for safe resumption
/// upon a game load, or find another mechanism for executing your task.
/// <para>
/// When the player leaves the game, its coroutines are cancelled, which runs the
/// <see langword="finally"/> blocks of suspended ones, including paused ones. Coroutines started after that, while the game
/// is being left, never run, and their handles are already cancelled when they are returned.
/// </para>
/// <para>
/// Coroutines make no progress while the game is paused, unless they are started with
/// <see cref="StartCoroutine(IEnumerable{IResumeCondition}, bool, Action, Action{Exception}, string)"/>.
/// </para>
/// </remarks>
#pragma warning disable CS9113 // Parameter is unread.
[SinceVersion(0, 6, 0)]
[method: SinceVersion(0, 6, 0)]
public class MultiTickCoroutineManager(Game _) : GameComponent
#pragma warning restore CS9113 // Parameter is unread.
{
    private readonly List<CoroutineHandle> _coroutines = [];

    // Whether the player is leaving this manager's game.
    private bool _isLeavingGame;

    public override void GameComponentTick()
    {
        // Consumers check for failures through the handle or failed callback of each coroutine.
        List<Exception>? exceptions = null;
        RunSingleTick(_coroutines, isGamePaused: false, ref exceptions);
    }

    // The real time between steps while the game is paused, matching ticks at normal speed.
    internal const float PausedStepInterval = 1f / GenTicks.TicksPerRealSecond;

    // Real time that has passed since the last step taken while the game is paused.
    private float _pausedTime;

    public override void GameComponentUpdate() =>
        Update(Find.TickManager is { Paused: true }, Time.unscaledDeltaTime);

    /// <summary>
    /// Runs the coroutines that also run while the game is paused, if it is and it is time to.
    /// </summary>
    /// <param name="isGamePaused">Whether the game is paused.</param>
    /// <param name="elapsedTime">The real time since the last call, in seconds.</param>
    internal void Update(bool isGamePaused, float elapsedTime)
    {
        if (!isGamePaused || !_coroutines.Exists(handle => handle.RunsWhileGamePaused))
        {
            _pausedTime = 0f;
            return;
        }

        // Carrying over some time keeps uneven frame times from lowering the rate, and the limit
        // keeps a long frame from being followed by a burst of steps.
        _pausedTime = Mathf.Min(_pausedTime + elapsedTime, 2f * PausedStepInterval);
        if (_pausedTime < PausedStepInterval)
        {
            return;
        }
        _pausedTime -= PausedStepInterval;

        List<Exception>? exceptions = null;
        RunSingleTick(_coroutines, isGamePaused: true, ref exceptions);
    }

    /// <summary>
    /// Cancels every coroutine of the current game, if there is one, and keeps new ones from being
    /// started in it. Must be called while the game's maps and world are still intact. Does nothing
    /// outside the main thread, since <see langword="finally"/> blocks must not run there.
    /// </summary>
    internal static void Notify_LeavingCurrentGame()
    {
        if (UnityData.IsInMainThread)
        {
            Current.Game?.GetComponent<MultiTickCoroutineManager>()?.CancelAllAndRefuseNew();
        }
    }

    private void CancelAllAndRefuseNew()
    {
        if (_isLeavingGame)
        {
            return;
        }
        _isLeavingGame = true;

        // This can be called by a coroutine, while RunSingleTick is processing the list, so the
        // cancelled coroutines have to stay in it.
        foreach (var handle in _coroutines)
        {
            handle.Cancel();
        }
    }

    /// <summary>
    /// Gets the state of each unfinished coroutine of the current game, in the order they were
    /// started. Empty when there is no game.
    /// </summary>
    /// <remarks>
    /// Coroutines run by
    /// <see cref="RunCoroutineImmediatelyToCompletion(IEnumerable{IResumeCondition}, out List{Exception})"/>,
    /// and the ones they start, aren't included.
    /// </remarks>
    [SinceVersion(0, 34, 0)]
    public static IReadOnlyList<CoroutineSnapshot> GetCoroutineSnapshots()
    {
        List<CoroutineSnapshot> snapshots = [];
        if (Current.Game?.GetComponent<MultiTickCoroutineManager>() is { } manager)
        {
            foreach (var handle in manager._coroutines)
            {
                if (!handle.IsCompleted)
                {
                    snapshots.Add(new(handle));
                }
            }
        }
        return snapshots;
    }

    private static readonly ConcurrentDictionary<Type, string> sourceNames = new();

    /// <summary>
    /// Gets a readable name for where coroutines of the given type come from: 'Class.Method' for
    /// the type the compiler generates for an iterator method or local function, and the type's own
    /// name for others.
    /// </summary>
    private static string GetSourceName(Type coroutineType) =>
        GetWrittenName(coroutineType.Name) is { } name
            ? QualifyWithWrittenType(name, coroutineType.DeclaringType)
            : coroutineType.Name;

    /// <summary>
    /// Gets a readable name for a method, as 'Class.Method'. A lambda gets the name of the method
    /// it is written in.
    /// </summary>
    internal static string GetSourceName(MethodInfo method) =>
        QualifyWithWrittenType(GetWrittenName(method.Name) ?? method.Name, method.DeclaringType);

    /// <summary>
    /// Gets the name of the method or local function that the compiler generated the given name
    /// from, or <see langword="null"/> if it isn't such a name.
    /// </summary>
    private static string? GetWrittenName(string name)
    {
        // Iterator types are named like '<Method>d__1' or '<<Method>g__LocalFunction|1_0>d', lambdas
        // like '<Method>b__1_0', and local functions like '<Method>g__LocalFunction|1_0'.
        var end = name.LastIndexOf('>');
        if (name[0] != '<' || end <= 1)
        {
            return null;
        }

        const string LocalFunctionMarker = ">g__";
        var marker = name.IndexOf(LocalFunctionMarker, StringComparison.Ordinal);
        return marker >= 0
            ? name[(marker + LocalFunctionMarker.Length)..].Split('|')[0]
            : name[1..end];
    }

    private static string QualifyWithWrittenType(string name, Type? declaringType)
    {
        // Closure classes and iterator types are generated, and nested in the written class.
        while (declaringType is { DeclaringType: not null } && declaringType.Name[0] == '<')
        {
            declaringType = declaringType.DeclaringType;
        }
        return declaringType == null ? name : $"{declaringType.Name}.{name}";
    }

    private static CoroutineHandle? currentlyRunningCoroutine;

    // The list new coroutines started via StartCoroutine() while a coroutine is being resumed
    // should be added to. This is the home list of the coroutine being resumed (the manager's own
    // per-game list, or the local list used by RunCoroutineImmediatelyToCompletion), so a coroutine
    // started as a child of one being force-completed gets force-completed too, instead of being
    // scheduled onto the normal per-tick list where it would never run while the
    // immediate-completion loop spins.
    private static List<CoroutineHandle>? currentCoroutineList;

    private static void RunSingleTick(
        List<CoroutineHandle> coroutines,
        bool isGamePaused,
        ref List<Exception>? exceptions
    )
    {
        // Bail early when there's nothing to do
        var coroutineCount = coroutines.Count;
        if (coroutineCount == 0)
        {
            return;
        }

        // Attempt avoiding unnecessary GC allocations by using stackalloc if the
        // coroutine count is reasonable.
        var finishedCoroutines =
            coroutineCount < 256 ? stackalloc bool[coroutineCount] : new bool[coroutineCount];

        Logger.LogDebug($"Running {coroutineCount} coroutines", "Coroutines");

        var previousCoroutineList = currentCoroutineList;
        currentCoroutineList = coroutines;
        var anyFinished = false;
        try
        {
            RunCoroutines(
                coroutines,
                0,
                coroutineCount,
                isGamePaused,
                finishedCoroutines,
                ref anyFinished,
                ref exceptions
            );

            List<bool>? additionallyFinishedCoroutines =
                coroutines.Count > coroutineCount ? [] : null;
            var additionalCoroutinesStartIndex = 0;
            while (coroutines.Count > coroutineCount)
            {
                // New coroutines were added by the coroutines that were ran. These should also be run
                // in this same tick.
                var newCoroutineCount = coroutines.Count - coroutineCount;
                Logger.LogDebug($"Running additional {newCoroutineCount} coroutines", "Coroutines");

                additionallyFinishedCoroutines!.AddRange(
                    Enumerable.Repeat(false, newCoroutineCount)
                );
#if v1_7_OR_GREATER
                // List<T>'s private fields aren't in the .NET reference assemblies.
                var additionallyFinishedCoroutinesSpan =
                    System.Runtime.InteropServices.CollectionsMarshal.AsSpan(
                        additionallyFinishedCoroutines
                    );
#else
                Span<bool> additionallyFinishedCoroutinesSpan =
                    additionallyFinishedCoroutines._items;
#endif
                additionallyFinishedCoroutinesSpan = additionallyFinishedCoroutinesSpan.Slice(
                    additionalCoroutinesStartIndex,
                    newCoroutineCount
                );

                RunCoroutines(
                    coroutines,
                    coroutineCount,
                    coroutines.Count,
                    isGamePaused,
                    additionallyFinishedCoroutinesSpan,
                    ref anyFinished,
                    ref exceptions
                );

                additionalCoroutinesStartIndex += newCoroutineCount;
                coroutineCount += newCoroutineCount;
            }

            if (anyFinished)
            {
                additionalCoroutinesStartIndex = finishedCoroutines.Length;
                for (var i = finishedCoroutines.Length - 1; i >= 0; i--)
                {
                    if (finishedCoroutines[i])
                    {
                        Logger.LogDebug(
                            $"Removing coroutine {coroutines[i].DebugHandle} "
                                + "as it reported being finished",
                            "Coroutines"
                        );
                        coroutines.RemoveAt(i);
                        additionalCoroutinesStartIndex--;
                    }
                }

                if (additionallyFinishedCoroutines != null)
                {
                    for (var i = additionallyFinishedCoroutines.Count - 1; i >= 0; i--)
                    {
                        if (additionallyFinishedCoroutines[i])
                        {
                            var coroutineIndex = additionalCoroutinesStartIndex + i;

                            Logger.LogDebug(
                                $"Removing coroutine {coroutines[coroutineIndex].DebugHandle} "
                                    + "as it reported being finished",
                                "Coroutines"
                            );
                            coroutines.RemoveAt(coroutineIndex);
                        }
                    }
                }
            }
        }
        finally
        {
            currentCoroutineList = previousCoroutineList;
        }

        static void RunCoroutines(
            List<CoroutineHandle> coroutines,
            int start,
            int end,
            bool isGamePaused,
            Span<bool> finishedCoroutines,
            ref bool anyFinished,
            ref List<Exception>? exceptions
        )
        {
            for (var i = start; i < end; i++)
            {
                var coroutine = coroutines[i];

                Logger.LogDebug(
                    $"Checking if we should run coroutine {coroutine.DebugHandle}...",
                    "Coroutines"
                );
                if (coroutine.ShouldRun(isGamePaused, out var resumeConditionException))
                {
                    Logger.LogDebug("...YES! Resuming!", "Coroutines");
                    // Resuming can run other coroutines (nested immediate completion).
                    var previouslyRunningCoroutine = currentlyRunningCoroutine;
                    currentlyRunningCoroutine = coroutine;
                    currentCoroutineList = coroutine.HomeList;
                    try
                    {
                        if (resumeConditionException == null)
                        {
                            coroutine.Resume(ref exceptions);
                        }
                        else
                        {
                            coroutine.FailResumeCondition(resumeConditionException, ref exceptions);
                        }
                    }
                    finally
                    {
                        currentlyRunningCoroutine = previouslyRunningCoroutine;
                        currentCoroutineList = coroutines;
                    }
                }
                else
                {
                    Logger.LogDebug("...NO! Skipping!", "Coroutines");
                }
                anyFinished |= finishedCoroutines[i - start] = coroutine.IsCompleted;
            }
        }
    }

    /// <summary>
    /// Starts a coroutine that is resumed on game ticks, and so makes no progress while the game is
    /// paused.
    /// </summary>
    /// <remarks>
    /// A coroutine started by one that also runs while the game is paused does so too. For work
    /// that a window waits for, which players often open while the game is paused, use
    /// <see cref="StartCoroutine(IEnumerable{IResumeCondition}, bool, Action, Action{Exception}, string)"/>.
    /// </remarks>
    [SinceVersion(0, 6, 0)]
    public static CoroutineHandle StartCoroutine(
        IEnumerable<IResumeCondition> coroutine,
        Action? coroutineFinishedCallback = null,
        Action<Exception>? coroutineFailedCallback = null,
        string? debugHandle = null
    ) =>
        StartCoroutine(
            coroutine,
            currentlyRunningCoroutine,
            coroutineFinishedCallback,
            coroutineFailedCallback,
            debugHandle
        );

    /// <summary>
    /// Starts a coroutine that, if <paramref name="runWhileGamePaused"/> is
    /// <see langword="true"/>, also makes progress while the game is paused.
    /// </summary>
    /// <remarks>
    /// While the game is paused, such a coroutine is resumed at most once per frame and about 60
    /// times a second, and each of these times counts as a tick for <see cref="ResumeAfterTicks"/>,
    /// although <see cref="TickManager.TicksGame"/> stays the same. The coroutines it starts also
    /// run while the game is paused, but one it waits for that was started elsewhere does so only
    /// if it was started that way itself.
    /// <para>
    /// Use this for work that only reads the game's state, such as counting things for a window.
    /// Players don't expect anything in the game to change while it is paused.
    /// </para>
    /// </remarks>
    [SinceVersion(0, 33, 0)]
    public static CoroutineHandle StartCoroutine(
        IEnumerable<IResumeCondition> coroutine,
        bool runWhileGamePaused,
        Action? coroutineFinishedCallback = null,
        Action<Exception>? coroutineFailedCallback = null,
        string? debugHandle = null
    ) =>
        StartCoroutine(
            coroutine,
            currentlyRunningCoroutine,
            coroutineFinishedCallback,
            coroutineFailedCallback,
            debugHandle,
            runWhileGamePaused: runWhileGamePaused
        );

    /// <summary>
    /// Starts a coroutine that isn't cancelled along with the coroutine that started it. See
    /// <see cref="CoroutineHandle.SuppressFailureWarnings"/> for
    /// <paramref name="suppressFailureWarnings"/> and
    /// <see cref="CoroutineHandle.RunsWhileGamePaused"/> for <paramref name="runWhileGamePaused"/>.
    /// </summary>
    internal static CoroutineHandle StartCoroutineWithoutParent(
        IEnumerable<IResumeCondition> coroutine,
        Action? coroutineFinishedCallback = null,
        Action<Exception>? coroutineFailedCallback = null,
        string? debugHandle = null,
        bool suppressFailureWarnings = false,
        bool runWhileGamePaused = false
    ) =>
        StartCoroutine(
            coroutine,
            null,
            coroutineFinishedCallback,
            coroutineFailedCallback,
            debugHandle,
            suppressFailureWarnings,
            runWhileGamePaused
        );

    private static CoroutineHandle StartCoroutine(
        IEnumerable<IResumeCondition> coroutine,
        CoroutineHandle? parent,
        Action? coroutineFinishedCallback,
        Action<Exception>? coroutineFailedCallback,
        string? debugHandle,
        bool suppressFailureWarnings = false,
        bool runWhileGamePaused = false
    )
    {
        ArgumentNullException.ThrowIfNull(coroutine);

        debugHandle ??=
            $"{sourceNames.GetOrAdd(coroutine.GetType(), GetSourceName)}({coroutine.GetHashCode()})";

        Logger.LogDebug($"Creating CoroutineHandle for {debugHandle}", "Coroutines");
        CoroutineHandle handle = new(
            coroutine.GetEnumerator(),
            parent,
            debugHandle,
            coroutineFinishedCallback,
            coroutineFailedCallback,
            suppressFailureWarnings,
            runWhileGamePaused
        );
        // If this coroutine is being started while another coroutine is being resumed, add it to
        // whichever list is currently being processed (the immediate-completion list, if that's
        // what's running) instead of always going to the per-game list. Otherwise a coroutine
        // started as a child of one being force-completed via RunCoroutineImmediatelyToCompletion
        // would only ever get ticked on the normal per-game schedule, which never advances while
        // the immediate-completion loop is spinning, hanging it forever.
        if (currentCoroutineList == null && Current.Game == null)
        {
            throw new InvalidOperationException(
                $"Cannot start coroutine {debugHandle}: there is no active game to attach it to. "
                    + "Start coroutines only while a game is loaded, or use "
                    + $"{nameof(RunCoroutineImmediatelyToCompletion)} instead."
            );
        }
        var manager = Current.Game?.GetComponent<MultiTickCoroutineManager>();
        var targetList = currentCoroutineList ?? manager!._coroutines;
        if (manager is { _isLeavingGame: true } && targetList == manager._coroutines)
        {
            Logger.LogDebug(
                $"Cancelling coroutine {debugHandle} since its game is being left",
                "Coroutines"
            );
            handle.Cancel();
            return handle;
        }
        if (parent is { IsCancelled: true })
        {
            Logger.LogDebug(
                $"Cancelling coroutine {debugHandle} since the coroutine starting it is cancelled",
                "Coroutines"
            );
            handle.Cancel();
            return handle;
        }
        Logger.LogDebug(
            $"Adding CoroutineHandle for {debugHandle} to MultiTickCoroutineManager",
            "Coroutines"
        );
        handle.HomeList = targetList;
        targetList.Add(handle);
        return handle;
    }

    /// <summary>
    /// The maximum number of ticks
    /// <see cref="RunCoroutineImmediatelyToCompletion(IEnumerable{IResumeCondition}, out List{Exception})"/>
    /// will spin through before giving up on a coroutine that never completes.
    /// </summary>
    private const int MaxImmediateCompletionIterations = 100_000;

    [SinceVersion(0, 6, 0)]
    [Obsolete(
        "This overload gives no way to tell whether the coroutine failed. Use the overload that "
            + "takes an 'out List<Exception>? exceptions' argument. Will be removed in 0.38.0."
    )]
    public static void RunCoroutineImmediatelyToCompletion(
        IEnumerable<IResumeCondition> coroutine
    ) => RunCoroutineImmediatelyToCompletion(coroutine, out var _);

    /// <summary>
    /// Runs a coroutine, and every coroutine it and they start, to completion before returning.
    /// </summary>
    /// <remarks>
    /// Coroutines that were started elsewhere, such as ones that run on game ticks, are also run
    /// while a coroutine in this run waits for them with
    /// <see cref="ResumeWhenOtherCoroutineIsCompleted"/> or
    /// <see cref="ResumeWhenOtherCoroutineSucceeds"/>. Other resume conditions that depend on such a
    /// coroutine don't cause it to run. The coroutines it starts are only run here if they are
    /// waited for too, and none of them are cancelled when this gives up.
    /// <para>
    /// Paused coroutines stay paused. If one keeps this run from completing, and everything else in
    /// the run waits for other coroutines, so that nothing in it could call
    /// <see cref="CoroutineHandle.Unpause"/>, this gives up at once.
    /// </para>
    /// </remarks>
    /// <param name="coroutine">The coroutine to run.</param>
    /// <param name="exceptions">
    /// The exceptions thrown by <paramref name="coroutine"/>, the other coroutines run by this call,
    /// and their resume conditions and finished and failed callbacks, in the order they were
    /// thrown, or <see langword="null"/> if none threw. This includes exceptions the coroutines
    /// handled among themselves. Giving up on coroutines that never complete is logged as an error
    /// and only adds the exceptions thrown by their <see langword="finally"/> blocks.
    /// </param>
    [SinceVersion(0, 30, 0)]
    public static void RunCoroutineImmediatelyToCompletion(
        IEnumerable<IResumeCondition> coroutine,
        out List<Exception>? exceptions
    )
    {
        ArgumentNullException.ThrowIfNull(coroutine);

        exceptions = null;

        // A local list rather than a shared static one, so a coroutine that itself calls
        // RunCoroutineImmediatelyToCompletion (reentrancy) gets its own independent batch instead
        // of interfering with the batch of the outer call.
        List<CoroutineHandle> immediateCompletionList = [];
        immediateCompletionList.Add(
            new(
                coroutine.GetEnumerator(),
                null,
                $"Immediate({coroutine.GetHashCode()})",
                null,
                null
            )
            {
                HomeList = immediateCompletionList,
            }
        );

        // The list also holds coroutines borrowed from other lists, which are left to those lists
        // once this run's own coroutines are done.
        bool IsOwn(CoroutineHandle handle)
        {
            return handle.HomeList == immediateCompletionList;
        }

        var iterations = 0;
        while (immediateCompletionList.Exists(IsOwn))
        {
            if (++iterations > MaxImmediateCompletionIterations)
            {
                var ownCoroutines = immediateCompletionList.FindAll(IsOwn);
                Logger.LogError(
                    "RunCoroutineImmediatelyToCompletion aborted after "
                        + $"{MaxImmediateCompletionIterations} iterations; "
                        + $"{ownCoroutines.Count} coroutine(s) never completed. "
                        + "This probably means one is waiting on a resume condition that "
                        + "can't be resolved within a single tick."
                );
                CancelAll(ownCoroutines, ref exceptions);
                break;
            }

            RunSingleTick(immediateCompletionList, isGamePaused: false, ref exceptions);
            BorrowAwaitedCoroutines(immediateCompletionList);

            if (
                immediateCompletionList.Exists(IsOwn)
                && IsStuckOnPausedCoroutines(immediateCompletionList)
            )
            {
                var pausedCoroutines = immediateCompletionList
                    .Where(handle => handle.IsPaused)
                    .Select(handle => handle.DebugHandle);
                Logger.LogError(
                    "RunCoroutineImmediatelyToCompletion aborted because nothing it runs can "
                        + "continue until these paused coroutines are unpaused: "
                        + string.Join(", ", pausedCoroutines)
                );
                CancelAll(immediateCompletionList.FindAll(IsOwn), ref exceptions);
                break;
            }
        }

        static void CancelAll(List<CoroutineHandle> coroutines, ref List<Exception>? exceptions)
        {
            foreach (var handle in coroutines)
            {
                handle.Cancel(ref exceptions);
            }
        }
    }

    /// <summary>
    /// Whether at least one of the unfinished coroutines in <paramref name="coroutines"/> is paused
    /// and all the others wait for another coroutine, so that none of them can run and unpause it.
    /// </summary>
    private static bool IsStuckOnPausedCoroutines(List<CoroutineHandle> coroutines)
    {
        var anyPaused = false;
        foreach (var handle in coroutines)
        {
            if (handle.IsPaused)
            {
                anyPaused = true;
            }
            else if (handle is { IsCompleted: false, AwaitedCoroutine: not { IsCompleted: false } })
            {
                return false;
            }
        }
        return anyPaused;
    }

    /// <summary>
    /// Adds the unfinished coroutines from other lists that the ones in <paramref name="coroutines"/>
    /// wait for, directly or through each other, except the ones only paused coroutines wait for.
    /// They also stay in their home list, which drops them the next time it is processed if they
    /// have completed by then.
    /// </summary>
    private static void BorrowAwaitedCoroutines(List<CoroutineHandle> coroutines)
    {
        // The list grows while it is being gone through, which covers indirect waiting.
        for (var i = 0; i < coroutines.Count; i++)
        {
            if (
                coroutines[i]
                    is { IsPaused: false, AwaitedCoroutine: { IsCompleted: false } awaited }
                && awaited.HomeList != coroutines
                && !coroutines.Contains(awaited)
            )
            {
                coroutines.Add(awaited);
            }
        }
    }
}

[SinceVersion(0, 6, 0)]
public static class MultiTickCoroutineManagerExtensions
{
    [SinceVersion(0, 6, 0)]
    [Obsolete(
        "This overload gives no way to tell whether the coroutine failed. Use the overload that "
            + "takes an 'out List<Exception>? exceptions' argument. Will be removed in 0.38.0."
    )]
    public static void RunImmediatelyToCompletion(this IEnumerable<IResumeCondition> coroutine) =>
        MultiTickCoroutineManager.RunCoroutineImmediatelyToCompletion(coroutine, out _);

    /// <inheritdoc cref="MultiTickCoroutineManager.RunCoroutineImmediatelyToCompletion(IEnumerable{IResumeCondition}, out List{Exception})"/>
    [SinceVersion(0, 30, 0)]
    public static void RunImmediatelyToCompletion(
        this IEnumerable<IResumeCondition> coroutine,
        out List<Exception>? exceptions
    ) => MultiTickCoroutineManager.RunCoroutineImmediatelyToCompletion(coroutine, out exceptions);
}

[SinceVersion(0, 6, 0)]
public class CoroutineHandle
{
    private IEnumerator<IResumeCondition>? _coroutine;
    private readonly Action? _coroutineFinishedCallback;
    private readonly Action<Exception>? _coroutineFailedCallback;

    // Set before the callbacks are called, while IsCompleted is still false.
    private bool _hasEnded;

    // Whether the coroutine's MoveNext() is in progress.
    private bool _isRunning;

    [SinceVersion(0, 6, 0)]
    public bool IsStarted { get; private set; }

    /// <summary>
    /// Whether the coroutine will not be resumed any more, because it finished, failed or was
    /// cancelled.
    /// </summary>
    [SinceVersion(0, 6, 0)]
    [MemberNotNullWhen(false, nameof(_coroutine))]
    public bool IsCompleted => _coroutine == null;

    /// <summary>
    /// Whether the coroutine was cancelled, directly or along with the coroutine that started it,
    /// before it finished or failed.
    /// </summary>
    [SinceVersion(0, 30, 0)]
    public bool IsCancelled { get; private set; }

    // Whether Pause() was called on this coroutine itself, as opposed to one of its parents.
    private bool IsPausedItself { get; set; }

    /// <summary>
    /// Whether the coroutine is kept from being resumed because it, or a coroutine it was started
    /// by, directly or indirectly, is paused. Always <see langword="false"/> once the coroutine has
    /// completed.
    /// </summary>
    [SinceVersion(0, 32, 0)]
    public bool IsPaused => !IsCompleted && (IsPausedItself || Parent is { IsPaused: true });

    internal CoroutineHandle? Parent { get; private set; }

    internal List<CoroutineHandle> Children { get; } = [];

    /// <summary>
    /// The list the coroutine was started on, which the coroutines it starts are added to as well.
    /// </summary>
    internal List<CoroutineHandle>? HomeList { get; set; }

    /// <summary>
    /// The coroutine that the resume condition last checked by <see cref="ShouldRun"/> waits for,
    /// if any.
    /// </summary>
    internal CoroutineHandle? AwaitedCoroutine { get; private set; }

    /// <summary>
    /// The name that identifies the coroutine in log messages and coroutine listings: the one given
    /// when it was started, or else one made from the method that created it. Not necessarily unique.
    /// </summary>
    [SinceVersion(0, 34, 0)]
    public string DebugHandle { get; }

    /// <summary>
    /// The resume condition the coroutine is suspended on, or <see langword="null"/> if it hasn't
    /// started, is running or has ended.
    /// </summary>
    internal IResumeCondition? CurrentResumeCondition =>
        IsCompleted || !IsStarted || _isRunning || _hasEnded ? null : _coroutine.Current;

    /// <summary>
    /// Whether the warnings about this coroutine failing are left out, for a caller that reports
    /// the failures itself. Coroutines it starts inherit this.
    /// </summary>
    internal bool SuppressFailureWarnings { get; }

    /// <summary>
    /// Whether the coroutine also makes progress while the game is paused. Coroutines it starts
    /// inherit this. Unrelated to <see cref="IsPaused"/>.
    /// </summary>
    [SinceVersion(0, 33, 0)]
    public bool RunsWhileGamePaused { get; }

    [SinceVersion(0, 6, 0)]
    public bool HasException => Exception != null;

    [SinceVersion(0, 6, 0)]
    public Exception? Exception { get; private set; }

    internal CoroutineHandle(
        IEnumerator<IResumeCondition> coroutine,
        CoroutineHandle? parent,
        string debugHandle,
        Action? coroutineFinishedCallback,
        Action<Exception>? coroutineFailedCallback,
        bool suppressFailureWarnings = false,
        bool runWhileGamePaused = false
    )
    {
        _coroutine = coroutine;
        Parent = parent;
        parent?.Children.Add(this);
        DebugHandle = debugHandle;
        _coroutineFinishedCallback = coroutineFinishedCallback;
        _coroutineFailedCallback = coroutineFailedCallback;
        SuppressFailureWarnings =
            suppressFailureWarnings || parent?.SuppressFailureWarnings == true;
        RunsWhileGamePaused = runWhileGamePaused || parent?.RunsWhileGamePaused == true;
    }

    /// <summary>
    /// Whether to run the coroutine.
    /// </summary>
    /// <param name="isGamePaused">Whether the coroutines are being run while the game is paused.</param>
    /// <param name="resumeConditionException">
    /// The exception thrown by the coroutine's resume condition. When this is set,
    /// <see cref="FailResumeCondition"/> must be called instead of <see cref="Resume"/>.
    /// </param>
    /// <returns>true if it should run, or if its resume condition threw an exception</returns>
    internal bool ShouldRun(bool isGamePaused, out Exception? resumeConditionException)
    {
        resumeConditionException = null;
        // An immediate run started by the coroutine or its callbacks can get here while they are
        // still in progress.
        if (IsCompleted || _isRunning || _hasEnded)
        {
            return false;
        }
        // Resume conditions can count down when they are checked, so this has to come before that.
        if (IsPaused || (isGamePaused && !RunsWhileGamePaused))
        {
            return false;
        }
        if (!IsStarted)
        {
            return true;
        }

#pragma warning disable CA1031
        try
        {
            var resumeCondition = _coroutine.Current;
            AwaitedCoroutine = (resumeCondition as ICoroutineResumeCondition)?.AwaitedCoroutine;
            return resumeCondition.ShouldResume();
        }
        catch (Exception e)
        {
            resumeConditionException = e;
            return true;
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Resumes the coroutine. Exceptions thrown by the coroutine or its callbacks are logged and
    /// added to <paramref name="exceptions"/>.
    /// </summary>
    internal void Resume(ref List<Exception>? exceptions)
    {
        if (IsCompleted)
        {
            Logger.LogWarning(
                $"Called Resume on coroutine {DebugHandle} " + "after it already finished"
            );
            return;
        }

        // Cancelling the coroutine while it is running clears the field.
        var coroutine = _coroutine;
        var finished = false;
        Exception? exception = null;
        Logger.LogDebug($"Calling MoveNext on {DebugHandle}", "Coroutines");
        _isRunning = true;
#pragma warning disable CA1031
        try
        {
            finished = !coroutine.MoveNext();
            IsStarted = true;
        }
        catch (Exception e)
        {
            exception = e;
        }
#pragma warning restore CA1031
        _isRunning = false;

        if (IsCancelled)
        {
            if (exception != null)
            {
                Logger.LogError(
                    $"Coroutine {DebugHandle} threw an exception after it was cancelled:\n"
                        + exception
                );
                (exceptions ??= []).Add(exception);
            }
            DisposeCoroutine(coroutine, ref exceptions);
        }
        else if (exception != null)
        {
            if (!SuppressFailureWarnings)
            {
                Logger.LogWarning(
                    $"MoveNext caused exception on coroutine {DebugHandle}:\n{exception}"
                );
            }
            Fail(exception, ref exceptions);
        }
        else if (finished)
        {
            Finish(ref exceptions);
        }
    }

    /// <summary>
    /// Ends the coroutine as failed because its resume condition threw
    /// <paramref name="exception"/>. Exceptions are logged and added to
    /// <paramref name="exceptions"/>.
    /// </summary>
    internal void FailResumeCondition(Exception exception, ref List<Exception>? exceptions)
    {
        if (!SuppressFailureWarnings)
        {
            Logger.LogWarning(
                $"The resume condition of coroutine {DebugHandle} threw an exception:\n{exception}"
            );
        }
        Fail(exception, ref exceptions);
    }

#pragma warning disable CA1031
    private void Fail(Exception exception, ref List<Exception>? exceptions)
    {
        _hasEnded = true;
        Exception = exception;
        (exceptions ??= []).Add(exception);

        DisposeCoroutine(_coroutine, ref exceptions);

        try
        {
            _coroutineFailedCallback?.Invoke(exception);
        }
        catch (Exception callbackException)
        {
            ReportCallbackException("failed", callbackException, ref exceptions);
        }

        Finish(ref exceptions);
    }

    private void Finish(ref List<Exception>? exceptions)
    {
        _hasEnded = true;
        Logger.LogDebug($"Cleaning up coroutine {DebugHandle} since it finished", "Coroutines");
        try
        {
            _coroutineFinishedCallback?.Invoke();
        }
        catch (Exception callbackException)
        {
            ReportCallbackException("finished", callbackException, ref exceptions);
        }
        Cleanup(ref exceptions);
    }
#pragma warning restore CA1031

    private void ReportCallbackException(
        string callbackName,
        Exception exception,
        ref List<Exception>? exceptions
    )
    {
        Logger.LogError(
            $"The {callbackName} callback of coroutine {DebugHandle} threw an exception:\n"
                + exception
        );
        (exceptions ??= []).Add(exception);
    }

    /// <summary>
    /// Pauses the coroutine and the coroutines it started or starts later, until
    /// <see cref="Unpause"/> is called. Does nothing if the coroutine is already paused or has
    /// completed.
    /// </summary>
    /// <remarks>
    /// The resume condition of a paused coroutine isn't checked, so the time left of a
    /// <see cref="ResumeAfterTicks"/> stays the same while it is paused. Coroutines waiting for a
    /// paused coroutine keep waiting, and a paused coroutine can be cancelled.
    /// <para>
    /// A coroutine that is paused while it is running, such as by itself or by code it calls,
    /// continues until it yields or ends.
    /// </para>
    /// <para>
    /// As with <see cref="Cancel()"/>, a coroutine whose parent has completed is on its own: pausing
    /// the coroutines that started its parent doesn't pause it, and if it was only paused through
    /// its parent, it resumes when the parent completes.
    /// </para>
    /// </remarks>
    [SinceVersion(0, 32, 0)]
    public void Pause()
    {
        if (!IsCompleted)
        {
            IsPausedItself = true;
        }
    }

    /// <summary>
    /// Undoes <see cref="Pause"/>. The coroutine stays paused while a coroutine it was started by is
    /// paused, and coroutines it started that were paused themselves stay paused.
    /// </summary>
    [SinceVersion(0, 32, 0)]
    public void Unpause() => IsPausedItself = false;

    /// <summary>
    /// Cancels the coroutine and the coroutines it started. Exceptions thrown by their
    /// <see langword="finally"/> blocks are logged as errors.
    /// </summary>
    /// <remarks>
    /// The finished and failed callbacks of a cancelled coroutine are not called.
    /// <para>
    /// A coroutine that is cancelled while it is running, such as by itself or by code it calls,
    /// continues until it yields or ends, and its remaining <see langword="finally"/> blocks run
    /// then. Coroutines it starts after being cancelled never run, and their handles are already
    /// cancelled when they are returned. If it throws, the exception is logged as an error, and
    /// <see cref="Exception"/> is not set.
    /// </para>
    /// </remarks>
    [SinceVersion(0, 9, 0)]
    public void Cancel()
    {
        List<Exception>? exceptions = null;
        Cancel(ref exceptions);
    }

    /// <summary>
    /// Cancels the coroutine and the coroutines it started. Exceptions thrown by their
    /// <see langword="finally"/> blocks are logged as errors and added to
    /// <paramref name="exceptions"/>.
    /// </summary>
    internal void Cancel(ref List<Exception>? exceptions)
    {
        Logger.LogDebug($"Cancelling coroutine {DebugHandle}", "Coroutines");
        if (!IsCompleted && !_hasEnded)
        {
            IsCancelled = true;
        }
        // A child's finally blocks can change this list by starting or cancelling coroutines.
        while (Children.Count > 0)
        {
            var child = Children[0];
            Children.RemoveAt(0);
            child.Cancel(ref exceptions);
        }
        Cleanup(ref exceptions);
    }

    private void Cleanup(ref List<Exception>? exceptions)
    {
        Parent = null;
        AwaitedCoroutine = null;
        Children.Clear();
        var coroutine = _coroutine;
        _coroutine = null;
        // Disposing a running iterator doesn't run its finally blocks, so Resume() disposes it once
        // it has stopped running.
        if (!_isRunning)
        {
            DisposeCoroutine(coroutine, ref exceptions);
        }
    }

    // A coroutine that is suspended at a yield runs its finally blocks when disposed.
    private void DisposeCoroutine(
        IEnumerator<IResumeCondition>? coroutine,
        ref List<Exception>? exceptions
    )
    {
#pragma warning disable CA1031
        try
        {
            coroutine?.Dispose();
        }
        catch (Exception disposeException)
        {
            Logger.LogError(
                $"Disposing coroutine {DebugHandle} threw an exception:\n{disposeException}"
            );
            (exceptions ??= []).Add(disposeException);
        }
#pragma warning restore CA1031
    }
}

/// <summary>
/// The method on this interface is checked by the coroutine manager each tick to decide whether or
/// not a coroutine should be resumed.
/// </summary>
[SinceVersion(0, 6, 0)]
public interface IResumeCondition
{
    /// <summary>
    /// Tells the coroutine manager whether or not to resume the coroutine that returned this value
    /// this tick.
    /// </summary>
    /// <returns>true if the coroutine should be resumed</returns>
    [SinceVersion(0, 6, 0)]
    bool ShouldResume();
}

/// <summary>
/// A resume condition that waits for another coroutine.
/// </summary>
internal interface ICoroutineResumeCondition : IResumeCondition
{
    CoroutineHandle AwaitedCoroutine { get; }
}

/// <summary>
/// Resumes the coroutine immediately (which in terms of multi-tick coroutines means the next tick).
/// Because this type is so simple, it cannot be directly constructed and you are expected to return
/// its Singleton property value to use it.
/// </summary>
[SinceVersion(0, 6, 0)]
public class ResumeImmediately : IResumeCondition
{
    [SinceVersion(0, 6, 0)]
    public static ResumeImmediately Singleton { get; } = new();

    [SinceVersion(0, 6, 0)]
    public bool ShouldResume() => true;

    private ResumeImmediately() { }
}

/// <summary>
/// Resumes after a set number of ticks have elapsed.
/// </summary>
[SinceVersion(0, 6, 0)]
[method: SinceVersion(0, 6, 0)]
public class ResumeAfterTicks(int ticksToWait) : IResumeCondition
{
    private int _ticksLeft = ticksToWait;

    [SinceVersion(0, 6, 0)]
    public bool ShouldResume() => _ticksLeft-- <= 0;
}

/// <summary>
/// Resumes the returning coroutine after the coroutine given by the provided handle has finished
/// running, failed or been cancelled. Check <see cref="CoroutineHandle.Exception"/> and
/// <see cref="CoroutineHandle.IsCancelled"/> to tell which.
/// </summary>
[SinceVersion(0, 6, 0)]
[method: SinceVersion(0, 6, 0)]
public class ResumeWhenOtherCoroutineIsCompleted(CoroutineHandle handle) : ICoroutineResumeCondition
{
    private readonly CoroutineHandle _handle = handle;

    CoroutineHandle ICoroutineResumeCondition.AwaitedCoroutine => _handle;

    [SinceVersion(0, 6, 0)]
    public bool ShouldResume() => _handle.IsCompleted;
}

[SinceVersion(0, 6, 0)]
public static class ResumeWhenOtherCoroutineIsCompletedExtensions
{
    [SinceVersion(0, 6, 0)]
    public static ResumeWhenOtherCoroutineIsCompleted ResumeWhenOtherCoroutineIsCompleted(
        this IEnumerable<IResumeCondition> coroutine,
        Action? coroutineFinishedCallback = null,
        Action<Exception>? coroutineFailedCallback = null,
        string? debugHandle = null
    ) =>
        MultiTickCoroutineManager
            .StartCoroutine(
                coroutine,
                coroutineFinishedCallback,
                coroutineFailedCallback,
                debugHandle
            )
            .ResumeWhenOtherCoroutineIsCompleted();

    [SinceVersion(0, 6, 0)]
    public static ResumeWhenOtherCoroutineIsCompleted ResumeWhenOtherCoroutineIsCompleted(
        this CoroutineHandle coroutineHandle
    ) => new(coroutineHandle);
}

/// <summary>
/// Resumes the returning coroutine after the coroutine given by the provided handle has finished
/// running. If that coroutine failed, the returning coroutine fails with the same exception instead
/// of resuming; if it was cancelled, the returning coroutine fails with an
/// <see cref="OperationCanceledException"/>.
/// </summary>
[method: SinceVersion(0, 31, 0)]
[SinceVersion(0, 31, 0)]
public class ResumeWhenOtherCoroutineSucceeds(CoroutineHandle handle) : ICoroutineResumeCondition
{
    private readonly CoroutineHandle _handle = handle;

    CoroutineHandle ICoroutineResumeCondition.AwaitedCoroutine => _handle;

    [SinceVersion(0, 31, 0)]
    public bool ShouldResume()
    {
        if (!_handle.IsCompleted)
        {
            return false;
        }
        if (_handle.Exception is { } exception)
        {
            ExceptionDispatchInfo.Capture(exception).Throw();
        }
        return _handle.IsCancelled
            ? throw new OperationCanceledException(
                $"Coroutine {_handle.DebugHandle} was cancelled before it finished"
            )
            : true;
    }
}

[SinceVersion(0, 31, 0)]
public static class ResumeWhenOtherCoroutineSucceedsExtensions
{
    /// <summary>
    /// Starts <paramref name="coroutine"/> and returns a resume condition that waits for it to
    /// finish, and fails the returning coroutine if it failed or was cancelled.
    /// </summary>
    [SinceVersion(0, 31, 0)]
    public static ResumeWhenOtherCoroutineSucceeds ResumeWhenOtherCoroutineSucceeds(
        this IEnumerable<IResumeCondition> coroutine,
        Action? coroutineFinishedCallback = null,
        Action<Exception>? coroutineFailedCallback = null,
        string? debugHandle = null
    ) =>
        MultiTickCoroutineManager
            .StartCoroutine(
                coroutine,
                coroutineFinishedCallback,
                coroutineFailedCallback,
                debugHandle
            )
            .ResumeWhenOtherCoroutineSucceeds();

    /// <inheritdoc cref="ilyvion.Laboratory.Coroutines.ResumeWhenOtherCoroutineSucceeds"/>
    [SinceVersion(0, 31, 0)]
    public static ResumeWhenOtherCoroutineSucceeds ResumeWhenOtherCoroutineSucceeds(
        this CoroutineHandle coroutineHandle
    ) => new(coroutineHandle);
}

[SinceVersion(0, 6, 0)]
[method: SinceVersion(0, 6, 0)]
public class ResumeWhenTrue(Func<bool> predicate) : IResumeCondition
{
    private readonly Func<bool> _predicate = predicate;

    internal MethodInfo PredicateMethod => _predicate.Method;

    [SinceVersion(0, 6, 0)]
    public bool ShouldResume() => _predicate();
}
