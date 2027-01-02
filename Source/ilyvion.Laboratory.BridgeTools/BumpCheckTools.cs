// BumpCheckTools.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

using ilyvion.Laboratory.Coroutines;
using RimBridgeServer.Sdk;

namespace ilyvion.Laboratory.BridgeTools;

/// <summary>GABS tools for states that the release check can't set up otherwise.</summary>
public sealed class BumpCheckTools
{
    private const int FramesPerAction = 2;
    private const int LongWait = 1_000_000;

    /// <summary>Has a game that writes no log file write one from now on.</summary>
    [Tool(
        "laboratory/write_log_file",
        Description = "Until the game exits, have a 1.7 game that was started with -NoFileLog write "
            + "its log file after all, in the BumpCheckLog folder of the save data folder. "
            + "Application.consoleLogPath is then that file.",
        ResultDescription = "Returns success and the log file's path."
    )]
    public static object WriteLogFile()
    {
#if v1_7_OR_GREATER
        if (Waylith.Logging.FileLog.Disabled)
        {
            if (Waylith.Runtime.WaylithRuntime.Current is not { } runtime)
            {
                return new { success = false, path = "" };
            }
            var folder = Path.Combine(GenFilePaths.SaveDataFolderPath, "BumpCheckLog");
            runtime.App.LogDataPath = folder;
            Waylith.Logging.FileLog.Disabled = false;
            Waylith.Logging.FileLog.SetDirectory(folder);
        }
        return new
        {
            success = !Waylith.Logging.FileLog.Disabled,
            path = Application.consoleLogPath,
        };
#else
        return new { success = true, path = Application.consoleLogPath };
#endif
    }

    /// <summary>Measures code in the two ways that give no times.</summary>
    [Tool(
        "laboratory/measure_sample_mistakes",
        Description = "Have Laboratory's mod measure 'Sample threaded code' with Profile on another "
            + "thread, and start measuring 'Sample forgotten code' without disposing what Profile "
            + "returned. Code is only measured while the mod health window is open, so open it first.",
        ResultDescription = "Returns success and whether code was measured."
    )]
    public static async Task<object> MeasureSampleMistakes(
        IRimBridgeContext ctx,
        CancellationToken cancellationToken = default
    )
    {
        var mod = LaboratoryMod();
        var thread = new Thread(() =>
        {
            using var _ = mod.Profile("Sample threaded code");
        });
        thread.Start();
        thread.Join();
        _ = mod.Profile("Sample forgotten code");
        await ctx.Game.FramesAsync(FramesPerAction, cancellationToken: cancellationToken);
        return new { success = true, measured = ProfilerMeter.Current != null };
    }

    /// <summary>Starts calls that run once after a delay.</summary>
    [Tool(
        "laboratory/start_sample_delayed_calls",
        Description = "In the current game, start two calls with TickCallbacks.RunAfter that wait "
            + "a very long time, one of them paused.",
        ResultDescription = "Returns success."
    )]
    public static object StartSampleDelayedCalls()
    {
        if (Current.Game == null)
        {
            return new { success = false, message = "No game is loaded." };
        }

        _ = TickCallbacks.RunAfter(LongWait, SampleDelayedCall);
        TickCallbacks.RunAfter(LongWait, SampleDelayedCall).Pause();
        return new { success = true, message = "" };
    }

    /// <summary>Fails a feature in code that a made-up other mod always replaces.</summary>
    [Tool(
        "laboratory/fail_replaced_method",
        Description = "Fail a FailureGuard of Laboratory's mod with an error from a method that a "
            + "prefix of the made-up mod sample.replacingmod always replaces. Open the health window "
            + "after.",
        ResultDescription = "Returns success."
    )]
    public static object FailReplacedMethod()
    {
        var mod = LaboratoryMod();
        _ = new Harmony("sample.replacingmod").Patch(
            ((Action)ReplacedTarget).Method,
            prefix: new HarmonyMethod(typeof(BumpCheckTools), nameof(ReplacingPrefix))
        );
        try
        {
            ReplacedTarget();
        }
        catch (InvalidOperationException e)
        {
            new FailureGuard("Sample replaced feature", mod.LogError).Fail(e);
        }
        return new { success = true };
    }

