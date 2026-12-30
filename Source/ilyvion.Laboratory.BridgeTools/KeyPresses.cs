// KeyPresses.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.BridgeTools;

/// <summary>Finds the key events that type a text and press a key.</summary>
internal static class KeyPresses
{
    /// <summary>Gets the events in the order in which they are sent.</summary>
    /// <param name="text">The text to type.</param>
    /// <param name="key">The key to press after it, or <see cref="KeyCode.None"/>.</param>
    /// <param name="times">How many times the key is pressed.</param>
    /// <param name="returnTypesLineBreak">
    /// Whether the engine follows the event of a Return key with one for the character '\n', which
    /// text fields then insert.
    /// </param>
    public static List<(KeyCode Key, char Character)> For(
        string text,
        KeyCode key,
        int times,
        bool returnTypesLineBreak
    )
    {
        List<(KeyCode, char)> presses = [];
        foreach (var character in text)
        {
            if (character == '\n')
            {
                Press(KeyCode.Return);
            }
            else
            {
                presses.Add((KeyCode.None, character));
            }
        }
        if (key != KeyCode.None)
        {
            for (var i = 0; i < times; i++)
            {
                Press(key);
            }
        }
        return presses;

        void Press(KeyCode pressed)
        {
            presses.Add((pressed, '\0'));
            if (returnTypesLineBreak && pressed is KeyCode.Return or KeyCode.KeypadEnter)
            {
                presses.Add((KeyCode.None, '\n'));
            }
        }
    }
}
