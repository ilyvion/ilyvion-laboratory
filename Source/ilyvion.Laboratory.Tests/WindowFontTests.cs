// WindowFontTests.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;
using ilyvion.Laboratory.UI.ColorPicker;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// Tests that windows look the same whatever the window before them was. The game doesn't set a font
/// for a window, which starts with the one that was used last.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class WindowFontTests
{
    private static List<(string Text, GameFont Font)>? _labels;

    private static Window Make(string window) =>
        window switch
        {
            "version mismatches" => new VersionMismatchDialog(
                [],
                [new ModPages("Some mod", [])],
                _ => { }
            ),
            "turned off warnings" => new TurnedOffWarningsWindow(
                IlyvionsLaboratoryMod._mod.Settings
            ),
            "update history" => new UpdateHistoryWindow(),
            "chosen def" => new ChooseDefWindow(
                "Title",
                [new DefChoice("Some def", null, IsChosen: false, () => { })]
            ),
            "color picker" => new Dialog_ColorPicker(Color.red, _ => { }, _ => true),
            _ => throw new ArgumentOutOfRangeException(nameof(window), window, null),
        };

    // Regression guard: the text was tiny after the dev mode log window, which leaves its tiny font.
    [TestCase("version mismatches")]
    [TestCase("turned off warnings")]
    [TestCase("update history")]
    [TestCase("chosen def")]
    [TestCase("color picker")]
    public static IEnumerator AWindowDoesNotUseTheFontOfTheOneBeforeIt(string name)
    {
        using var hook = new ScopedMethodHook(
            AccessTools.Method(
                typeof(Widgets),
                nameof(Widgets.Label),
                [typeof(Rect), typeof(string)]
            ),
            prefix: new HarmonyMethod(typeof(WindowFontTests), nameof(RecordLabel))
        );
        List<(string Text, GameFont Font)> afterSmall = [];
        List<(string Text, GameFont Font)> afterTiny = [];
        yield return DrawingWindow.RunOnce(() =>
        {
            var window = Make(name);
            try
            {
                afterSmall = Draw(window, GameFont.Small);
                afterTiny = Draw(window, GameFont.Tiny);
            }
            finally
            {
                window.PostClose();
            }
        });

        Expect.IsTrue(
            afterSmall.Any(label => label.Font == GameFont.Small),
            "Has text in the normal size"
        );
        Expect.AreEqual(string.Join("\n", afterSmall), string.Join("\n", afterTiny));
    }

    private static List<(string Text, GameFont Font)> Draw(Window window, GameFont fontBefore)
    {
        using var font = GUIScope.Font(fontBefore);
        _labels = [];
        try
        {
            window.DoWindowContents(new Rect(Vector2.zero, window.InitialSize));
            return _labels;
        }
        finally
        {
            _labels = null;
        }
    }

    private static void RecordLabel(string label) =>
        _labels?.Add((label[..Math.Min(label.Length, 30)], Text.Font));
}
