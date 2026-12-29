// ReleaseCheckTools.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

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

    /// <summary>Records an integration that was skipped because the other mod isn't active.</summary>
    [Tool(
        "laboratory/add_sample_inactive_integration",
        Description = "Record a sample integration of Laboratory that was skipped because the other "
            + "mod isn't active. It stays until the game is closed.",
        ResultDescription = "Returns success."
    )]
    public static object AddSampleInactiveIntegration()
    {
        var assembly = typeof(RunningVersionChecks).Assembly;
        DiagnosticsRegistry.Current.Record(
            new IntegrationResult(
                assembly,
                new ModIntegration(
                    "sample.inactive",
                    "sample.inactive",
                    ModIntegrationStatus.ModNotActive
                ),
                new PatchSet(assembly, "sample.inactive")
            )
        );

        return new { success = true };
    }

    /// <summary>Gives an open window a new size.</summary>
    [Tool(
        "laboratory/resize_window",
        Description = "Set the size of the topmost open window of a type, as resizing it by hand does.",
        ResultDescription = "Returns success, or an error if no window of that type is open."
    )]
    public static async Task<object> ResizeWindow(
        IRimBridgeContext ctx,
        [ToolParameter(Description = "The window's type name, without namespace.")]
            string windowType,
        [ToolParameter(Description = "The new width in UI units.")] float width,
        [ToolParameter(Description = "The new height in UI units.")] float height,
        CancellationToken cancellationToken = default
    )
    {
        var window = Find.WindowStack.Windows.LastOrDefault(w => w.GetType().Name == windowType);
        if (window == null)
        {
            return new { success = false, error = $"No open window of type {windowType}" };
        }

        window.windowRect.width = width;
        window.windowRect.height = height;
        await ctx.Game.FramesAsync(FramesPerAction, cancellationToken: cancellationToken);

        return new { success = true, error = (string?)null };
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

    private sealed class SampleRecurringWork
    {
        public int Checks { get; private set; }

        public void CheckOften() => Checks++;

        public void CheckRarely() => Checks++;
    }

    /// <summary>Starts coroutines in different states, and recurring callbacks.</summary>
    [Tool(
        "laboratory/start_sample_coroutines",
        Description = "Start long waiting coroutines in the current game: waiting for ticks, "
            + "for another coroutine, for all and for any of two others (the latter with a timeout), "
            + "for a predicate, and a paused one. Also start callbacks that run every 60 and every "
            + "250 ticks, which each have one coroutine.",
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
        _ = MultiTickCoroutineManager.StartCoroutine(
            StartsAnother(),
            debugHandle: "Starts another"
        );
        for (var i = 0; i < 3; i++)
        {
            SampleRecurringWork work = new();
            TickCallbacks.RunEvery(60, work.CheckOften);
            TickCallbacks.RunEvery(250, work.CheckRarely);
        }
        TickCallbacks.RunEvery(60, new SampleRecurringWork().CheckRarely);

        return new
        {
            success = true,
            count = MultiTickCoroutineManager.GetCoroutineSnapshots().Count,
        };
    }

    /// <summary>Keeps the results of version checks with sample requirements.</summary>
    [Tool(
        "laboratory/add_sample_version_checks",
        Description = "Add VersionCheckDefs that stay until the game exits: two that don't match "
            + "an active mod, one that does, one for an installed mod that isn't active and one for "
            + "a mod that isn't installed. Both missing mods become dependencies of the requiring "
            + "mod. Then show the startup version warning.",
        ResultDescription = "Returns success, the requiring mod and whether the dialog opened."
    )]
    public static async Task<object> AddSampleVersionChecks(
        IRimBridgeContext ctx,
        [ToolParameter(Description = "Package id of an installed mod that isn't active.")]
            string inactiveModId,
        CancellationToken cancellationToken = default
    )
    {
        var content = LoadedModManager.RunningModsListForReading.First(mod =>
            mod.PackageId == "ilyvion.debugassistance"
        );
        var metaData = content.ModMetaData;
        metaData.Dependencies.Add(
            new ModDependency { packageId = inactiveModId, displayName = "Sample inactive mod" }
        );
        metaData.Dependencies.Add(
            new ModDependency
            {
                packageId = "sample.notinstalled",
                displayName = "Sample Missing Mod",
                steamWorkshopUrl =
                    "https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077",
                downloadUrl = "https://example.com/sample-missing-mod",
            }
        );

        VersionCheckDef Def(string name, string modId)
        {
            return new()
            {
                defName = "BridgeTools_" + name,
                modName = "Sample " + name,
                modId = modId,
                modContentPack = content,
            };
        }

        VersionCheckDef AtLeast(string name, string modId, int major)
        {
            var def = Def(name, modId);
            def.majorVersion = major;
            def.minorVersion = 0;
            return def;
        }

        var tooOld = AtLeast("TooOld", "brrainz.harmony", 99);
        var tooNew = Def("TooNew", VersionCheck.OurModId);
        tooNew.maxVersion = "0.1";
        var fine = Def("Fine", "neronix17.toolbox");
        fine.maxVersion = "999.0";
        var inactive = AtLeast("Inactive", inactiveModId, 1);
        var missing = AtLeast("Missing", "sample.notinstalled", 2);

        foreach (var def in new[] { tooOld, tooNew, fine, inactive, missing })
        {
            DefDatabase<VersionCheckDef>.Add(def);
        }
        RunningVersionChecks.Forget();
        RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary._checkedThisLaunch =
            false;
        RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary.Postfix();
        await ctx.Game.FramesAsync(FramesPerAction, cancellationToken: cancellationToken);

        return new
        {
            success = true,
            requiringMod = content.Name,
            dialogOpen = Find.WindowStack.Windows.Any(w =>
                w.GetType().Name == "VersionMismatchDialog"
            ),
        };
    }

    /// <summary>Shows a sample mod that loads too early and sample XML patches that failed.</summary>
    [Tool(
        "laboratory/add_sample_load_problems",
        Description = "Replace the mods that load before Laboratory and the failed XML patches with "
            + "samples until the game exits: a running mod loads too early, and two of its XML "
            + "patches failed, one of them in an unknown file. Made-up problems from the debug menu "
            + "are no longer shown. Then show the startup warning, which names the mod unless the "
            + "player turned that off. Open the health window after.",
        ResultDescription = "Returns success, the mod and whether the dialog opened, or an error if "
            + "the mod isn't running."
    )]
    public static async Task<object> AddSampleLoadProblems(
        IRimBridgeContext ctx,
        [ToolParameter(Description = "Package id of a running mod that uses Laboratory.")]
            string modId = "ilyvion.debugassistance",
        [ToolParameter(
            Description = "Whether the game left out some of the mod's code, which makes the mod red "
                + "instead of amber."
        )]
            bool codeNotLoaded = true,
        CancellationToken cancellationToken = default
    )
    {
        var content = LoadedModManager.RunningModsListForReading.FirstOrDefault(mod =>
            string.Equals(mod.PackageId, modId, StringComparison.OrdinalIgnoreCase)
        );
        if (content == null)
        {
            return new { success = false, error = $"No running mod {modId}" };
        }

        FakePatchProblems.Shown = null;
        RunningLoadOrder.All = [new LoadedTooEarly(content, codeNotLoaded)];
        RunningXmlPatches.Failures =
        [
            (
                content,
                new FailedXmlPatchEvent(
                    "Verse.PatchOperationReplace(/Defs/ThingDef[defName=\"Sample\"]/label)",
                    "/Sample/Patches/Sample.xml",
                    []
                )
            ),
            (
                content,
                new FailedXmlPatchEvent(
                    "Verse.PatchOperationAdd(/Defs/ThingDef[defName=\"SampleWithoutFile\"])",
                    null,
                    []
                )
            ),
        ];
        RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary._checkedThisLaunch =
            false;
        RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary.Postfix();
        await ctx.Game.FramesAsync(FramesPerAction, cancellationToken: cancellationToken);

        return new
        {
            success = true,
            mod = content.Name,
            dialogOpen = Find.WindowStack.Windows.Any(w =>
                w.GetType().Name == "VersionMismatchDialog"
            ),
        };
    }

    /// <summary>Makes coroutines and cached values fail, and uses caches.</summary>
    [Tool(
        "laboratory/use_sample_failures_and_caches",
        Description = "In the current game: fail a coroutine twice, fail the update of a cached "
            + "value, fail and then recover another one, and use two other cached values. Cache "
            + "uses are only counted while the mod health window is open, so open it first. "
            + "Failing coroutines and updates only run while ticks pass or after a few frames.",
        ResultDescription = "Returns success, and the recorded failure of the value whose update "
            + "fails and of the one whose updater throws when called."
    )]
    public static async Task<object> UseSampleFailuresAndCaches(
        IRimBridgeContext ctx,
        CancellationToken cancellationToken = default
    )
    {
        if (Current.Game == null)
        {
            return new { success = false, message = "No game is loaded." };
        }

        for (var i = 0; i < 2; i++)
        {
            _ = MultiTickCoroutineManager.StartCoroutine(Fails(), debugHandle: "Fails on purpose");
        }

        var failing = new MultiTickCachedValue<string>("old", FailingUpdate)
        {
            DebugName = "Sample failing value",
            UpdateWhileGamePaused = true,
        };
        _ = failing.DoUpdateIfNeeded();
        var throwing = new MultiTickCachedValue<string>("old", ThrowingUpdater)
        {
            DebugName = "Sample value whose updater throws when called",
            UpdateWhileGamePaused = true,
        };
        _ = throwing.DoUpdateIfNeeded();

        var attempts = 0;
        IEnumerable<IResumeCondition> FailsOnce(AnyBoxed<string?> result)
        {
            if (attempts++ == 0)
            {
                throw new InvalidOperationException("Sample failure that goes away");
            }
            result.Value = "new";
            yield break;
        }
        var recovering = new MultiTickCachedValue<string>("old", FailsOnce)
        {
            DebugName = "Sample recovering value",
            UpdateWhileGamePaused = true,
        };
        _ = recovering.DoUpdateIfNeeded();

        var often = new CachedValue<string>(() => "value", 1_000_000)
        {
            DebugName = "Sample cache used often",
        };
        for (var i = 0; i < 200; i++)
        {
            _ = often.Value;
        }
        var unnamed = new CachedValue<string>(() => "value", 1_000_000);
        for (var i = 0; i < 20; i++)
        {
            unnamed.Invalidate();
            _ = unnamed.Value;
        }

        await ctx.Game.FramesAsync(30, cancellationToken: cancellationToken);
        _ = recovering.ForceUpdate();
        await ctx.Game.FramesAsync(30, cancellationToken: cancellationToken);

        return new
        {
            success = true,
            failingValueFailure = failing.LastFailure?.Message,
            throwingUpdaterFailure = throwing.LastFailure?.Message,
        };
    }

    /// <summary>Shows sample injected fields, since no running mod has any.</summary>
    [Tool(
        "laboratory/set_sample_injected_fields",
        Description = "Show two made-up injected fields of Laboratory's mod in the health window "
            + "until the game exits, and optionally one that could not be bound.",
        ResultDescription = "Returns success and whether this RimWorld version knows the binding."
    )]
    public static object SetSampleInjectedFields(
        [ToolParameter(Description = "Record a field that could not be bound.")] bool broken = false
    )
    {
        var assembly = typeof(RunningInjectedFields).Assembly;
        var bindingIsKnown = RunningInjectedFields.Current.BindingIsKnown;
        RunningInjectedFields.Current = new(
            [
                new InjectedField(assembly, "Sample.Accessors.ThingLastUsedTick"),
                new InjectedField(assembly, "Sample.Accessors.PawnExtraData"),
            ],
            bindingIsKnown
        );
        if (broken)
        {
            DiagnosticsRegistry.Current.Record(
                new InjectedFieldNotBoundEvent(
                    "Sample.Accessors.MissingField: no field was injected into Verse.Thing.",
                    null,
                    assembly
                )
            );
        }
        return new { success = true, bindingIsKnown };
    }

    /// <summary>Registers replacements that a save with edited class names is loaded with.</summary>
    [Tool(
        "laboratory/register_sample_replacements",
        Description = "Register replacements until the game exits: class renamedClass in a save is "
            + "loaded as targetType, droppedClass isn't loaded, and a function throws for "
            + "failingClass.",
        ResultDescription = "Returns success."
    )]
    public static object RegisterSampleReplacements(
        [ToolParameter(Description = "The class name in the save.")] string renamedClass,
        [ToolParameter(Description = "The full name of the class to load it as.")]
            string targetType,
        [ToolParameter(Description = "A class name whose objects are dropped.")]
            string droppedClass,
        [ToolParameter(Description = "A class name the function throws for.")] string failingClass
    )
    {
        var type = GenTypes.GetTypeInAnyAssembly(targetType);
        if (type == null)
        {
            return new { success = false, message = $"No type {targetType}." };
        }
        CustomBackCompatibility.RegisterProvidedClassNameReplacement(renamedClass, type);
        CustomBackCompatibility.RegisterProvidedClassNameDummy(droppedClass);
        CustomBackCompatibility.RegisterCustomReplacement(
            (_, className, _) =>
                className == failingClass
                    ? throw new InvalidOperationException("Sample replacement failure")
                    : null
        );
        return new { success = true };
    }

    /// <summary>Reads back the health report that the copy button put on the clipboard.</summary>
    [Tool(
        "laboratory/read_copied_report",
        Description = "Return the clipboard's text if it is a mod health report. Any other "
            + "clipboard contents are not returned.",
        ResultDescription = "Returns success and the report."
    )]
    public static object ReadCopiedReport()
    {
        var text = GUIUtility.systemCopyBuffer;
        // A saved report has a line about when it was saved above the heading.
        var heading = text?.IndexOf("## Mod health report", StringComparison.Ordinal) ?? -1;
        return heading is >= 0 and < 200
            ? new { success = true, report = text! }
            : new { success = false, report = "The clipboard doesn't hold a health report." };
    }

    private static IEnumerable<IResumeCondition> Fails()
    {
        yield return new ResumeAfterTicks(1);
        throw new InvalidOperationException("Sample coroutine failure");
    }

    // Not an iterator, so it throws when it is called rather than when the coroutine runs.
    private static IEnumerable<IResumeCondition> ThrowingUpdater(AnyBoxed<string?> result) =>
        throw new InvalidOperationException("Sample updater failure");

    private static IEnumerable<IResumeCondition> FailingUpdate(AnyBoxed<string?> result)
    {
        yield return new ResumeAfterTicks(1);
        throw new InvalidOperationException("Sample update failure");
    }

    private static IEnumerable<IResumeCondition> StartsAnother()
    {
        var child = MultiTickCoroutineManager.StartCoroutine(
            WaitForTicks(),
            debugHandle: "Started by another"
        );
        yield return new ResumeWhenOtherCoroutineIsCompleted(child);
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
