// SampleDiagnosticsTools.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;
using RimBridgeServer.Sdk;

namespace ilyvion.Laboratory.BridgeTools;

/// <summary>GABS tools that set up submenus, failing features, patches and def conversions.</summary>
public sealed class SampleDiagnosticsTools
{
    private const string OtherModId = "sample.othermod";

    private static readonly Dictionary<string, FailureGuard> guards = [];

    /// <summary>The labels of the toggles in the sample float menu that are on.</summary>
    private static readonly HashSet<string> toggledOptions = [];
    private static bool patched;

    /// <summary>Moves the pointer the game sees, without pressing a button.</summary>
    [Tool(
        "laboratory/move_pointer",
        Description = "Move the pointer that the game sees to a point on the screen, without a click, "
            + "so that hover effects and tooltips show. It stays until the physical mouse moves.",
        ResultDescription = "Returns success."
    )]
    public static object MovePointer(
        [ToolParameter(Description = "UI units from the left edge of the screen.")] float x,
        [ToolParameter(Description = "UI units from the top edge of the screen.")] float y
    )
    {
        MouseInput.MovePointer(new(x, y));
        return new { success = true };
    }

    /// <summary>Presses the left button on a slider, as a player does to move it.</summary>
    [Tool(
        "laboratory/press_slider",
        Description = "Press and release the left button on a point of one of the game's horizontal "
            + "sliders, which moves its handle there. click_screen_point doesn't move sliders.",
        ResultDescription = "Returns success."
    )]
    public static async Task<object> PressSlider(
        IRimBridgeContext ctx,
        [ToolParameter(Description = "UI units from the left edge of the screen.")] float x,
        [ToolParameter(Description = "UI units from the top edge of the screen.")] float y,
        CancellationToken cancellationToken = default
    )
    {
        MouseInput.MovePointer(new(x, y));
        MouseInput.IsDragging = true;
        try
        {
            MouseInput.Send(EventType.MouseDown, 0, new(x, y));
            await ctx.Game.FramesAsync(3, cancellationToken: cancellationToken);
        }
        finally
        {
            MouseInput.IsDragging = false;
            MouseInput.Send(EventType.MouseUp, 0, new(x, y));
        }
        await ctx.Game.FramesAsync(3, cancellationToken: cancellationToken);
        return new { success = true };
    }

    /// <summary>Opens a float menu with submenus where the pointer is.</summary>
    [Tool(
        "laboratory/open_sample_float_menu",
        Description = "Open a float menu at the pointer with plain options, a FloatSubMenu with a "
            + "nested one, a FloatSubMenu without options, dividers with and without a title, "
            + "toggles with the check mark at each side, and aligned options with an info button.",
        ResultDescription = "Returns success and the menu's rectangle in UI units."
    )]
    public static object OpenSampleFloatMenu()
    {
        static FloatMenuOption Option(string label)
        {
            return new(label, () => Log.Message($"[BridgeTools] chosen: {label}"));
        }

        static FloatMenuToggleOption Toggle(string label, ExtraPartSide side)
        {
            return new(
                label,
                () => toggledOptions.Contains(label),
                () =>
                {
                    if (!toggledOptions.Add(label))
                    {
                        _ = toggledOptions.Remove(label);
                    }
                },
                side
            );
        }
        static AlignedFloatMenuOption WithButton(string label, ExtraPartSide side)
        {
            return new(
                label,
                () => Log.Message($"[BridgeTools] chosen: {label}"),
                extraPartWidth: 30f,
                rect =>
                {
                    if (Widgets.ButtonText(rect.ContractedBy(4f), "i"))
                    {
                        Log.Message($"[BridgeTools] button of: {label}");
                    }
                    return false;
                },
                side
            );
        }

        var menu = new FloatMenu([
            Option("A plain option"),
            new FloatSubMenu(
                "A submenu",
                [
                    Option("First in the submenu"),
                    new FloatSubMenu("A nested submenu", [Option("Deep one"), Option("Deep two")]),
                    new FloatMenuDivider(),
                    Toggle("A toggle in the submenu", ExtraPartSide.Right),
                    Option("Last in the submenu"),
                ]
            ),
            new FloatSubMenu("A submenu without options", []),
            Option("Another plain option"),
            new FloatMenuDivider("Toggles"),
            Toggle("Right", ExtraPartSide.Right),
            Toggle("A longer one", ExtraPartSide.Right),
            Toggle("Left", ExtraPartSide.Left),
            new FloatMenuDivider(),
            WithButton("Button at the right", ExtraPartSide.Right),
            WithButton("Right", ExtraPartSide.Right),
            WithButton("Button at the left", ExtraPartSide.Left),
        ]);
        Find.WindowStack.Add(menu);
        return new
        {
            success = true,
            menu.windowRect.x,
            menu.windowRect.y,
            menu.windowRect.width,
            menu.windowRect.height,
        };
    }

