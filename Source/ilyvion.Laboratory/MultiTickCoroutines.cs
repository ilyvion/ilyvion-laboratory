// MultiTickCoroutines.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;

namespace ilyvion.Laboratory.Coroutines;

// This stuff is loosely based on Unity's Coroutines, but adapted to work on a
// tick-by-tick basis instead of a frame-by-frame basis.

/// <summary>
/// Runs the coroutines of one game. <see cref="MultiTickCoroutineManager"/> owns the current game's
/// scheduler and drives it. Uses no game types outside <see cref="GetCurrentScheduler"/>'s default,
/// so that it can be tested without the game.
/// </summary>
internal sealed class CoroutineScheduler
{
    /// <summary>
    /// Gets the scheduler of the current game, or <see langword="null"/> if there is no game.
    /// Tests can substitute a scheduler of their own.
    /// </summary>
    internal static Func<CoroutineScheduler?> GetCurrentScheduler { get; set; } =
        GetCurrentGamesScheduler;

    internal static void ResetGetCurrentScheduler() =>
        GetCurrentScheduler = GetCurrentGamesScheduler;

    private static CoroutineScheduler? GetCurrentGamesScheduler() =>
        Current.Game?.GetComponent<MultiTickCoroutineManager>()?.Scheduler;

    private readonly List<CoroutineHandle> _coroutines = [];

    // Whether the player is leaving this scheduler's game.
    private bool _isLeavingGame;

    /// <summary>
    /// How many game ticks this scheduler has run. Ticks don't pass while the game is paused.
    /// </summary>
    internal int TickCount { get; private set; }

    /// <summary>
    /// Measures how long the coroutines run, or <see langword="null"/> while nobody wants to know,
    /// which makes it cost nothing. It belongs to the scheduler so that it goes away with the game.
    /// </summary>
    internal CoroutineCostMeter? CostMeter { get; set; }

    /// <summary>
    /// Runs the coroutines that are due, as one game tick.
    /// </summary>
    internal void Tick()
    {
        TickCount++;
        CostMeter?.AddTick();
        // Consumers check for failures through the handle or failed callback of each coroutine.
        List<Exception>? exceptions = null;
        RunSingleTick(_coroutines, isGamePaused: false, CostMeter, ref exceptions);
    }

    // The real time between steps while the game is paused, matching ticks at normal speed.
    internal const float PausedStepInterval = 1f / GenTicks.TicksPerRealSecond;

    // Real time that has passed since the last step taken while the game is paused.
    private float _pausedTime;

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
        _pausedTime = Math.Min(_pausedTime + elapsedTime, 2f * PausedStepInterval);
        if (_pausedTime < PausedStepInterval)
        {
            return;
        }
        _pausedTime -= PausedStepInterval;

