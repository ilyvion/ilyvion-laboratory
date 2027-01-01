// ModifierKeysTests.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class ModifierKeysTests
{
    [TestCase(EventModifiers.Control, RuntimePlatform.OSXPlayer, ExpectedResult = true)]
    [TestCase(EventModifiers.Command, RuntimePlatform.OSXPlayer, ExpectedResult = true)]
    [TestCase(EventModifiers.Control, RuntimePlatform.WindowsPlayer, ExpectedResult = true)]
    [TestCase(EventModifiers.Control, RuntimePlatform.LinuxPlayer, ExpectedResult = true)]
    // The Windows or Super key, which the system itself uses for shortcuts.
    [TestCase(EventModifiers.Command, RuntimePlatform.WindowsPlayer, ExpectedResult = false)]
    [TestCase(EventModifiers.Command, RuntimePlatform.LinuxPlayer, ExpectedResult = false)]
    [TestCase(EventModifiers.Shift, RuntimePlatform.OSXPlayer, ExpectedResult = false)]
    [TestCase(EventModifiers.Alt, RuntimePlatform.OSXPlayer, ExpectedResult = false)]
    [TestCase(EventModifiers.None, RuntimePlatform.OSXPlayer, ExpectedResult = false)]
    public static bool CommandCountsAsControlOnlyOnMacOS(
        EventModifiers modifiers,
        RuntimePlatform platform
    ) => ModifierKeys.HasControl(modifiers, platform);

    [TestCase(RuntimePlatform.OSXPlayer, ExpectedResult = "command key")]
    [TestCase(RuntimePlatform.WindowsPlayer, ExpectedResult = "control key")]
    [TestCase(RuntimePlatform.LinuxPlayer, ExpectedResult = "control key")]
    public static string TheNameOfControlIsTranslatedAndFitsThePlatform(RuntimePlatform platform)
    {
        using StateRestorer restorer = new();
        restorer.SetTranslation("ilyvion.Laboratory.ModifierKey.Control", "control key");
        restorer.SetTranslation("ilyvion.Laboratory.ModifierKey.Command", "command key");

        return ModifierKeys.GetControlName(platform);
    }

    [TestCase(EventModifiers.None, false, false, false)]
    [TestCase(EventModifiers.Shift, true, false, false)]
    [TestCase(EventModifiers.Alt, false, true, false)]
    [TestCase(EventModifiers.Control, false, false, true)]
    [TestCase(EventModifiers.Shift | EventModifiers.Alt | EventModifiers.Control, true, true, true)]
    public static void TheKeysAreThoseOfTheCurrentEvent(
        EventModifiers modifiers,
        bool shift,
        bool alt,
        bool control
    )
    {
        var previous = Event.current;
        try
        {
            Event.current = new Event { type = EventType.MouseDown, modifiers = modifiers };

            Expect.AreEqual(shift, ModifierKeys.Shift);
            Expect.AreEqual(alt, ModifierKeys.Alt);
            Expect.AreEqual(control, ModifierKeys.Control);
        }
        finally
        {
            Event.current = previous;
        }
    }
}
