// LaboratoryBridgeTools.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using RimBridgeServer.Sdk;

namespace ilyvion.Laboratory.BridgeTools;

/// <summary>GABS tools for checking a mod's UI in a live game.</summary>
public sealed class LaboratoryBridgeTools
{
    // One frame for the engine to handle the event, and one for the UI to react to it.
    private const int FramesPerEvent = 2;

    private static readonly string[] Buttons = ["left", "right", "middle"];

    /// <summary>Clicks a point on the screen, inside or outside a window.</summary>
    [Tool(
        "laboratory/click_screen_point",
        Description = "Click a point on the screen. For one-off clicks that no other tool can make. "
            + "Prefer a tool that does the specific thing, or one that clicks a known target. "
            + "Works anywhere: in windows, in the main menu and in the HUD. "
            + "The click goes through the engine's own input handling. It hits whatever a physical click there would hit. "
            + "The pointer stays at the point until the physical mouse moves. "
            + "Coordinates are those of screenRect in rimworld/get_ui_layout.",
        ResultDescription = "Returns success (the click was sent, not that something reacted to it), "
            + "the topmost window at the point (left out outside windows), and the windows the click opened and closed."
    )]
    public static async Task<object> ClickScreenPoint(
        IRimBridgeContext ctx,
        [ToolParameter(Description = "UI units from the left edge of the screen.")] float x,
        [ToolParameter(Description = "UI units from the top edge of the screen.")] float y,
        [ToolParameter(Description = "The mouse button: left, right or middle.")]
            string button = "left",
        CancellationToken cancellationToken = default
    )
    {
        var buttonIndex = Array.FindIndex(
            Buttons,
            name => name.Equals(button, StringComparison.OrdinalIgnoreCase)
        );
        if (buttonIndex < 0)
        {
            return new
            {
                success = false,
                message = $"Unknown button '{button}'. Use {string.Join(", ", Buttons)}.",
            };
        }
        if (x < 0 || y < 0 || x >= Verse.UI.screenWidth || y >= Verse.UI.screenHeight)
        {
            return new
            {
                success = false,
                message = $"({x}, {y}) is outside the screen, which is {Verse.UI.screenWidth} x {Verse.UI.screenHeight}.",
            };
        }

        var point = new Vector2(x, y);
        List<Window> before = [.. Find.WindowStack.Windows];
        var window = Find.WindowStack.GetWindowAt(point);

        MouseInput.Send(EventType.MouseDown, buttonIndex, point);
        try
        {
            await ctx.Game.FramesAsync(FramesPerEvent, cancellationToken: cancellationToken);
        }
        finally
        {
            // Sent even if the wait was cancelled, so that the button doesn't stay pressed.
            MouseInput.Send(EventType.MouseUp, buttonIndex, point);
        }
        await ctx.Game.FramesAsync(FramesPerEvent, cancellationToken: cancellationToken);

        List<Window> after = [.. Find.WindowStack.Windows];
        return new
        {
            success = true,
            window = window == null ? null : Describe(window),
            openedWindows = after.Except(before).Select(Describe).ToList(),
            closedWindows = before.Except(after).Select(Describe).ToList(),
        };
    }

    /// <summary>Types text or presses a key, as on the keyboard.</summary>
    [Tool(
        "laboratory/type_text",
        Description = "Type text into whatever has the keyboard focus, one character at a time, or "
            + "press a key such as Return, Backspace or Escape. It goes through the engine's own "
            + "input handling. It doesn't hold keys down, so it doesn't move the camera. A line "
            + "break in the text presses Return, which can also accept a dialog.",
        ResultDescription = "Returns success (the keys were sent, not that something reacted to "
            + "them), or an error if the key is unknown, in which case nothing is typed."
    )]
    public static async Task<object> TypeText(
        IRimBridgeContext ctx,
        [ToolParameter(Description = "The text to type.")] string text = "",
        [ToolParameter(Description = "A UnityEngine.KeyCode to press after the text.")]
            string key = "",
        [ToolParameter(Description = "How many times the key is pressed.")] int times = 1,
        CancellationToken cancellationToken = default
    )
    {
        var keyCode = KeyCode.None;
        if (key.Length > 0 && !Enum.TryParse(key, ignoreCase: true, out keyCode))
        {
            return new { success = false, message = $"Unknown key '{key}'. Nothing was typed." };
        }

        var presses = KeyPresses.For(text, keyCode, times, MouseInput.ReturnTypesLineBreak);
        foreach (var (pressedKey, character) in presses)
        {
            MouseInput.SendKey(pressedKey, character);
        }
        await ctx.Game.FramesAsync(
            presses.Count + FramesPerEvent,
            cancellationToken: cancellationToken
        );
        return new { success = true };
    }

