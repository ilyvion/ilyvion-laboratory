// SettingInput.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UI;

/// <summary>
/// What the player is doing while a page of declared settings is drawn, which decides when they are
/// done changing a setting.
/// </summary>
/// <param name="IsMouseHeld">Whether the left mouse button is held down.</param>
/// <param name="IsTyping">Whether the current GUI event is keyboard input.</param>
/// <param name="FocusedControl">The id of the control with the keyboard focus.</param>
internal readonly record struct SettingInput(bool IsMouseHeld, bool IsTyping, int FocusedControl)
{
    /// <summary>The input of the current GUI event.</summary>
    public static SettingInput Current =>
        new(
            Input.GetMouseButton(0),
            // Pasting with a shortcut can come as a command.
            Event.current.type
                is EventType.KeyDown
                    or EventType.ExecuteCommand,
            GUIUtility.keyboardControl
        );

    /// <summary>
    /// Whether the player is done with a change they made with the input <paramref name="change"/>:
    /// they have let go of the mouse or, if they typed it, left the text field or pressed the mouse.
    /// </summary>
    public bool Finishes(SettingInput change) =>
        change.IsTyping ? IsMouseHeld || FocusedControl != change.FocusedControl : !IsMouseHeld;
}