    /// <summary>Waits for the saved health report to be written, and times the frames.</summary>
    [Tool(
        "laboratory/watch_saved_report",
        Description = "Wait until a file in the HealthReports folder is written, or the seconds "
            + "have passed, and time every frame. It doesn't change the game's speed.",
        ResultDescription = "Returns success, whether and which file was written, and the times in "
            + "milliseconds of the median frame, the longest frame and the frames around the write."
    )]
    public static async Task<object> WatchSavedReport(
        IRimBridgeContext ctx,
        [ToolParameter(Description = "The most seconds to wait, up to 55.")] float seconds = 50f,
        CancellationToken cancellationToken = default
    )
    {
        var folder = Path.Combine(
            GenFilePaths.SaveDataFolderPath,
            "ilyvion.Laboratory",
            "HealthReports"
        );
        DateTime Newest()
        {
            return Directory.Exists(folder)
                ? Directory.GetFiles(folder).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty().Max()
                : default;
        }

        var before = Newest();
        var end = Time.realtimeSinceStartup + Mathf.Min(seconds, 55f);
        var last = Time.realtimeSinceStartup;
        List<float> frames = [];
        var writtenAt = -1;
        // A few more frames are timed after the write.
        while (Time.realtimeSinceStartup < end && (writtenAt < 0 || frames.Count < writtenAt + 4))
        {
            await ctx.Game.FramesAsync(1, cancellationToken: cancellationToken);
            var now = Time.realtimeSinceStartup;
            frames.Add((now - last) * 1000f);
            last = now;
            if (writtenAt < 0 && Newest() > before)
            {
                writtenAt = frames.Count - 1;
            }
        }

        var sorted = frames.OrderBy(f => f).ToList();
        return new
        {
            success = true,
            written = writtenAt >= 0
                ? Directory.GetFiles(folder).OrderByDescending(File.GetLastWriteTimeUtc).First()
                : "",
            frameCount = frames.Count,
            medianMs = sorted.Count > 0 ? sorted[sorted.Count / 2] : 0f,
            longestMs = sorted.Count > 0 ? sorted[^1] : 0f,
            aroundWriteMs = writtenAt < 0
                ? []
                : frames.Skip(Math.Max(0, writtenAt - 3)).Take(7).ToList(),
        };
    }

    /// <summary>Writes many lines to the log in one message.</summary>
    [Tool(
        "laboratory/lengthen_log",
        Description = "Log one message of many lines, which makes the log file that much longer.",
        ResultDescription = "Returns success."
    )]
    public static object LengthenLog(
        [ToolParameter(Description = "How many lines.")] int lines = 11000
    )
    {
        Log.Message(
            string.Join(
                "\n",
                Enumerable.Range(1, lines).Select(i => $"[BridgeTools] filler line {i}")
            )
        );
        return new { success = true };
    }

    /// <summary>Opens a window with a text area that Return doesn't close.</summary>
    [Tool(
        "laboratory/open_sample_text_area",
        Description = "Open a window with a multi-line text field, which Return doesn't close. "
            + "Read its text with laboratory/read_sample_text.",
        ResultDescription = "Returns success and the text field's rectangle in UI units."
    )]
    public static object OpenSampleTextArea()
    {
        _ = Find.WindowStack.TryRemove(typeof(TextAreaWindow), doCloseSound: false);
        var window = new TextAreaWindow();
        Find.WindowStack.Add(window);
        return new
        {
            success = true,
            x = window.windowRect.x + window.Padding,
            y = window.windowRect.y + window.Padding,
            width = window.windowRect.width - (2f * window.Padding),
            height = window.windowRect.height - (2f * window.Padding),
        };
    }

