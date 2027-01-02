// SampleModderTools.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;
using RimBridgeServer.Sdk;

namespace ilyvion.Laboratory.BridgeTools;

/// <summary>GABS tools that do what a mod using Laboratory would do.</summary>
public sealed class SampleModderTools
{
    private const string TerrainName = "BridgeTools_Terrain";

    private static readonly Dictionary<string, FailureGuard> guards = [];
    private static bool replaced;
    private static bool logsQuitting;

    /// <summary>Opens a window with sample widgets.</summary>
    [Tool(
        "laboratory/open_sample_widgets",
        Description = "Open a draggable window with an EnumRow, DrawToggle rows, FillableBars and a "
            + "CullingScrollList of 100 rows. It closes the window from an earlier call.",
        ResultDescription = "Returns success."
    )]
    public static object OpenSampleWidgets()
    {
        _ = Find.WindowStack.TryRemove(typeof(WidgetsWindow), doCloseSound: false);
        Find.WindowStack.Add(new WidgetsWindow());
        return new { success = true };
    }

    /// <summary>Fails a feature of Laboratory's mod in a method of another mod.</summary>
    [Tool(
        "laboratory/fail_feature_in_mod",
        Description = "Call a static method of another mod with null or default arguments, so that "
            + "it throws, and fail a FailureGuard of Laboratory's mod with the exception.",
        ResultDescription = "Returns success and the exception, or an error if nothing was thrown."
    )]
    public static object FailFeatureInMod(
        [ToolParameter(Description = "The full name of the type.")] string typeName,
        [ToolParameter(Description = "The name of a static method with that only one overload.")]
            string methodName,
        [ToolParameter(Description = "The feature's name.")] string feature = "Feature in other mod"
    )
    {
        var method = GenTypes.GetTypeInAnyAssembly(typeName) is { } type
            ? AccessTools.Method(type, methodName)
            : null;
        if (method is not { IsStatic: true })
        {
            return new { success = false, message = $"No static method {typeName}.{methodName}." };
        }

        var arguments = method
            .GetParameters()
            .Select(p =>
                p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null
            )
            .ToArray();
        try
        {
            _ = method.Invoke(null, arguments);
        }
        catch (TargetInvocationException e) when (e.InnerException != null)
        {
            var mod = LoadedModManager
                .ModHandles.OfType<IlyvionMod>()
                .First(m => m.Content.PackageId == "ilyvion.laboratory");
            if (!guards.TryGetValue(feature, out var guard))
            {
                guards[feature] = guard = new FailureGuard(feature, mod.LogError);
            }
            guard.Fail(e.InnerException);
            return new { success = true, message = e.InnerException.ToString() };
        }
        return new { success = false, message = "The method didn't throw." };
    }

    /// <summary>Binds an integration that needs a type which the other mod doesn't have.</summary>
    [Tool(
        "laboratory/bind_sample_integration",
        Description = "Have Laboratory's mod call BindIntegration on an active mod and require a "
            + "type that it doesn't have, which turns the integration off. Open the health window "
            + "after.",
        ResultDescription = "Returns success and the integration's status."
    )]
    public static object BindSampleIntegration(
        [ToolParameter(Description = "Package id of an active mod.")]
            string packageId = "ilyvion.debugassistance"
    )
    {
        var mod = LoadedModManager
            .ModHandles.OfType<IlyvionMod>()
            .First(m => m.Content.PackageId == "ilyvion.laboratory");
        var integration = mod.BindIntegration(
            packageId,
            members => _ = members.RequireType("Sample.MissingType")
        );
        return new { success = true, status = integration.Status.ToString() };
    }

    /// <summary>Adds a prefix that always skips a method which Laboratory patches.</summary>
    [Tool(
        "laboratory/replace_sample_method",
        Description = "Patch FloatMenu.UpdateBaseColor, which Laboratory patches, with a prefix "
            + "that always returns false, as another mod would. Float menus no longer fade until "
            + "the game exits. Open the health window after.",
        ResultDescription = "Returns success."
    )]
    public static object ReplaceSampleMethod()
    {
        if (!replaced)
        {
            replaced = true;
            _ = new Harmony("sample.replacingmod").Patch(
                AccessTools.Method(typeof(FloatMenu), "UpdateBaseColor")
                    ?? throw new MissingMethodException(nameof(FloatMenu), "UpdateBaseColor"),
                prefix: new HarmonyMethod(typeof(SampleModderTools), nameof(Skip))
            );
        }
        return new { success = true };
    }