        CostMeter?.AddTick();
        List<Exception>? exceptions = null;
        RunSingleTick(_coroutines, isGamePaused: true, CostMeter, ref exceptions);
    }

    /// <summary>
    /// Cancels every coroutine, and cancels ones started from now on before they run.
    /// </summary>
    internal void CancelAllAndRefuseNew()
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

    /// <inheritdoc cref="MultiTickCoroutineManager.GetCoroutineSnapshots"/>
    internal static IReadOnlyList<CoroutineSnapshot> GetCoroutineSnapshots()
    {
        List<CoroutineSnapshot> snapshots = [];
        if (GetCurrentScheduler() is { } scheduler)
        {
            foreach (var handle in scheduler._coroutines)
            {
                if (!handle.IsCompleted)
                {
                    snapshots.Add(new(handle, scheduler));
                }
            }
        }
        return snapshots;
    }

    /// <summary>
    /// Gets the unfinished coroutines of the current game that wait for one of
    /// <paramref name="awaited"/> and aren't among them.
    /// </summary>
    internal static List<CoroutineHandle> GetCoroutinesWaitingFor(List<CoroutineHandle> awaited) =>
        GetCurrentScheduler()
            ?._coroutines.FindAll(handle =>
                !awaited.Contains(handle)
                && handle.CurrentResumeCondition
                    is ICoroutineResumeCondition { IsWaiting: true } condition
                && condition.AwaitedCoroutines.Any(awaited.Contains)
            )
        ?? [];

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
    /// it is written in, and the code of an iterator that of the iterator method.
    /// </summary>
    internal static string GetSourceName(MethodBase method) =>
        method is { Name: nameof(System.Collections.IEnumerator.MoveNext), DeclaringType: { } type }
        && GetWrittenName(type.Name) != null
            ? GetSourceName(type)
            : QualifyWithWrittenType(
                GetWrittenName(method.Name) ?? method.Name,
                method.DeclaringType
            );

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
    // should be added to. This is the home list of the coroutine being resumed (the scheduler's own
    // per-game list, or the local list used by RunCoroutineImmediatelyToCompletion), so a coroutine
    // started as a child of one being force-completed gets force-completed too, instead of being
    // scheduled onto the normal per-tick list where it would never run while the
    // immediate-completion loop spins.
    private static List<CoroutineHandle>? currentCoroutineList;

    private static void RunSingleTick(
        List<CoroutineHandle> coroutines,
        bool isGamePaused,
        CoroutineCostMeter? costMeter,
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

        Logger.LogDebug(
            IlyvionDebugLogCategories.Coroutines,
            $"Running {coroutineCount} coroutines"
        );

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
                costMeter,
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
                Logger.LogDebug(
                    IlyvionDebugLogCategories.Coroutines,
                    $"Running additional {newCoroutineCount} coroutines"
                );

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
                    costMeter,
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
                            IlyvionDebugLogCategories.Coroutines,
                            $"Removing coroutine {coroutines[i].DebugHandle} as it reported being finished"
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
                                IlyvionDebugLogCategories.Coroutines,
                                $"Removing coroutine {coroutines[coroutineIndex].DebugHandle} as it reported being finished"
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
            CoroutineCostMeter? costMeter,
            Span<bool> finishedCoroutines,
            ref bool anyFinished,
            ref List<Exception>? exceptions
        )
        {
            for (var i = start; i < end; i++)
            {
                var coroutine = coroutines[i];

                Logger.LogDebug(
                    IlyvionDebugLogCategories.Coroutines,
                    $"Checking if we should run coroutine {coroutine.DebugHandle}..."
                );
                if (coroutine.ShouldRun(isGamePaused, out var resumeConditionException))
                {
                    Logger.LogDebug(IlyvionDebugLogCategories.Coroutines, $"...YES! Resuming!");
                    // Resuming can run other coroutines (nested immediate completion).
                    var previouslyRunningCoroutine = currentlyRunningCoroutine;
                    currentlyRunningCoroutine = coroutine;
                    currentCoroutineList = coroutine.HomeList;
                    var startTimestamp = costMeter?.GetTimestamp() ?? 0L;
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
                        costMeter?.AddRun(coroutine, startTimestamp);
                        currentlyRunningCoroutine = previouslyRunningCoroutine;
                        currentCoroutineList = coroutines;
                    }
                }
                else
                {
                    Logger.LogDebug(IlyvionDebugLogCategories.Coroutines, $"...NO! Skipping!");
                }
                anyFinished |= finishedCoroutines[i - start] = coroutine.IsCompleted;
            }
        }
    }

    /// <summary>
    /// Starts a coroutine as a child of the one being run, if any, on the list that one is on, or
    /// else in the current game.
    /// </summary>
    internal static CoroutineHandle StartCoroutine(
        IEnumerable<IResumeCondition> coroutine,
        Action? coroutineFinishedCallback = null,
        Action<Exception>? coroutineFailedCallback = null,
        string? debugHandle = null,
        bool runWhileGamePaused = false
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
    /// Starts the coroutine made by <paramref name="coroutine"/>, like the other overload, with a
    /// handle that gives the value the coroutine leaves in the box.
    /// </summary>
    internal static CoroutineHandle<T> StartCoroutine<T>(
        Func<AnyBoxed<T?>, IEnumerable<IResumeCondition>> coroutine,
        Action? coroutineFinishedCallback = null,
        Action<Exception>? coroutineFailedCallback = null,
        string? debugHandle = null,
        bool runWhileGamePaused = false
    )
    {
        ArgumentNullException.ThrowIfNull(coroutine);

        AnyBoxed<T?> result = new(default);
        var body =
            coroutine(result)
            ?? throw new ArgumentException(
                "The function to make the coroutine returned null",
                nameof(coroutine)
            );
        CoroutineHandle<T> handle = new(
            body.GetEnumerator(),
            GetOwner(body, currentlyRunningCoroutine),
            result,
            currentlyRunningCoroutine,
            debugHandle ?? GetSourceName(body),
            debugHandle ?? GetDefaultDebugHandle(body),
            coroutineFinishedCallback,
            coroutineFailedCallback,
            runWhileGamePaused
        );
        Start(handle);
        return handle;
    }

    /// <summary>
    /// Starts a coroutine that isn't cancelled along with the coroutine that started it. See
    /// <see cref="CoroutineHandle.SuppressFailureWarnings"/> for
    /// <paramref name="suppressFailureWarnings"/> and
    /// <see cref="CoroutineHandle.RunsWhileGamePaused"/> for <paramref name="runWhileGamePaused"/>.
    /// <paramref name="owner"/> is the <see cref="CoroutineHandle.OwnerAssembly"/>, for a coroutine
    /// of the library that does a mod's work.
    /// </summary>
    internal static CoroutineHandle StartCoroutineWithoutParent(
        IEnumerable<IResumeCondition> coroutine,
        Action? coroutineFinishedCallback = null,
        Action<Exception>? coroutineFailedCallback = null,
        string? debugHandle = null,
        bool suppressFailureWarnings = false,
        bool runWhileGamePaused = false,
        Assembly? owner = null
    ) =>
        StartCoroutine(
            coroutine,
            null,
            coroutineFinishedCallback,
            coroutineFailedCallback,
            debugHandle,
            suppressFailureWarnings,
            runWhileGamePaused,
            owner
        );

    private static CoroutineHandle StartCoroutine(
        IEnumerable<IResumeCondition> coroutine,
        CoroutineHandle? parent,
        Action? coroutineFinishedCallback,
        Action<Exception>? coroutineFailedCallback,
        string? debugHandle,
        bool suppressFailureWarnings = false,
        bool runWhileGamePaused = false,
        Assembly? owner = null
    )
    {
        ArgumentNullException.ThrowIfNull(coroutine);

        CoroutineHandle handle = new(
            coroutine.GetEnumerator(),
            owner ?? GetOwner(coroutine, parent),
            parent,
            debugHandle ?? GetSourceName(coroutine),
            debugHandle ?? GetDefaultDebugHandle(coroutine),
            coroutineFinishedCallback,
            coroutineFailedCallback,
            suppressFailureWarnings,
            runWhileGamePaused
        );
        Start(handle);
        return handle;
    }

    /// <summary>
    /// Gets the assembly that the coroutine's code is in. A coroutine that is one of .NET's own
    /// collections has no code, so it belongs to the one that started it, if any.
    /// </summary>
    private static Assembly GetOwner(
        IEnumerable<IResumeCondition> coroutine,
        CoroutineHandle? parent
    )
    {
        var assembly = coroutine.GetType().Assembly;
        return
            parent != null
            && (assembly == typeof(List<>).Assembly || assembly == typeof(Enumerable).Assembly)
            ? parent.OwnerAssembly
            : assembly;
    }

    /// <summary>
    /// Gets the assembly of the mod that a callback belongs to, or the library's own.
    /// </summary>
    internal static Assembly GetOwner(Action callback) =>
        DiagnosticEvent.SourcesOf(callback).FirstOrDefault() ?? typeof(CoroutineScheduler).Assembly;

    /// <summary>
    /// Starts a coroutine that runs on the current game's ticks and has no parent, also when this is
    /// called by a coroutine that is being run immediately to completion.
    /// </summary>
    /// <exception cref="InvalidOperationException">There is no game.</exception>
    internal static CoroutineHandle StartCoroutineInGame(
        IEnumerable<IResumeCondition> coroutine,
        string debugHandle,
        Assembly owner,
        bool runWhileGamePaused = false,
        Action<Exception>? coroutineFailedCallback = null
    )
    {
        CoroutineHandle handle = new(
            coroutine.GetEnumerator(),
            owner,
            null,
            debugHandle,
            debugHandle,
            null,
            coroutineFailedCallback,
            runWhileGamePaused: runWhileGamePaused
        );
        Start(handle, alwaysInGame: true);
        return handle;
    }

    // The callbacks that are called again and again in this scheduler's game.
    private readonly RecurringCallbacks _recurringCallbacks = new();

    /// <summary>
    /// Implements <see cref="TickCallbacks.RunAfter"/>, with a function that tells whether the owner
    /// is gone.
    /// </summary>
    internal static CoroutineHandle RunAfter(
        int ticks,
        Action callback,
        Func<bool>? isOwnerGone,
        Action<Exception>? failedCallback,
        bool runWhileGamePaused
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ticks, 1);
        ArgumentNullException.ThrowIfNull(callback);
        _ = GetSchedulerForCallbacks();

        return StartCoroutineInGame(
            CallAfter(ticks, callback, isOwnerGone, CacheClock.CurrentTick()),
            GetSourceName(callback.Method),
            GetOwner(callback),
            runWhileGamePaused,
            failedCallback
        );
    }

    private static IEnumerable<IResumeCondition> CallAfter(
        int ticks,
        Action callback,
        Func<bool>? isOwnerGone,
        int startTick
    )
    {
        // The coroutine first runs in the tick it was started in if that was during the tick, before
        // the coroutines ran, and otherwise in the next one.
        var ticksLeft = CacheClock.CurrentTick() == startTick ? ticks : ticks - 1;
        if (ticksLeft > 0)
        {
            yield return new ResumeAfterTicks(ticksLeft - 1);
        }
        if (isOwnerGone?.Invoke() != true)
        {
            callback();
        }
    }

    /// <summary>
    /// Implements <see cref="TickCallbacks.RunEvery"/>, with a function that tells whether the owner
    /// is gone.
    /// </summary>
    internal static void RunEvery(
        int interval,
        Action callback,
        Func<bool>? isOwnerGone,
        Func<Exception, FailureResponse>? failedCallback
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(interval, 1);
        ArgumentNullException.ThrowIfNull(callback);

        GetSchedulerForCallbacks()
            ._recurringCallbacks.Add(interval, callback, isOwnerGone, failedCallback);
    }

    /// <inheritdoc cref="TickCallbacks.Stop"/>
    internal static bool StopRunning(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);

        return GetCurrentScheduler()?._recurringCallbacks.Remove(callback) == true;
    }

    /// <inheritdoc cref="RecurringCallbacks.GetNamesCalledBy"/>
    internal static List<(string Name, int Count)> GetCallbackNames(CoroutineHandle coroutine) =>
        GetCurrentScheduler()?._recurringCallbacks.GetNamesCalledBy(coroutine) ?? [];

    private static CoroutineScheduler GetSchedulerForCallbacks() =>
        GetCurrentScheduler()
        ?? throw new InvalidOperationException(
            "Cannot call something at a later tick: there is no active game"
        );

    private static string GetSourceName(IEnumerable<IResumeCondition> coroutine) =>
        sourceNames.GetOrAdd(coroutine.GetType(), GetSourceName);

    private static string GetDefaultDebugHandle(IEnumerable<IResumeCondition> coroutine) =>
        $"{GetSourceName(coroutine)}({coroutine.GetHashCode()})";

    /// <summary>
    /// Adds the coroutine of a new handle to the list it is to run on, or cancels it if it must not
    /// run. With <paramref name="alwaysInGame"/>, that list is always the current game's.
    /// </summary>
    private static void Start(CoroutineHandle handle, bool alwaysInGame = false)
    {
        var debugHandle = handle.DebugHandle;
        // If this coroutine is being started while another coroutine is being resumed, add it to
        // whichever list is currently being processed (the immediate-completion list, if that's
        // what's running) instead of always going to the per-game list. Otherwise a coroutine
        // started as a child of one being force-completed via RunCoroutineImmediatelyToCompletion
        // would only ever get ticked on the normal per-game schedule, which never advances while
        // the immediate-completion loop is spinning, hanging it forever.
        var scheduler = GetCurrentScheduler();
        var targetList =
            (alwaysInGame ? null : currentCoroutineList)
            ?? scheduler?._coroutines
            ?? throw new InvalidOperationException(
                $"Cannot start coroutine {debugHandle}: there is no active game to attach it to. "
                    + "Start coroutines only while a game is loaded, or use "
                    + $"{nameof(RunCoroutineImmediatelyToCompletion)} instead."
            );
        if (scheduler is { _isLeavingGame: true } && targetList == scheduler._coroutines)
        {
            Logger.LogDebug(
                IlyvionDebugLogCategories.Coroutines,
                $"Cancelling coroutine {debugHandle} since its game is being left"
            );
            handle.Cancel();
            return;
        }
        if (handle.Parent is { IsCancelled: true })
        {
            Logger.LogDebug(
                IlyvionDebugLogCategories.Coroutines,
                $"Cancelling coroutine {debugHandle} since the coroutine starting it is cancelled"
            );
            handle.Cancel();
            return;
        }
        Logger.LogDebug(
            IlyvionDebugLogCategories.Coroutines,
            $"Adding CoroutineHandle for {debugHandle} to CoroutineScheduler"
        );
        handle.HomeList = targetList;
        handle.StartTick = scheduler?.TickCount ?? 0;
        targetList.Add(handle);
    }

    /// <summary>
    /// The maximum number of ticks
    /// <see cref="RunCoroutineImmediatelyToCompletion(IEnumerable{IResumeCondition}, out List{Exception})"/>
    /// will spin through before giving up on a coroutine that never completes.
    /// </summary>
    private const int MaxImmediateCompletionIterations = 100_000;

    /// <inheritdoc cref="MultiTickCoroutineManager.RunCoroutineImmediatelyToCompletion(IEnumerable{IResumeCondition}, out List{Exception})"/>
    internal static void RunCoroutineImmediatelyToCompletion(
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
                GetOwner(coroutine, currentlyRunningCoroutine),
                null,
                GetSourceName(coroutine),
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

            // If a coroutine called this, the time counts as its own.
            RunSingleTick(
                immediateCompletionList,
                isGamePaused: false,
                costMeter: null,
                ref exceptions
            );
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
    /// and all the others wait for another coroutine without a timeout, so that none of them can run
    /// and unpause it.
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
            else if (
                handle is
                {
                    IsCompleted: false,
                    CoroutineCondition: not { IsWaiting: true, HasTimeout: false }
                }
            )
            {
                return false;
            }
        }
        return anyPaused;
    }

    /// <summary>
    /// Makes the coroutines from other lists in <paramref name="coroutines"/> the unfinished ones
    /// that the list's own coroutines wait for, directly or through each other, except the ones only
    /// paused coroutines wait for. They also stay in their home list, which drops them the next time
    /// it is processed if they have completed by then.
    /// </summary>
    private static void BorrowAwaitedCoroutines(List<CoroutineHandle> coroutines)
    {
        _ = coroutines.RemoveAll(handle => handle.HomeList != coroutines);

        // The list grows while it is being gone through, which covers indirect waiting.
        for (var i = 0; i < coroutines.Count; i++)
        {
            if (
                coroutines[i]
                is not { IsPaused: false, CoroutineCondition: { IsWaiting: true } condition }
            )
            {
                continue;
            }
            foreach (var awaited in condition.AwaitedCoroutines)
            {
                if (
                    !awaited.IsCompleted
                    && awaited.HomeList != coroutines
                    && !coroutines.Contains(awaited)
                )
                {
                    coroutines.Add(awaited);
                }
            }
        }
    }
}