    /// <summary>Reads the text of the sample text area.</summary>
    [Tool(
        "laboratory/read_sample_text",
        Description = "Return the text of the window of laboratory/open_sample_text_area.",
        ResultDescription = "Returns success and the text, with line breaks written as \\n."
    )]
    public static object ReadSampleText() =>
        new
        {
            success = true,
            text = TextAreaWindow.Text.Replace("\n", "\\n", StringComparison.Ordinal),
        };

    /// <summary>Opens two confirmations, one on top of the other.</summary>
    [Tool(
        "laboratory/open_sample_confirmations",
        Description = "Open two confirmation dialogs, which Return accepts, one on top of the "
            + "other. Confirming one writes '[BridgeTools] confirmed: <name>' to the log.",
        ResultDescription = "Returns success."
    )]
    public static object OpenSampleConfirmations()
    {
        foreach (var name in new[] { "bottom", "top" })
        {
            Find.WindowStack.Add(
                Dialog_MessageBox.CreateConfirmation(
                    $"The {name} dialog",
                    () => Log.Message($"[BridgeTools] confirmed: {name}")
                )
            );
        }
        return new { success = true };
    }

    private static readonly List<string> playedSounds = [];
    private static bool recordsSounds;

    /// <summary>Lists the sounds that the game started, for a game without sound output.</summary>
    [Tool(
        "laboratory/played_sounds",
        Description = "Return the defNames of the one-shot sounds that the game started since the "
            + "last call, and forget them. The first call starts the recording.",
        ResultDescription = "Returns success and the defNames."
    )]
    public static object PlayedSounds()
    {
        if (!recordsSounds)
        {
            recordsSounds = true;
            _ = new Harmony("laboratory.bridgetools.sounds").Patch(
                AccessTools.Method(
                    typeof(Verse.Sound.SoundStarter),
                    nameof(Verse.Sound.SoundStarter.PlayOneShot)
                ) ?? throw new MissingMethodException("SoundStarter", "PlayOneShot"),
                postfix: new HarmonyMethod(typeof(BumpCheckTools), nameof(RecordSound))
            );
        }
        var sounds = playedSounds.ToList();
        playedSounds.Clear();
        return new { success = true, sounds };
    }

    private static void RecordSound(SoundDef soundDef) => playedSounds.Add(soundDef.defName);

    /// <summary>Turns dev mode on or off, which some of the health window's buttons need.</summary>
    [Tool(
        "laboratory/set_dev_mode",
        Description = "Turn the game's development mode on or off.",
        ResultDescription = "Returns success."
    )]
    public static object SetDevMode(
        [ToolParameter(Description = "Whether dev mode is on.")] bool on = true
    )
    {
        Prefs.DevMode = on;
        return new { success = true };
    }

    private sealed class TextAreaWindow : Window
    {
        public TextAreaWindow()
        {
            closeOnAccept = false;
            doCloseX = true;
            forcePause = false;
        }

        public static string Text { get; private set; } = "";

        public float Padding => Margin;

        public override Vector2 InitialSize => new(400f, 300f);

        public override void PreOpen()
        {
            base.PreOpen();
            Text = "";
        }

        public override void DoWindowContents(Rect inRect) =>
            Text = Widgets.TextArea(inRect.ContractedBy(0f, 20f), Text);
    }

    private static IlyvionMod LaboratoryMod() =>
        LoadedModManager
            .ModHandles.OfType<IlyvionMod>()
            .First(m => m.Content.PackageId == "ilyvion.laboratory");

    private static void SampleDelayedCall() { }

    [System.Runtime.CompilerServices.MethodImpl(
        System.Runtime.CompilerServices.MethodImplOptions.NoInlining
    )]
    private static void ReplacedTarget() { }

    private static bool ReplacingPrefix()
    {
        ThrowInPrefix();
        return false;
    }

    [System.Runtime.CompilerServices.MethodImpl(
        System.Runtime.CompilerServices.MethodImplOptions.NoInlining
    )]
    private static void ThrowInPrefix() =>
        throw new InvalidOperationException("Sample failure in a replaced method");
}
