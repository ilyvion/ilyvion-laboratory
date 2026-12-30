// KeyModifiersTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.BridgeTools;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class KeyModifiersTests
{
    // Backspace sent without the modifier deleted nothing in 1.6's text fields.
    [TestCase(KeyCode.Backspace)]
    [TestCase(KeyCode.Delete)]
    [TestCase(KeyCode.UpArrow)]
    [TestCase(KeyCode.DownArrow)]
    [TestCase(KeyCode.LeftArrow)]
    [TestCase(KeyCode.RightArrow)]
    [TestCase(KeyCode.Insert)]
    [TestCase(KeyCode.Home)]
    [TestCase(KeyCode.End)]
    [TestCase(KeyCode.PageUp)]
    [TestCase(KeyCode.PageDown)]
    [TestCase(KeyCode.F1)]
    [TestCase(KeyCode.F15)]
    public static void EditingAndFunctionKeysHaveTheFunctionKeyModifier(KeyCode key) =>
        Expect.AreEqual(EventModifiers.FunctionKey, KeyModifiers.Of(key));

    [TestCase(KeyCode.None)]
    [TestCase(KeyCode.Return)]
    [TestCase(KeyCode.KeypadEnter)]
    [TestCase(KeyCode.Escape)]
    [TestCase(KeyCode.Tab)]
    [TestCase(KeyCode.Space)]
    [TestCase(KeyCode.A)]
    public static void OtherKeysAndTypedCharactersHaveNoModifier(KeyCode key) =>
        Expect.AreEqual(EventModifiers.None, KeyModifiers.Of(key));
}