[SinceVersion(0, 6, 0)]
public static class MultiTickCoroutineManagerExtensions
{
    /// <inheritdoc cref="MultiTickCoroutineManager.RunCoroutineImmediatelyToCompletion(IEnumerable{IResumeCondition}, out List{Exception})"/>
    [SinceVersion(0, 30, 0)]
    public static void RunImmediatelyToCompletion(
        this IEnumerable<IResumeCondition> coroutine,
        out List<Exception>? exceptions
    ) => CoroutineScheduler.RunCoroutineImmediatelyToCompletion(coroutine, out exceptions);
}

[SinceVersion(0, 6, 0)]
public class CoroutineHandle
{
    private IEnumerator<IResumeCondition>? _coroutine;
    private readonly Action? _coroutineFinishedCallback;
    private readonly Action<Exception>? _coroutineFailedCallback;

    // Set before the callbacks are called, while IsCompleted is still false.
    private bool _hasEnded;

    /// <summary>
    /// Whether the coroutine ran to its end. Unlike <see cref="IsCompleted"/>, this is already
    /// <see langword="true"/> while its finished callback is called.
    /// </summary>
    internal bool HasSucceeded => _hasEnded && !HasException;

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

    // Whether the player cancelled the coroutine, or the one that started it. Only used while
    // IsCancelled is true.
    private bool _isCancelledByPlayer;

