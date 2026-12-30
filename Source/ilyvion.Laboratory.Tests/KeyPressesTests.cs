// KeyPressesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.BridgeTools;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class KeyPressesTests
{
    [TestCase(true)]
    [TestCase(false)]
    public static void TextIsTypedAsCharactersBeforeTheKeyIsPressed(bool returnTypesLineBreak) =>
        ExpectPresses(
            [
                (KeyCode.None, 'a'),
                (KeyCode.None, 'b'),
                (KeyCode.Backspace, '\0'),
                (KeyCode.Backspace, '\0'),
            ],
            KeyPresses.For("ab", KeyCode.Backspace, 2, returnTypesLineBreak)
        );

    [Test]
    public static void WithoutAKeyOnlyTheTextIsTyped() =>
        ExpectPresses([(KeyCode.None, 'a')], KeyPresses.For("a", KeyCode.None, 3, false));

    // Return sent without the character added no line break in 1.6's multi-line text fields.
    [TestCase(KeyCode.Return)]
    [TestCase(KeyCode.KeypadEnter)]
    public static void EachReturnIsFollowedByALineBreakWhereTheEngineTypesOne(KeyCode key) =>
        ExpectPresses(
            [(key, '\0'), (KeyCode.None, '\n'), (key, '\0'), (KeyCode.None, '\n')],
            KeyPresses.For("", key, 2, returnTypesLineBreak: true)
        );

    [TestCase(KeyCode.Return)]
    [TestCase(KeyCode.KeypadEnter)]
    public static void ReturnIsASingleEventWhereTheKeyItselfAddsTheLineBreak(KeyCode key) =>
        ExpectPresses([(key, '\0')], KeyPresses.For("", key, 1, returnTypesLineBreak: false));

    // 1.7's text fields drop the character '\n'.
    [TestCase(true)]
    [TestCase(false)]
    public static void ALineBreakInTheTextPressesReturn(bool returnTypesLineBreak) =>
        ExpectPresses(
            [
                (KeyCode.None, 'a'),
                .. KeyPresses.For("", KeyCode.Return, 1, returnTypesLineBreak),
                (KeyCode.None, 'b'),
            ],
            KeyPresses.For("a\nb", KeyCode.None, 1, returnTypesLineBreak)
        );

    private static void ExpectPresses(
        List<(KeyCode Key, char Character)> expected,
        List<(KeyCode Key, char Character)> actual
    ) => Expect.AreEqual(Describe(expected), Describe(actual));

    private static string Describe(List<(KeyCode Key, char Character)> presses) =>
        string.Join(", ", presses.Select(press => $"{press.Key}/{(int)press.Character}"));
}