    /// <summary>Changes the text of copied settings, as a player with a text editor would.</summary>
    [Tool(
        "laboratory/edit_copied_settings",
        Description = "If the clipboard holds copied sample settings, replace a part of the text. "
            + "With setText, put that text on the clipboard instead. Other clipboard contents are "
            + "never returned.",
        ResultDescription = "Returns success and the copied settings after the change."
    )]
    public static object EditCopiedSettings(
        [ToolParameter(Description = "The text to replace.")] string find = "",
        [ToolParameter(Description = "The text to put there.")] string replace = "",
        [ToolParameter(Description = "Text that replaces the whole clipboard.")] string setText = ""
    )
    {
        if (setText.Length > 0)
        {
            GUIUtility.systemCopyBuffer = setText;
            return new { success = true, text = setText };
        }
        var text = GUIUtility.systemCopyBuffer;
        if (text?.Contains("SampleSettings", StringComparison.Ordinal) != true)
        {
            return new { success = false, text = "The clipboard doesn't hold sample settings." };
        }
        if (find.Length > 0)
        {
            if (!text.Contains(find, StringComparison.Ordinal))
            {
                return new { success = false, text };
            }
            text = text.Replace(find, replace, StringComparison.Ordinal);
            GUIUtility.systemCopyBuffer = text;
        }
        return new { success = true, text };
    }

    /// <summary>Creates a terrain def in code, as a mod would, and uses it on the map.</summary>
    [Tool(
        "laboratory/sample_terrain",
        Description = "Create a TerrainDef in code if it isn't there, and give it a short hash with "
            + "GiveShortHash. It lasts until the game exits, so call this again before loading a "
            + "save that has it. With lay, put it on 3 x 3 cells at the middle of the map.",
        ResultDescription = "Returns success, the def's short hash and the terrain of the cells."
    )]
    public static object SampleTerrain(
        [ToolParameter(Description = "Put the terrain on the cells.")] bool lay = false
    )
    {
        var def = DefDatabase<TerrainDef>.GetNamedSilentFail(TerrainName);
        if (def == null)
        {
            def = Gen.MemberwiseClone(TerrainDefOf.Concrete);
            def.defName = TerrainName;
            def.label = "bridge sample terrain";
            DefDatabase<TerrainDef>.Add(def);
            def.GiveShortHash();
            // The game sizes these by the terrain defs that there were when it loaded.
            WealthWatcher.ResetStaticData();
        }

        var map = Find.CurrentMap;
        List<string> cells = [];
        if (map != null)
        {
            foreach (var cell in CellRect.CenteredOn(map.Center, 1))
            {
                if (lay)
                {
                    map.terrainGrid.SetTerrain(cell, def);
                }
                cells.Add(map.terrainGrid.TerrainAt(cell).defName);
            }
        }
        return new
        {
            success = true,
            shortHash = (int)def.shortHash,
            foundByShortHash = DefDatabase<TerrainDef>.GetByShortHash(def.shortHash) == def,
            center = map?.Center.ToString(),
            cells,
        };
    }

    /// <summary>Runs code that is measured in every frame, as a mod's patches or windows would.</summary>
    [Tool(
        "laboratory/run_sample_profiled_code",
        Description = "For a number of frames, have Laboratory's mod run code that it measures with "
            + "Profile: 'Sample outer code' once per frame, which runs 'Sample inner code' 10 times. "
            + "Code is only measured while the mod health window is open, so open it first.",
        ResultDescription = "Returns success and whether the code was measured."
    )]
    public static async Task<object> RunSampleProfiledCode(
        IRimBridgeContext ctx,
        [ToolParameter(Description = "How many frames to run the code in.")] int frames = 120,
        CancellationToken cancellationToken = default
    )
    {
        var mod = LoadedModManager
            .ModHandles.OfType<IlyvionMod>()
            .First(m => m.Content.PackageId == "ilyvion.laboratory");
        for (var i = 0; i < frames; i++)
        {
            RunProfiled(mod);
            await ctx.Game.FramesAsync(1, cancellationToken: cancellationToken);
        }
        return new { success = true, measured = ProfilerMeter.Current != null };
    }

