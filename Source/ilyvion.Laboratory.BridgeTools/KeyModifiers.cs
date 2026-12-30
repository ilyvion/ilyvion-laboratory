// KeyModifiers.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.BridgeTools;

/// <summary>The modifiers that Unity gives a key's event by itself.</summary>
internal static class KeyModifiers
{
    /// <summary>
    /// Gets the modifiers of a key pressed alone. Unity's text fields ignore Backspace, Delete and
    /// the keys that move the cursor without <see cref="EventModifiers.FunctionKey"/>.
    /// </summary>
    /// <param name="key">The key, or <see cref="KeyCode.None"/> for a typed character.</param>
    public static EventModifiers Of(KeyCode key) =>
        // The range is the arrows, Insert, Home, End, Page Up, Page Down and F1 to F15.
        key is KeyCode.Backspace or KeyCode.Delete or (>= KeyCode.UpArrow and <= KeyCode.F15)
            ? EventModifiers.FunctionKey
            : EventModifiers.None;
}
