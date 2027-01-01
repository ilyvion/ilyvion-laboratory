// ModifierKeys.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UI;

/// <summary>
/// The modifier keys that are held during <see cref="Event.current"/>, such as for Ctrl+click.
/// </summary>
/// <remarks>
/// Only use these while drawing or handling an event of the user interface. At other times, they
/// describe the last such event.
/// </remarks>
[SinceVersion(0, 40, 0)]
public static class ModifierKeys
{
    /// <summary>Whether Shift is held.</summary>
    [SinceVersion(0, 40, 0)]
    public static bool Shift => (HeldNow & EventModifiers.Shift) != 0;

    /// <summary>Whether Alt is held, which is the Option key on macOS.</summary>
    [SinceVersion(0, 40, 0)]
    public static bool Alt => (HeldNow & EventModifiers.Alt) != 0;

    /// <summary>
    /// Whether Ctrl is held. On macOS, where Ctrl+click is usually a right click, Command counts as
    /// Ctrl too.
    /// </summary>
    [SinceVersion(0, 40, 0)]
    public static bool Control => HasControl(HeldNow, UnityData.platform);

    /// <summary>
    /// The translated name of the key that players are to use for <see cref="Control"/>, for texts
    /// such as 'Ctrl+click': 'Cmd' on macOS and 'Ctrl' elsewhere.
    /// </summary>
    [SinceVersion(0, 40, 0)]
    public static string ControlName => GetControlName(UnityData.platform);

    private static EventModifiers HeldNow => Event.current?.modifiers ?? EventModifiers.None;

    internal static bool HasControl(EventModifiers modifiers, RuntimePlatform platform)
    {
        var control = IsMacOS(platform)
            ? EventModifiers.Control | EventModifiers.Command
            : EventModifiers.Control;
        return (modifiers & control) != 0;
    }

    internal static string GetControlName(RuntimePlatform platform) =>
        IsMacOS(platform) ? LanguageData.ModifierKey.Command : LanguageData.ModifierKey.Control;

    private static bool IsMacOS(RuntimePlatform platform) =>
        platform is RuntimePlatform.OSXPlayer or RuntimePlatform.OSXEditor;
}