    /// <summary>Shows one update with the given text in the main menu's update popup.</summary>
    [Tool(
        "laboratory/show_update_notification",
        Description = "Show one update with the given Markdown text in the main menu's update notifications, with its details open. "
            + "It replaces the real updates until the game restarts or the list is recomputed. Nothing is saved. "
            + "Don't mark it as read: that saves its key in the settings.",
        ResultDescription = "Returns success and the rectangle of the details panel, in UI units."
    )]
    public static async Task<object> ShowUpdateNotification(
        IRimBridgeContext ctx,
        [ToolParameter(Description = "The update's text, as Markdown.")] string markdown,
        CancellationToken cancellationToken = default
    )
    {
        if (Current.ProgramState != ProgramState.Entry)
        {
            return new { success = false, message = "The game isn't at the main menu." };
        }
        if (!UpdateNotifications.ShowModUpdates)
        {
            return new
            {
                success = false,
                message = "Update notifications are turned off in Laboratory's settings.",
            };
        }
        if (Verse.UI.screenWidth < 1366 || Verse.UI.screenHeight < 768)
        {
            return new
            {
                success = false,
                message = $"The popup needs 1366 x 768 UI units; the screen is {Verse.UI.screenWidth} x {Verse.UI.screenHeight}.",
            };
        }

        var entry = new UpdateEntry(
            "laboratory-bridge-tools-sample",
            "Sample update",
            DateTime.Today,
            null,
            [new UpdateContentItem { text = markdown }],
            null,
            null,
            false
        );
        UpdateNotifications.HiddenForNow = false;
        UpdateNotifications.AllUpdatesCached = [entry];
        UpdateNotifications._selectedUpdate = entry;
        await ctx.Game.FramesAsync(FramesPerEvent, cancellationToken: cancellationToken);

        return new
        {
            success = true,
            panel = new
            {
                x = 316,
                y = Verse.UI.screenHeight - 620,
                width = 500,
                height = 500,
            },
        };
    }

    /// <summary>Opens a window with a tab view of numbered tabs.</summary>
    [Tool(
        "laboratory/open_tab_view",
        Description = "Open a window with a TabView of numbered tabs, one of them selected. "
            + "It closes the window from an earlier call.",
        ResultDescription = "Returns success, the window's surfaceId for rimworld/get_ui_layout, and its rectangle in UI units."
    )]
    public static async Task<object> OpenTabView(
        IRimBridgeContext ctx,
        [ToolParameter(Description = "The number of tabs.")] int tabCount = 7,
        [ToolParameter(Description = "The most tabs in a row.")] int maxTabsPerRow = 3,
        [ToolParameter(Description = "The number of the selected tab, from 1.")]
            int selectedTab = 1,
        CancellationToken cancellationToken = default
    )
    {
        if (tabCount < 1 || maxTabsPerRow < 1 || selectedTab < 1 || selectedTab > tabCount)
        {
            return new
            {
                success = false,
                message = "tabCount and maxTabsPerRow must be at least 1, and selectedTab from 1 to tabCount.",
            };
        }

        _ = Find.WindowStack.TryRemove(typeof(TabViewWindow), doCloseSound: false);
        var window = new TabViewWindow(tabCount, maxTabsPerRow, selectedTab);
        Find.WindowStack.Add(window);
        await ctx.Game.FramesAsync(FramesPerEvent, cancellationToken: cancellationToken);

        return new
        {
            success = true,
            window = Describe(window),
            rect = new
            {
                window.windowRect.x,
                window.windowRect.y,
                window.windowRect.width,
                window.windowRect.height,
            },
        };
    }

    // The format of a window's surfaceId in rimworld/get_ui_layout.
    private static string Describe(Window window) =>
        $"window:{window.ID}:{window.GetType().FullName}";
}
