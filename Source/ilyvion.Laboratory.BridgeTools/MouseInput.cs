// MouseInput.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if v1_7_OR_GREATER
using RimWorldWaylith.Imgui;
#else
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;
#endif

namespace ilyvion.Laboratory.BridgeTools;

/// <summary>
/// Sends mouse button and key events through the engine's own input handling, so they reach windows,
/// nested groups and everything outside windows the way physical input does. The game sees the
/// pointer at the last mouse event's position until the physical mouse moves.
/// </summary>
internal static class MouseInput
{
    private sealed class PendingEvent(EventType type, int button, Vector2 position)
    {
        public EventType Type => type;
        public int Button => button;
        public Vector2 Position => position;
    }

    private static readonly Queue<(KeyCode Key, char Character)> PendingKeys = new();

    /// <summary>Sends a key press, which the engine handles in the next frame.</summary>
    /// <param name="key">The key, or <see cref="KeyCode.None"/> to type a character.</param>
    /// <param name="character">The typed character, or '\0' for a key.</param>
    public static void SendKey(KeyCode key, char character)
    {
        Hook();
        PendingKeys.Enqueue((key, character));
    }

    private static readonly Queue<PendingEvent> Pending = new();
    private static bool hooked;

    private static Vector2? pointer;
    private static Vector3 physicalPosition;

    /// <summary>Sends an event, which the engine handles in the next frame.</summary>
    /// <param name="type">Mouse down or mouse up.</param>
    /// <param name="button">0 is left, 1 is right and 2 is middle.</param>
    /// <param name="position">UI units from the top left corner of the screen.</param>
    public static void Send(EventType type, int button, Vector2 position)
    {
        Hook();
        Pending.Enqueue(new(type, button, position));
    }

    /// <summary>Moves the pointer the game sees, until the physical mouse moves.</summary>
    /// <param name="position">UI units from the top left corner of the screen.</param>
    public static void MovePointer(Vector2 position)
    {
        Hook();
        pointer = position;
        physicalPosition = Input.mousePosition;
    }

    /// <summary>
    /// Whether to report that the left button is held to the game's drag check, which on Linux asks
    /// for the physical mouse.
    /// </summary>
    public static bool IsDragging { get; set; }

    private static bool ReportDrag(ref bool __result)
    {
        if (!IsDragging)
        {
            return true;
        }

        __result = true;
        return false;
    }

    private static void Hook()
    {
        if (hooked)
        {
            return;
        }

        var harmony = new Harmony("ilyvion.Laboratory.BridgeTools");
        _ = harmony.Patch(
            AccessTools.PropertyGetter(typeof(Verse.UI), nameof(Verse.UI.MousePositionOnUI))
                ?? throw new MissingMethodException(
                    nameof(Verse.UI),
                    nameof(Verse.UI.MousePositionOnUI)
                ),
            prefix: new HarmonyMethod(typeof(MouseInput), nameof(UsePointerOnUI))
        );
        _ = harmony.Patch(
            AccessTools.Method(typeof(UnityGUIBugsFixer), nameof(UnityGUIBugsFixer.MouseDrag))
                ?? throw new MissingMethodException(
                    nameof(UnityGUIBugsFixer),
                    nameof(UnityGUIBugsFixer.MouseDrag)
                ),
            prefix: new HarmonyMethod(typeof(MouseInput), nameof(ReportDrag))
        );
        HookEngine(harmony);
        hooked = true;
    }

    private static PendingEvent TakePending()
    {
        var pending = Pending.Dequeue();
        pointer = pending.Position;
        physicalPosition = Input.mousePosition;
        return pending;
    }

    private static bool TryGetPointer(out Vector2 position)
    {
        if (pointer != null && Input.mousePosition != physicalPosition)
        {
            pointer = null;
        }

        position = pointer.GetValueOrDefault();
        return pointer != null;
    }

