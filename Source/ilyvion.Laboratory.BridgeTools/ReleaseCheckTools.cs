using ilyvion.Laboratory.Coroutines;
using ilyvion.LaboratoryMod;
using RimBridgeServer.Sdk;

namespace ilyvion.Laboratory.BridgeTools;

/// <summary>GABS tools that set up states of Laboratory's own features.</summary>
public sealed class ReleaseCheckTools
{
    private const int FramesPerAction = 2;
    private const int LongWait = 1_000_000;

    /// <summary>Opens a window with a graph of sample data.</summary>
    [Tool(
        "laboratory/open_sample_graph",
        Description = "Open a draggable window with a GraphRenderer of two series and their target lines. "
            + "One target line has very short stretches. It closes the window from an earlier call.",
        ResultDescription = "Returns success and the window's rectangle in UI units."
    )]
    public static async Task<object> OpenSampleGraph(
        IRimBridgeContext ctx,
        [ToolParameter(Description = "The highest value of the data.")] int highest = 50,
        [ToolParameter(Description = "Leave the series and target lines without data.")]
            bool empty = false,
        CancellationToken cancellationToken = default
    )
    {
        _ = Find.WindowStack.TryRemove(typeof(GraphWindow), doCloseSound: false);
        var window = new GraphWindow(highest, empty);
        Find.WindowStack.Add(window);
        await ctx.Game.FramesAsync(FramesPerAction, cancellationToken: cancellationToken);

        return new
        {
            success = true,
            rect = new
            {
                window.windowRect.x,
                window.windowRect.y,
                window.windowRect.width,
                window.windowRect.height,
            },
        };
    }

    /// <summary>Runs the startup version check again, with sample requirements.</summary>
    [Tool(
        "laboratory/check_sample_versions",
        Description = "Run the startup version check again with temporary VersionCheckDefs that don't match. "
            + "One asks for a newer Harmony, one for an older Laboratory. "
            + "Warnings the player turned off stay off.",
        ResultDescription = "Returns success and whether the warning dialog opened."
    )]
    public static async Task<object> CheckSampleVersions(
        IRimBridgeContext ctx,
        [ToolParameter(Description = "Include a mod that is too old.")] bool tooOld = true,
        [ToolParameter(Description = "Include a mod that is too new.")] bool tooNew = true,
        CancellationToken cancellationToken = default
    )
    {
        // The requiring mod of the too new version, whose pages the dialog links to as well.
        var content = LoadedModManager.RunningModsListForReading.FirstOrDefault(mod =>
            mod.PackageId == "ilyvion.debugassistance"
        );
        List<VersionCheckDef> defs = [];
        if (tooOld)
        {
            defs.Add(
                new VersionCheckDef
                {
                    defName = "BridgeTools_TooOld",
                    modName = "Sample Requiring Mod",
                    modId = "brrainz.harmony",
                    majorVersion = 99,
                    minorVersion = 0,
                    modContentPack = content,
                }
            );
        }
        if (tooNew)
        {
            defs.Add(
                new VersionCheckDef
                {
                    defName = "BridgeTools_TooNew",
                    modName = "Sample Limiting Mod With A Rather Long Name",
                    modId = VersionCheck.OurModId,
                    maxVersion = "0.1",
                    modContentPack = content,
                }
            );
        }

        foreach (var def in defs)
        {
            DefDatabase<VersionCheckDef>.Add(def);
        }
        try
        {
            RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary._checkedThisLaunch =
                false;
            RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary.Postfix();
        }
        finally
        {
            foreach (var def in defs)
            {
                DefDatabase<VersionCheckDef>.Remove(def);
            }
        }
        await ctx.Game.FramesAsync(FramesPerAction, cancellationToken: cancellationToken);

        return new
        {
            success = true,
            dialogOpen = Find.WindowStack.Windows.Any(w =>
                w.GetType().Name == "VersionMismatchDialog"
            ),
        };
    }