    /// <summary>Has sample callbacks write to the log when the game closes.</summary>
    [Tool(
        "laboratory/log_quitting",
        Description = "When the game closes, a handler of GameLifecycle.Quitting that throws, one "
            + "that writes '[BridgeTools] quitting' to the log, and a waiting Debouncer with "
            + "RunsWhenQuitting that writes '[BridgeTools] debounced' run. A Debouncer without it "
            + "would write '[BridgeTools] LOST ACTION RAN'. Close the game after, and read its log.",
        ResultDescription = "Returns success."
    )]
    public static object LogQuitting()
    {
        if (!logsQuitting)
        {
            logsQuitting = true;
            GameLifecycle.Quitting += ThrowWhenQuitting;
            GameLifecycle.Quitting += () =>
                Log.Message(
                    $"[BridgeTools] quitting, main thread: {UnityData.IsInMainThread}, "
                        + $"game: {Current.Game != null}"
                );
        }
        new Debouncer(() => Log.Message("[BridgeTools] debounced"), delaySeconds: 100000f)
        {
            RunsWhenQuitting = true,
        }.Request();
        new Debouncer(
            () => Log.Message("[BridgeTools] LOST ACTION RAN"),
            delaySeconds: 100000f
        ).Request();
        return new { success = true };
    }

    /// <summary>Clicks after the tool call has ended, for a click that closes the game.</summary>
    /// <remarks>A tool call still waiting when the game closes hangs RimWorld 1.6 on exit.</remarks>
    [Tool(
        "laboratory/click_screen_point_later",
        Description = "Left click a point on the screen two seconds after this call has returned. "
            + "For a button that closes the game: RimWorld 1.6 hangs on exit while a tool call "
            + "is still waiting.",
        ResultDescription = "Returns success."
    )]
    public static object ClickScreenPointLater(
        [ToolParameter(Description = "UI units from the left edge of the screen.")] float x,
        [ToolParameter(Description = "UI units from the top edge of the screen.")] float y
    )
    {
        var point = new UnityEngine.Vector2(x, y);
        new Debouncer(
            () =>
            {
                Log.Message("[BridgeTools] clicking");
                MouseInput.Send(UnityEngine.EventType.MouseDown, 0, point);
            },
            delaySeconds: 2f
        ).Request();
        new Debouncer(
            () => MouseInput.Send(UnityEngine.EventType.MouseUp, 0, point),
            delaySeconds: 2.5f
        ).Request();
        return new { success = true };
    }

    /// <summary>Lets the upload buttons work in a game that writes no log file.</summary>
    [Tool(
        "laboratory/pretend_log_file_is_written",
        Description = "Until the game exits, treat the game as writing its log file, which it "
            + "doesn't with -NoFileLog, as under GABS on 1.7. 'Upload with log' can then be "
            + "clicked. Close the other mod's window without uploading: there is no log file.",
        ResultDescription = "Returns success."
    )]
    public static object PretendLogFileIsWritten()
    {
        ilyvion.LaboratoryMod.LogPublisher.IsLogFileWritten = () => true;
        return new { success = true };
    }

    private static int widthReads;
    private static bool infixesApplied;

    /// <summary>Applies infix patches as a mod would, and reports what they do.</summary>
    [Tool(
        "laboratory/apply_sample_infixes",
        Description = "Apply HarmonyInfix patches with the Harmony id sample.infixmod: a prefix, a "
            + "postfix with HarmonyOuter and a finalizer on calls in sample methods, and a postfix "
            + "on a property read in FloatMenu.UpdateBaseColor. Call again to see how often the "
            + "last one has run.",
        ResultDescription = "Returns success, the results of the sample methods (1121 and -1 when "
            + "patched) and how many times the FloatMenu infix has run."
    )]
    public static object ApplySampleInfixes()
    {
        if (!infixesApplied)
        {
            var harmony = new Harmony("sample.infixmod");
            _ = harmony.CreateClassProcessor(typeof(SumInfixes)).Patch();
            _ = harmony.CreateClassProcessor(typeof(RecoverInfixes)).Patch();
            _ = harmony.CreateClassProcessor(typeof(FloatMenuInfixes)).Patch();
            infixesApplied = true;
        }
        return new
        {
            success = true,
            sum = SampleSum(1000),
            recovered = SampleRecover(),
            widthReads,
        };
    }

