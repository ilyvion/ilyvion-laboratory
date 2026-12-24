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

    // The format of a window's surfaceId in rimworld/get_ui_layout.
    private static string Describe(Window window) =>
        $"window:{window.ID}:{window.GetType().FullName}";
}