    /// <summary>Starts coroutines in different states.</summary>
    [Tool(
        "laboratory/start_sample_coroutines",
        Description = "Start long waiting coroutines in the current game: waiting for ticks, "
            + "for another coroutine, for all and for any of two others (the latter with a timeout), "
            + "for a predicate, and a paused one.",
        ResultDescription = "Returns success and the number of unfinished coroutines."
    )]
    public static object StartSampleCoroutines()
    {
        if (Current.Game == null)
        {
            return new { success = false, message = "No game is loaded." };
        }

        var first = MultiTickCoroutineManager.StartCoroutine(
            WaitForTicks(),
            debugHandle: "Waits for ticks"
        );
        var second = MultiTickCoroutineManager.StartCoroutine(
            WaitFor(first),
            debugHandle: "Waits for another"
        );
        _ = MultiTickCoroutineManager.StartCoroutine(
            WaitForCondition(new ResumeWhenAll(first, second)),
            debugHandle: "Waits for all"
        );
        _ = MultiTickCoroutineManager.StartCoroutine(
            WaitForCondition(new ResumeWhenAny(first, second).WithTimeout(LongWait)),
            debugHandle: "Waits for any, with timeout"
        );
        _ = MultiTickCoroutineManager.StartCoroutine(WaitUntilTrue());
        MultiTickCoroutineManager.StartCoroutine(WaitForTicks(), debugHandle: "Paused").Pause();

        return new
        {
            success = true,
            count = MultiTickCoroutineManager.GetCoroutineSnapshots().Count,
        };
    }

    /// <summary>Queues an action for the main thread from another thread.</summary>
    [Tool(
        "laboratory/enqueue_from_thread",
        Description = "Queue an action with MainThreadDispatcher.Enqueue from a new thread and "
            + "report whether it ran a few frames later.",
        ResultDescription = "Returns success, whether a game is loaded and paused, "
            + "and whether the action ran and did so on the main thread."
    )]
    public static async Task<object> EnqueueFromThread(
        IRimBridgeContext ctx,
        CancellationToken cancellationToken = default
    )
    {
        var ran = false;
        var onMainThread = false;
        var thread = new Thread(() =>
            MainThreadDispatcher.Enqueue(() =>
            {
                ran = true;
                onMainThread = UnityData.IsInMainThread;
            })
        );
        thread.Start();
        thread.Join();
        await ctx.Game.FramesAsync(FramesPerAction, cancellationToken: cancellationToken);

        return new
        {
            success = true,
            inGame = Current.Game != null,
            paused = Current.Game != null && Find.TickManager.Paused,
            ran,
            onMainThread,
        };
    }

    private static IEnumerable<IResumeCondition> WaitForCondition(IResumeCondition condition)
    {
        yield return condition;
    }

    /// <summary>Makes the open list of all updates show that there are none.</summary>
    [Tool(
        "laboratory/empty_update_history",
        Description = "Open the window with all updates as it looks when no mod has any. "
            + "Reopening it brings the updates back.",
        ResultDescription = "Returns success."
    )]
    public static async Task<object> EmptyUpdateHistory(
        IRimBridgeContext ctx,
        CancellationToken cancellationToken = default
    )
    {
        UpdateHistoryWindow.Open();
        UpdateNotifications.AllEntriesCached = [];
        UpdateNotifications.AllUpdatesCached = [];
        await ctx.Game.FramesAsync(FramesPerAction, cancellationToken: cancellationToken);
        return new { success = true };
    }

    private static IEnumerable<IResumeCondition> WaitForTicks()
    {
        yield return new ResumeAfterTicks(LongWait);
    }

    private static IEnumerable<IResumeCondition> WaitFor(CoroutineHandle other)
    {
        yield return new ResumeWhenOtherCoroutineIsCompleted(other);
    }

    private static IEnumerable<IResumeCondition> WaitUntilTrue()
    {
        yield return new ResumeWhenTrue(SampleIsDone);
    }

    private static bool SampleIsDone() => false;
}