    /// <summary>Logs an exception from a method, as a mod's error handling would.</summary>
    [Tool(
        "laboratory/log_exception",
        Description = "Call a static method with null or default arguments, and log what it throws "
            + "with LogException of Laboratory's mod. Without a type, list the static methods that "
            + "have patches, with the Harmony ids of the patches.",
        ResultDescription = "Returns success and the exception or the list."
    )]
    public static object LogExceptionOfMethod(
        [ToolParameter(Description = "The full name of the type.")] string typeName = "",
        [ToolParameter(Description = "The name of a static method with that only one overload.")]
            string methodName = ""
    )
    {
        if (typeName.Length == 0)
        {
            return new
            {
                success = true,
                methods = Harmony
                    .GetAllPatchedMethods()
                    .Where(m => m.IsStatic)
                    .Select(m =>
                        $"{m.DeclaringType?.FullName}|{m.Name}|"
                        + string.Join(",", Harmony.GetPatchInfo(m)?.Owners.ToArray() ?? [])
                    )
                    .ToList(),
            };
        }

        var method = GenTypes.GetTypeInAnyAssembly(typeName) is { } type
            ? AccessTools.Method(type, methodName)
            : null;
        if (method is not { IsStatic: true })
        {
            return new { success = false, message = $"No static method {typeName}.{methodName}." };
        }

        var arguments = method
            .GetParameters()
            .Select(p =>
                p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null
            )
            .ToArray();
        try
        {
            _ = method.Invoke(null, arguments);
        }
        catch (TargetInvocationException e) when (e.InnerException != null)
        {
            LoadedModManager
                .ModHandles.OfType<IlyvionMod>()
                .First(m => m.Content.PackageId == "ilyvion.laboratory")
                .LogException("Sample error logged by a tool", e.InnerException);
            return new { success = true, message = e.InnerException.ToString() };
        }
        return new { success = false, message = "The method didn't throw." };
    }

    [System.Runtime.CompilerServices.MethodImpl(
        System.Runtime.CompilerServices.MethodImplOptions.NoInlining
    )]
    private static int SampleSum(int offset) => SampleAdd(1, 2) + offset;

    [System.Runtime.CompilerServices.MethodImpl(
        System.Runtime.CompilerServices.MethodImplOptions.NoInlining
    )]
    private static int SampleAdd(int a, int b) => a + b;

    [System.Runtime.CompilerServices.MethodImpl(
        System.Runtime.CompilerServices.MethodImplOptions.NoInlining
    )]
    private static int SampleRecover() => SampleThrow();

    [System.Runtime.CompilerServices.MethodImpl(
        System.Runtime.CompilerServices.MethodImplOptions.NoInlining
    )]
    private static int SampleThrow() => throw new InvalidOperationException("Sample inner failure");

    // Harmony calls the patch methods.
#pragma warning disable IDE0051
    [HarmonyPatch(typeof(SampleModderTools), nameof(SampleSum))]
    private static class SumInfixes
    {
        [HarmonyPrefix]
        [HarmonyInfix(typeof(SampleModderTools), nameof(SampleAdd))]
        private static void Prefix(ref int b) => b *= 10;

        [HarmonyPostfix]
        [HarmonyInfix(typeof(SampleModderTools), nameof(SampleAdd))]
        private static void Postfix(ref int __result, [HarmonyOuter] int offset) =>
            __result += offset / 10;
    }

    [HarmonyPatch(typeof(SampleModderTools), nameof(SampleRecover))]
    private static class RecoverInfixes
    {
        [HarmonyFinalizer]
        [HarmonyInfix(typeof(SampleModderTools), nameof(SampleThrow))]
        private static Exception? Finalizer(Exception? __exception, ref int __result)
        {
            if (__exception != null)
            {
                __result = -1;
            }
            return null;
        }
    }

    [HarmonyPatch(typeof(FloatMenu), "UpdateBaseColor")]
    private static class FloatMenuInfixes
    {
        [HarmonyPostfix]
        [HarmonyInfix(typeof(FloatMenu), "TotalWidth", InnerTargetKind.Getter)]
        private static void Postfix() => widthReads++;
    }
#pragma warning restore IDE0051

    private static void ThrowWhenQuitting() =>
        throw new InvalidOperationException("Sample failure when quitting");

    private static void RunProfiled(IlyvionMod mod)
    {
        using var outer = mod.Profile("Sample outer code");
        for (var i = 0; i < 10; i++)
        {
            using var inner = mod.Profile("Sample inner code");
            Thread.SpinWait(1000);
        }
    }

    private static bool Skip() => false;
}
