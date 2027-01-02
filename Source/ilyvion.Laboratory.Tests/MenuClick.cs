// MenuClick.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

/// <summary>Presses the mouse button in a menu, wherever the real mouse is.</summary>
internal sealed class MenuClick
{
    private static MenuClick? _pending;

    private readonly FloatMenu menu;
    private readonly Vector2 position;
    private EventType? result;

    private MenuClick(FloatMenu menu, Vector2 position)
    {
        this.menu = menu;
        this.position = position;
    }

    /// <summary>Clicks once, and checks that something in the menu uses the click.</summary>
    /// <param name="menu">The menu.</param>
    /// <param name="position">Where to click, from the menu's upper left corner.</param>
    public static IEnumerator Send(FloatMenu menu, Vector2 position)
    {
        // Inside a window, 1.6 and earlier ignore clicks while the real mouse is outside of it.
        using var hook = new ScopedMethodHook(
            AccessTools.Method(typeof(UIRoot), nameof(UIRoot.UIRootOnGUI)),
            postfix: new HarmonyMethod(typeof(MenuClick), nameof(RunPending))
        );
        var click = new MenuClick(menu, position);
        _pending = click;
        for (var frame = 0; frame < 300 && click.result == null; frame++)
        {
            yield return null;
        }
        _pending = null;

        Expect.IsTrue(click.result == EventType.Used, $"The click is used, got {click.result}");
    }

    private static void RunPending()
    {
        var pending = _pending;
        _pending = null;
        pending?.Run();
    }

    private void Run()
    {
        var current = Event.current;
        var hotControl = GUIUtility.hotControl;
        // Without one, 1.7 ignores clicks while the real mouse is outside of the game's window.
        GUIUtility.hotControl = int.MaxValue;
        Event.current = new Event { type = EventType.MouseDown, mousePosition = position };
        try
        {
            menu.DoWindowContents(menu.windowRect.AtZero());
            result = Event.current.type;
        }
        finally
        {
            Event.current = current;
            GUIUtility.hotControl = hotControl;
        }
    }
}