    /// <summary>
    /// Whether <see cref="Pause"/> was called on this coroutine itself, as opposed to one of its
    /// parents.
    /// </summary>
    internal bool IsPausedItself { get; private set; }

    /// <summary>
    /// The closest coroutine that this one was started by, directly or indirectly, that keeps this
    /// one paused by being paused itself, or <see langword="null"/> if there is none.
    /// </summary>
    internal CoroutineHandle? PausedAncestor
    {
        get
        {
            var ancestor = Parent;
            while (ancestor is { IsPausedItself: false })
            {
                ancestor = ancestor.Parent;
            }
            return ancestor is { IsCompleted: false } ? ancestor : null;
        }
    }

    /// <summary>
    /// The unfinished coroutines that this one started, directly or indirectly, which are paused and
    /// cancelled along with it.
    /// </summary>
    internal IEnumerable<CoroutineHandle> UnfinishedDescendants =>
        Children
            .Where(child => !child.IsCompleted)
            .SelectMany(child => child.UnfinishedDescendants.Prepend(child));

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
    /// The assembly of the mod that the coroutine belongs to, as far as that can be told.
    /// </summary>
    internal Assembly OwnerAssembly { get; }

    /// <summary>
    /// The <see cref="CoroutineScheduler.TickCount"/> of the game when the coroutine was started.
    /// </summary>
    internal int StartTick { get; set; }