    // On Linux, 1.6's UnityGUIBugsFixer sets the event's position from this property whenever a group
    // or scroll view begins or ends.
    private static bool UsePointerOnUI(ref Vector2 __result)
    {
        if (!TryGetPointer(out var position))
        {
            return true;
        }

        __result = new(position.x, Verse.UI.screenHeight - position.y);
        return false;
    }

#if v1_7_OR_GREATER
    /// <summary>Whether a Return key is followed by an event for the character '\n'.</summary>
    public const bool ReturnTypesLineBreak = false;

    private static void HookEngine(Harmony harmony)
    {
        // Called in every input phase, right after the physical mouse's events.
        _ = harmony.Patch(
            AccessTools.Method(typeof(ImguiDispatch), nameof(ImguiDispatch.DispatchKeyboard))
                ?? throw new MissingMethodException(
                    nameof(ImguiDispatch),
                    nameof(ImguiDispatch.DispatchKeyboard)
                ),
            prefix: new HarmonyMethod(typeof(MouseInput), nameof(DispatchPending))
        );
        _ = harmony.Patch(
            AccessTools.Method(typeof(ImguiDispatch), nameof(ImguiDispatch.Dispatch))
                ?? throw new MissingMethodException(
                    nameof(ImguiDispatch),
                    nameof(ImguiDispatch.Dispatch)
                ),
            prefix: new HarmonyMethod(typeof(MouseInput), nameof(UsePointerInPass))
        );
    }

    private static void DispatchPending(ImguiDispatch __instance, Vector2 physMouse)
    {
        // One key in each phase, as when typing, so that the UI is drawn in between.
        if (PendingKeys.Count > 0)
        {
            var (key, character) = PendingKeys.Dequeue();
            __instance.RunKeyPass(key, character, physMouse, EventModifiers.None);
        }
        while (Pending.Count > 0)
        {
            var pending = TakePending();
            __instance.RunInputPass(
                pending.Type,
                pending.Button,
                pending.Position * Prefs.UIScale,
                EventModifiers.None
            );
            if (pending.Type == EventType.MouseUp && pending.Button == 0)
            {
                // The engine does this after a physical left button's mouse up too.
                GUIUtility.hotControl = 0;
            }
        }
    }

    private static void UsePointerInPass(ref Vector2 physMouse)
    {
        if (TryGetPointer(out var position))
        {
            physMouse = position * Prefs.UIScale;
        }
    }
#else
    /// <summary>Whether a Return key is followed by an event for the character '\n'.</summary>
    public const bool ReturnTypesLineBreak = true;

    // Unity discards events queued at any other point of the frame than right before it sends them.
    private static void HookEngine(Harmony _)
    {
        var loop = PlayerLoop.GetCurrentPlayerLoop();
        var preUpdate = Array.FindIndex(
            loop.subSystemList,
            system => system.type == typeof(PreUpdate)
        );
        var systems = loop.subSystemList[preUpdate].subSystemList.ToList();
        var send = systems.FindIndex(system =>
            system.type == typeof(PreUpdate.IMGUISendQueuedEvents)
        );
        systems.Insert(send, new() { type = typeof(MouseInput), updateDelegate = QueuePending });
        loop.subSystemList[preUpdate].subSystemList = [.. systems];
        PlayerLoop.SetPlayerLoop(loop);
    }

    private static void QueuePending()
    {
        if (PendingKeys.Count > 0)
        {
            var (key, character) = PendingKeys.Dequeue();
            Event.QueueEvent(
                new Event
                {
                    type = EventType.KeyDown,
                    keyCode = key,
                    character = character,
                    modifiers = KeyModifiers.Of(key),
                }
            );
        }
        if (Pending.Count == 0)
        {
            return;
        }

        var pending = TakePending();
        Event.QueueEvent(
            new Event
            {
                type = pending.Type,
                button = pending.Button,
                mousePosition = pending.Position * Prefs.UIScale,
                clickCount = 1,
            }
        );
    }
#endif
}