    /// <summary>Opens a searchable float menu where the pointer is.</summary>
    [Tool(
        "laboratory/open_sample_searchable_menu",
        Description = "Open a SearchableFloatMenu at the pointer with numbered options and a "
            + "FloatSubMenu that has an option called 'Hidden treasure'.",
        ResultDescription = "Returns success and the menu's rectangle in UI units."
    )]
    public static object OpenSampleSearchableMenu(
        [ToolParameter(
            Description = "How many numbered options the menu has. The game makes the text of a menu "
                + "with more than 60 options tiny."
        )]
            int options = 40,
        [ToolParameter(Description = "Whether the search field has the focus at once.")]
            bool focusSearch = true,
        [ToolParameter(
            Description = "Text after the number of each numbered option, to make the menu wider."
        )]
            string suffix = "",
        [ToolParameter(
            Description = "How many of the first numbered options end with ' match', for a search "
                + "that finds that many."
        )]
            int matching = 0
    )
    {
        static FloatMenuOption Option(string label)
        {
            return new(label, () => Log.Message($"[BridgeTools] chosen: {label}"));
        }

        var menu = new SearchableFloatMenu([
            new FloatSubMenu("A submenu", [Option("Hidden treasure"), Option("Something else")]),
            .. Enumerable
                .Range(1, options)
                .Select(i => Option($"Option number {i}{suffix}{(i <= matching ? " match" : "")}")),
        ])
        {
            FocusSearchOnOpen = focusSearch,
        };
        Find.WindowStack.Add(menu);
        return new
        {
            success = true,
            menu.windowRect.x,
            menu.windowRect.y,
            menu.windowRect.width,
            menu.windowRect.height,
        };
    }

    /// <summary>Fails a sample feature of Laboratory's mod.</summary>
    [Tool(
        "laboratory/fail_sample_feature",
        Description = "Fail a sample feature of Laboratory's mod with a FailureGuard. The error "
            + "goes through a method that a made-up other mod patches.",
        ResultDescription = "Returns success and whether the feature is still on."
    )]
    public static object FailSampleFeature(
        [ToolParameter(Description = "The feature's name.")] string name = "Sample feature",
        [ToolParameter(Description = "How many times it fails.")] int times = 1
    )
    {
        PatchSamples();
        var mod = LoadedModManager
            .ModHandles.OfType<IlyvionMod>()
            .First(m => m.Content.PackageId == "ilyvion.laboratory");
        if (!guards.TryGetValue(name, out var guard))
        {
            guards[name] = guard = new FailureGuard(name, mod.LogError);
        }
        for (var i = 0; i < times; i++)
        {
            try
            {
                FailingTarget();
            }
            catch (InvalidOperationException e)
            {
                guard.Fail(e);
            }
        }
        return new { success = true, shouldRun = guard.ShouldRun };
    }

    /// <summary>Applies patches that the health window reports on.</summary>
    [Tool(
        "laboratory/patch_sample_methods",
        Description = "Patch a method that Laboratory patches, as another mod would. Open the "
            + "health window after.",
        ResultDescription = "Returns success."
    )]
    public static object PatchSampleMethods()
    {
        PatchSamples();
        return new { success = true };
    }

    /// <summary>Records def references as converted while the current save was loaded.</summary>
    [Tool(
        "laboratory/add_sample_def_conversions",
        Description = "Record two references to a renamed def and one to a removed def as converted "
            + "by Laboratory's mod, as loading a save would.",
        ResultDescription = "Returns success."
    )]
    public static object AddSampleDefConversions()
    {
        var conversions = BackCompatConversions.Current;
        conversions.BeginLoading();
        var renamed = new DefMigration("Steel", true, false, "ilyvion.laboratory");
        conversions.Record(typeof(ThingDef), "Sample_OldSteel", renamed);
        conversions.Record(typeof(ThingDef), "Sample_OldSteel", renamed);
        conversions.Record(
            typeof(HediffDef),
            "Sample_GoneHediff",
            new DefMigration("Sample_GoneHediff", false, true, "ilyvion.laboratory")
        );
        conversions.EndLoading();
        return new { success = true };
    }

    private static void PatchSamples()
    {
        if (patched)
        {
            return;
        }
        patched = true;

        var empty = new HarmonyMethod(typeof(SampleDiagnosticsTools), nameof(Nothing));
        var other = new Harmony(OtherModId);
        _ = other.Patch(((Action)FailingTarget).Method, postfix: empty);
        _ = other.Patch(
            AccessTools.Method(typeof(FloatMenu), "UpdateBaseColor")
                ?? throw new MissingMethodException(nameof(FloatMenu), "UpdateBaseColor"),
            postfix: empty
        );
    }

    private static void Nothing() { }

    [System.Runtime.CompilerServices.MethodImpl(
        System.Runtime.CompilerServices.MethodImplOptions.NoInlining
    )]
    private static void FailingTarget() =>
        throw new InvalidOperationException("Sample feature failure");
}