    /// <summary>
    /// The resume condition last checked by <see cref="ShouldRun"/>, if it waits for other
    /// coroutines.
    /// </summary>
    internal ICoroutineResumeCondition? CoroutineCondition { get; private set; }

    private static long lastCompletionNumber;

    /// <summary>
    /// A number that is higher than those of the coroutines that completed before this one, or 0
    /// if it hasn't completed.
    /// </summary>
    internal long CompletionNumber { get; private set; }

    /// <summary>
    /// The name that identifies the coroutine in log messages and coroutine listings: the one given
    /// when it was started, or else one made from the method that created it. Not necessarily unique.
    /// </summary>
    [SinceVersion(0, 34, 0)]
    public string DebugHandle { get; }

    /// <summary>
    /// The name given when the coroutine was started, or else that of the method that created it.
    /// Unlike <see cref="DebugHandle"/>, it is then the same each time the method is called.
    /// </summary>
    internal string Name { get; }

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
        Assembly ownerAssembly,
        CoroutineHandle? parent,
        string name,
        string debugHandle,
        Action? coroutineFinishedCallback,
        Action<Exception>? coroutineFailedCallback,
        bool suppressFailureWarnings = false,
        bool runWhileGamePaused = false
    )
    {
        _coroutine = coroutine;
        OwnerAssembly = ownerAssembly;
        Parent = parent;
        parent?.Children.Add(this);
        Name = name;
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
            CoroutineCondition = resumeCondition as ICoroutineResumeCondition;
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
        Logger.LogDebug(IlyvionDebugLogCategories.Coroutines, $"Calling MoveNext on {DebugHandle}");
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
                RecordFailure(CoroutinePart.Body, exception);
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
                RecordFailure(CoroutinePart.Body, exception);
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
            RecordFailure(CoroutinePart.ResumeCondition, exception);
        }
        Fail(exception, ref exceptions);
    }

    /// <summary>
    /// Records an exception in the <see cref="DiagnosticsRegistry"/>, unless it is there because the
    /// player cancelled a coroutine, which isn't a problem in the mod.
    /// </summary>
    /// <param name="part">What threw the exception.</param>
    /// <param name="exception">What was thrown.</param>
    /// <param name="callback">
    /// The callback that threw it, if one did, which can be from another mod than the coroutine.
    /// </param>
    private void RecordFailure(CoroutinePart part, Exception exception, Delegate? callback = null)
    {
        if (exception is CoroutineCancelledByPlayerException)
        {
            return;
        }
        var callbackSources = callback == null ? [] : DiagnosticEvent.SourcesOf(callback);
        DiagnosticsRegistry.Current.Record(
            new CoroutineFailedEvent(Name, part, exception, callbackSources.Append(OwnerAssembly))
        );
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
            RecordFailure(
                CoroutinePart.FailedCallback,
                callbackException,
                _coroutineFailedCallback
            );
            ReportCallbackException("failed", callbackException, ref exceptions);
        }

        Finish(ref exceptions);
    }

    private void Finish(ref List<Exception>? exceptions)
    {
        _hasEnded = true;
        Logger.LogDebug(
            IlyvionDebugLogCategories.Coroutines,
            $"Cleaning up coroutine {DebugHandle} since it finished"
        );
        try
        {
            _coroutineFinishedCallback?.Invoke();
        }
        catch (Exception callbackException)
        {
            RecordFailure(
                CoroutinePart.FinishedCallback,
                callbackException,
                _coroutineFinishedCallback
            );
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
    /// Like <see cref="Cancel()"/>, for when the player asked for it. Coroutines that fail because
    /// they waited for a coroutine cancelled this way aren't recorded as failures of their mods.
    /// </summary>
    internal void CancelByPlayer()
    {
        _isCancelledByPlayer = !IsCompleted;
        Cancel();
    }

    /// <summary>
    /// Cancels the coroutine and the coroutines it started. Exceptions thrown by their
    /// <see langword="finally"/> blocks are logged as errors and added to
    /// <paramref name="exceptions"/>.
    /// </summary>
    internal void Cancel(ref List<Exception>? exceptions)
    {
        Logger.LogDebug(
            IlyvionDebugLogCategories.Coroutines,
            $"Cancelling coroutine {DebugHandle}"
        );
        if (!IsCompleted && !_hasEnded)
        {
            IsCancelled = true;
        }
        // A child's finally blocks can change this list by starting or cancelling coroutines.
        while (Children.Count > 0)
        {
            var child = Children[0];
            Children.RemoveAt(0);
            if (!child.IsCompleted)
            {
                child._isCancelledByPlayer = _isCancelledByPlayer;
            }
            child.Cancel(ref exceptions);
        }
        Cleanup(ref exceptions);
    }

    private void Cleanup(ref List<Exception>? exceptions)
    {
        Parent = null;
        CoroutineCondition = null;
        Children.Clear();
        var coroutine = _coroutine;
        if (coroutine != null)
        {
            CompletionNumber = Interlocked.Increment(ref lastCompletionNumber);
        }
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
            RecordFailure(CoroutinePart.Cleanup, disposeException);
            (exceptions ??= []).Add(disposeException);
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Copies the given handles, which must not contain <see langword="null"/>.
    /// </summary>
    internal static CoroutineHandle[] CopyHandles(IEnumerable<CoroutineHandle> handles)
    {
        ArgumentNullException.ThrowIfNull(handles);

        CoroutineHandle[] copy = [.. handles];
        return Array.Exists(copy, handle => handle == null)
            ? throw new ArgumentException("A coroutine to wait for is null", nameof(handles))
            : copy;
    }

    /// <summary>
    /// Throws the exception the coroutine failed with, or an
    /// <see cref="OperationCanceledException"/> if it was cancelled.
    /// </summary>
    internal void ThrowIfFailedOrCancelled()
    {
        if (Exception is { } exception)
        {
            ExceptionDispatchInfo.Capture(exception).Throw();
        }
        if (IsCancelled)
        {
            var message = $"Coroutine {DebugHandle} was cancelled before it finished";
            throw _isCancelledByPlayer
                ? new CoroutineCancelledByPlayerException(message)
                : new OperationCanceledException(message);
        }
    }
}

#pragma warning disable CA1032 // Implement standard exception constructors
/// <summary>
/// What a coroutine fails with when it waits for one that the player has cancelled.
/// </summary>
internal sealed class CoroutineCancelledByPlayerException(string message)
    : OperationCanceledException(message);
#pragma warning restore CA1032 // Implement standard exception constructors

/// <summary>
/// The handle of a coroutine that gives a result, started with
/// <see cref="MultiTickCoroutineManager.StartCoroutine{T}(Func{AnyBoxed{T}, IEnumerable{IResumeCondition}}, Action, Action{Exception}, string)"/>.
/// </summary>
/// <typeparam name="T">The type of the result.</typeparam>
[SinceVersion(0, 35, 0)]
public sealed class CoroutineHandle<T> : CoroutineHandle
{
    private readonly AnyBoxed<T?> _result;

    internal CoroutineHandle(
        IEnumerator<IResumeCondition> coroutine,
        Assembly ownerAssembly,
        AnyBoxed<T?> result,
        CoroutineHandle? parent,
        string name,
        string debugHandle,
        Action? coroutineFinishedCallback,
        Action<Exception>? coroutineFailedCallback,
        bool runWhileGamePaused
    )
        : base(
            coroutine,
            ownerAssembly,
            parent,
            name,
            debugHandle,
            coroutineFinishedCallback,
            coroutineFailedCallback,
            runWhileGamePaused: runWhileGamePaused
        )
    {
        _result = result;
    }

    /// <summary>
    /// Whether the coroutine has finished without failing or being cancelled, so that
    /// <see cref="Result"/> can be read without throwing. Also <see langword="true"/> if the
    /// coroutine didn't set a result.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    public bool HasResult => HasSucceeded;

    /// <summary>
    /// The value the coroutine left in the box it was given, or the default value of
    /// <typeparamref name="T"/> if it didn't set one. Available from when the coroutine's finished
    /// callback is called. If the coroutine failed, this throws the exception it failed with.
    /// </summary>
    /// <exception cref="InvalidOperationException">The coroutine hasn't finished yet.</exception>
    /// <exception cref="OperationCanceledException">The coroutine was cancelled.</exception>
    [SinceVersion(0, 35, 0)]
    public T? Result
    {
        get
        {
            ThrowIfFailedOrCancelled();
            return HasResult
                ? _result.Value
                : throw new InvalidOperationException(
                    $"Coroutine {DebugHandle} has no result yet, since it hasn't finished"
                );
        }
    }

    /// <summary>
    /// Gets <see cref="Result"/> if the coroutine has finished, without throwing if it hasn't.
    /// </summary>
    /// <param name="result">
    /// The result, or the default value of <typeparamref name="T"/> if there is none.
    /// </param>
    /// <returns>
    /// <see langword="false"/> if the coroutine hasn't finished yet, failed or was cancelled.
    /// </returns>
    [SinceVersion(0, 35, 0)]
    public bool TryGetResult(out T? result)
    {
        result = HasResult ? _result.Value : default;
        return HasResult;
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
/// A resume condition that waits for one or more other coroutines.
/// </summary>
internal interface ICoroutineResumeCondition : IResumeCondition
{
    /// <summary>
    /// The coroutines given to the condition, including ones that have completed.
    /// </summary>
    IReadOnlyList<CoroutineHandle> AwaitedCoroutines { get; }

    /// <summary>
    /// Whether the condition can't resume or fail its coroutine, other than by timing out, until one
    /// of the unfinished <see cref="AwaitedCoroutines"/> completes.
    /// </summary>
    bool IsWaiting { get; }

    /// <summary>
    /// Whether the condition fails its coroutine by itself after some time.
    /// </summary>
    bool HasTimeout { get; }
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
/// <param name="handle">The coroutine to wait for.</param>
/// <exception cref="ArgumentNullException"><paramref name="handle"/> is null.</exception>
[SinceVersion(0, 6, 0)]
[method: SinceVersion(0, 6, 0)]
public class ResumeWhenOtherCoroutineIsCompleted(CoroutineHandle handle) : ICoroutineResumeCondition
{
    private readonly CoroutineHandle _handle =
        handle ?? throw new ArgumentNullException(nameof(handle));
    private readonly CoroutineHandle[] _awaitedCoroutines = [handle];

    IReadOnlyList<CoroutineHandle> ICoroutineResumeCondition.AwaitedCoroutines =>
        _awaitedCoroutines;

    bool ICoroutineResumeCondition.IsWaiting => !_handle.IsCompleted;

    bool ICoroutineResumeCondition.HasTimeout => false;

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
        CoroutineScheduler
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
/// <param name="handle">The coroutine to wait for.</param>
/// <exception cref="ArgumentNullException"><paramref name="handle"/> is null.</exception>
[method: SinceVersion(0, 31, 0)]
[SinceVersion(0, 31, 0)]
public class ResumeWhenOtherCoroutineSucceeds(CoroutineHandle handle) : ICoroutineResumeCondition
{
    private readonly CoroutineHandle _handle =
        handle ?? throw new ArgumentNullException(nameof(handle));
    private readonly CoroutineHandle[] _awaitedCoroutines = [handle];

    IReadOnlyList<CoroutineHandle> ICoroutineResumeCondition.AwaitedCoroutines =>
        _awaitedCoroutines;

    bool ICoroutineResumeCondition.IsWaiting => !_handle.IsCompleted;

    bool ICoroutineResumeCondition.HasTimeout => false;

    [SinceVersion(0, 31, 0)]
    public bool ShouldResume()
    {
        if (!_handle.IsCompleted)
        {
            return false;
        }
        _handle.ThrowIfFailedOrCancelled();
        return true;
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
        CoroutineScheduler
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

/// <summary>
/// Resumes the returning coroutine after all of the given coroutines have ended. If any of them
/// failed or was cancelled, the returning coroutine fails instead of resuming: with the exception of
/// the first of those, in the order they were given, or with an
/// <see cref="OperationCanceledException"/> if that one was cancelled.
/// </summary>
/// <remarks>
/// A failure doesn't end the wait early, so the returning coroutine never continues or fails while
/// one of the given coroutines is still running. Resumes immediately if no coroutines are given.
/// </remarks>
/// <param name="handles">The coroutines to wait for.</param>
/// <exception cref="ArgumentNullException"><paramref name="handles"/> is null.</exception>
/// <exception cref="ArgumentException"><paramref name="handles"/> contains null.</exception>
[SinceVersion(0, 35, 0)]
[method: SinceVersion(0, 35, 0)]
public sealed class ResumeWhenAll(IEnumerable<CoroutineHandle> handles) : ICoroutineResumeCondition
{
    private readonly CoroutineHandle[] _handles = CoroutineHandle.CopyHandles(handles);

    IReadOnlyList<CoroutineHandle> ICoroutineResumeCondition.AwaitedCoroutines => _handles;

    bool ICoroutineResumeCondition.IsWaiting => IsWaiting;

    bool ICoroutineResumeCondition.HasTimeout => false;

    private bool IsWaiting => !Array.TrueForAll(_handles, handle => handle.IsCompleted);

    /// <inheritdoc cref="ResumeWhenAll(IEnumerable{CoroutineHandle})"/>
    [SinceVersion(0, 35, 0)]
    public ResumeWhenAll(params CoroutineHandle[] handles)
        : this((IEnumerable<CoroutineHandle>)handles) { }

    [SinceVersion(0, 35, 0)]
    public bool ShouldResume()
    {
        if (IsWaiting)
        {
            return false;
        }
        foreach (var handle in _handles)
        {
            handle.ThrowIfFailedOrCancelled();
        }
        return true;
    }
}

/// <summary>
/// Resumes the returning coroutine after the first of the given coroutines has ended. If that one
/// failed, the returning coroutine fails with the same exception instead of resuming; if it was
/// cancelled, the returning coroutine fails with an <see cref="OperationCanceledException"/>.
/// </summary>
/// <remarks>
/// The other coroutines keep running, and what happens to them doesn't affect the returning
/// coroutine. Use <see cref="CoroutineHandle.Cancel()"/> to stop them. Check
/// <see cref="CoroutineHandle.IsCompleted"/> to tell which coroutines have ended; more than one can
/// have by the time the returning coroutine resumes.
/// </remarks>
[SinceVersion(0, 35, 0)]
public sealed class ResumeWhenAny : ICoroutineResumeCondition
{
    private readonly CoroutineHandle[] _handles;

    IReadOnlyList<CoroutineHandle> ICoroutineResumeCondition.AwaitedCoroutines => _handles;

    bool ICoroutineResumeCondition.IsWaiting =>
        !Array.Exists(_handles, handle => handle.IsCompleted);

    bool ICoroutineResumeCondition.HasTimeout => false;

    /// <param name="handles">The coroutines to wait for.</param>
    /// <exception cref="ArgumentNullException"><paramref name="handles"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="handles"/> is empty or contains null.
    /// </exception>
    [SinceVersion(0, 35, 0)]
    public ResumeWhenAny(params CoroutineHandle[] handles)
        : this((IEnumerable<CoroutineHandle>)handles) { }

    /// <inheritdoc cref="ResumeWhenAny(CoroutineHandle[])"/>
    [SinceVersion(0, 35, 0)]
    public ResumeWhenAny(IEnumerable<CoroutineHandle> handles)
    {
        _handles = CoroutineHandle.CopyHandles(handles);
        if (_handles.Length == 0)
        {
            throw new ArgumentException("There are no coroutines to wait for", nameof(handles));
        }
    }

    [SinceVersion(0, 35, 0)]
    public bool ShouldResume()
    {
        CoroutineHandle? first = null;
        foreach (var handle in _handles)
        {
            if (
                handle.IsCompleted
                && (first == null || handle.CompletionNumber < first.CompletionNumber)
            )
            {
                first = handle;
            }
        }
        first?.ThrowIfFailedOrCancelled();
        return first != null;
    }
}

/// <summary>
/// Resumes the returning coroutine once <paramref name="predicate"/> returns
/// <see langword="true"/>. If it throws, the returning coroutine fails with that exception.
/// </summary>
/// <param name="predicate">
/// Called once per tick while the coroutine waits, except while the coroutine is paused.
/// </param>
/// <exception cref="ArgumentNullException"><paramref name="predicate"/> is null.</exception>
[SinceVersion(0, 6, 0)]
[method: SinceVersion(0, 6, 0)]
public class ResumeWhenTrue(Func<bool> predicate) : IResumeCondition
{
    private readonly Func<bool> _predicate =
        predicate ?? throw new ArgumentNullException(nameof(predicate));

    internal MethodInfo PredicateMethod => _predicate.Method;

    [SinceVersion(0, 6, 0)]
    public bool ShouldResume() => _predicate();
}

/// <summary>
/// Resumes the returning coroutine once the given task has ended. If the task failed, the returning
/// coroutine fails with the task's exception instead of resuming; if it was cancelled, the returning
/// coroutine fails with an <see cref="OperationCanceledException"/>.
/// </summary>
/// <remarks>
/// Use this to wait for work on another thread, such as work started with
/// <see cref="Task.Run(Action)"/>. The coroutine itself continues on the main thread, where it can
/// use the task's result; the task must not touch the game's state. Cancelling the coroutine doesn't
/// cancel the task.
/// </remarks>
/// <param name="task">
/// The task to wait for. If it fails with more than one exception, the returning coroutine fails
/// with the first.
/// </param>
/// <exception cref="ArgumentNullException"><paramref name="task"/> is null.</exception>
[SinceVersion(0, 35, 0)]
[method: SinceVersion(0, 35, 0)]
public sealed class ResumeWhenTaskCompleted(Task task) : IResumeCondition
{
    private readonly Task _task = task ?? throw new ArgumentNullException(nameof(task));

    [SinceVersion(0, 35, 0)]
    public bool ShouldResume()
    {
        if (!_task.IsCompleted)
        {
            return false;
        }
        // Throws the task's own exception, where Wait() would wrap it in an AggregateException.
        _task.GetAwaiter().GetResult();
        return true;
    }
}

[SinceVersion(0, 35, 0)]
public static class ResumeConditionExtensions
{
    /// <summary>
    /// Limits how long a coroutine waits for <paramref name="condition"/>. If it isn't met in time,
    /// the returning coroutine fails with a <see cref="TimeoutException"/> instead of resuming.
    /// </summary>
    /// <remarks>
    /// The time only passes while the condition is being checked, so not while the coroutine is
    /// paused. Coroutines and tasks that the condition waits for aren't cancelled when the time runs
    /// out. The returned condition is for a single wait: the time left isn't reset when it is
    /// returned from a coroutine again.
    /// </remarks>
    /// <param name="condition">The condition to wait for.</param>
    /// <param name="ticks">
    /// The number of ticks to wait, counted like those of <see cref="ResumeAfterTicks"/>. A condition
    /// that is met just as the time runs out resumes the coroutine.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="condition"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="ticks"/> is negative.</exception>
    [SinceVersion(0, 35, 0)]
    public static IResumeCondition WithTimeout(this IResumeCondition condition, int ticks)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        return new ResumeWithTimeout(condition, ticks);
    }
}

/// <summary>
/// The condition made by <see cref="ResumeConditionExtensions.WithTimeout"/>.
/// </summary>
internal sealed class ResumeWithTimeout(IResumeCondition condition, int ticks)
    : ICoroutineResumeCondition
{
    private readonly ICoroutineResumeCondition? _coroutineCondition =
        condition as ICoroutineResumeCondition;
    private readonly int _ticks = ticks;
    private int _ticksLeft = ticks;

    /// <summary>
    /// The condition that the timeout is for.
    /// </summary>
    internal IResumeCondition Condition { get; } = condition;

    public IReadOnlyList<CoroutineHandle> AwaitedCoroutines =>
        _coroutineCondition?.AwaitedCoroutines ?? [];

    public bool IsWaiting => _coroutineCondition is { IsWaiting: true };

    public bool HasTimeout => true;

    public bool ShouldResume() =>
        Condition.ShouldResume()
        || (
            _ticksLeft-- <= 0
                ? throw new TimeoutException(
                    $"{Condition.GetType().Name} was not met within {_ticks} ticks"
                )
                : false
        );
}
