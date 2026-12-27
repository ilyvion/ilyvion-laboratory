// Dialog_ColorPickerTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI.ColorPicker;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class Dialog_ColorPickerTests
{
    private const int PickerSize = 300;

    private static Dialog_ColorPicker Picker(Color color, Action<Color>? onChosen = null) =>
        new(color, onChosen ?? (_ => { }), _ => true);

    /// <summary>Has the saved recent colours put back when the test is done.</summary>
    internal static void RestoreRecentColors(StateRestorer restorer)
    {
        var path = RecentColors.FilePath;
        var saved = File.Exists(path) ? File.ReadAllText(path) : null;
        restorer.OnDispose(() =>
        {
            if (saved == null)
            {
                File.Delete(path);
            }
            else
            {
                File.WriteAllText(path, saved);
            }
            RecentColors.Forget();
        });
    }

    [Test]
    public static void TheGradientsStartAtTheBottomLeft()
    {
        var picker = Picker(Color.red);
        picker.CreateTextures();
        try
        {
            const int End = PickerSize - 1;
            var square = picker.SquareTexture!;
            Expect.AreEqual(PickerSize, square.width);
            Expect.AreEqual(PickerSize, square.height);
            Expect.AreEqual(Color.black, square.GetPixel(0, 0));
            Expect.AreEqual(Color.white, square.GetPixel(0, End));
            Expect.AreEqual(Color.red, square.GetPixel(End, End));
            Expect.AreEqual(Color.red, picker.HueTexture!.GetPixel(0, 0));
            Expect.AreEqual(new Color(1f, 0f, 0f, 0f), picker.OpacityTexture!.GetPixel(0, 0));
            Expect.AreEqual(Color.red, picker.OpacityTexture.GetPixel(0, End));
        }
        finally
        {
            picker.PostClose();
        }
    }

    [Test]
    public static void ChangingTheColorChangesTheTextures()
    {
        var picker = Picker(Color.red);
        picker.CreateTextures();
        try
        {
            picker.SetColor(Color.green);
            picker.CreateTextures();

            const int End = PickerSize - 1;
            Expect.AreEqual(Color.green, picker.SquareTexture!.GetPixel(End, End));
            Expect.AreEqual(new Color(0f, 1f, 0f, 0f), picker.OpacityTexture!.GetPixel(0, 0));
        }
        finally
        {
            picker.PostClose();
        }
    }

    [Test]
    public static IEnumerator ClosingDestroysTheTextures()
    {
        var picker = Picker(Color.red);
        picker.CreateTextures();
        var textures = new[] { picker.SquareTexture, picker.HueTexture, picker.OpacityTexture };

        picker.PostClose();
        // Unity destroys objects at the end of the frame.
        yield return null;
        yield return null;

        Expect.IsTrue(textures.All(texture => texture == null));
    }

    [Test]
    public static void OpeningAndApplyingDoesNotChangeTheColor()
    {
        using var restorer = new StateRestorer();
        RestoreRecentColors(restorer);
        var color = new Color(0.3337f, 0.51f, 0.1234f, 0.9f);
        Color? chosen = null;
        var picker = Picker(color, applied => chosen = applied);

        Expect.IsTrue(picker.Apply());

        Expect.AreEqual(color, chosen!.Value);
    }

    [Test]
    public static void TheHueIsKeptWhileTheColorHasNone()
    {
        var picker = Picker(Color.green);
        var hue = 1f / 3f;

        picker.SetHsv(hue, 1f, 0f);
        Expect.AreEqual(Color.black, picker.Chosen);
        picker.SetOpacity(0.5f);
        picker.CreateTextures();
        try
        {
            var corner = picker.SquareTexture!.GetPixel(PickerSize - 1, PickerSize - 1);
            Expect.IsTrue(corner.g > 0.99f && corner.r < 0.01f, $"{corner}");
        }
        finally
        {
            picker.PostClose();
        }
    }

    private static readonly List<Rect> _handles = [];

    private static void OnDrawBoxSolidWithOutline(Rect rect) => _handles.Add(rect);

    // The window clips what is drawn outside its contents.
    private static void ExpectHandlesInside(Dialog_ColorPicker picker, string message)
    {
        var contents = new Rect(Vector2.zero, picker.InitialSize - new Vector2(36f, 36f));
        _handles.Clear();
        using var hook = new ScopedMethodHook(
            AccessTools.Method(typeof(Widgets), nameof(Widgets.DrawBoxSolidWithOutline)),
            prefix: new HarmonyMethod(
                typeof(Dialog_ColorPickerTests),
                nameof(OnDrawBoxSolidWithOutline)
            )
        );

        picker.DoWindowContents(contents);

        Expect.AreEqual(3, _handles.Count, message);
        foreach (var handle in _handles)
        {
            Expect.IsTrue(
                handle.xMin >= contents.xMin
                    && handle.xMax <= contents.xMax
                    && handle.yMin >= contents.yMin
                    && handle.yMax <= contents.yMax,
                $"{message}: {handle} is inside {contents}"
            );
        }
    }

    [Test]
    public static IEnumerator TheHandlesAreNotCutOffAtTheEdges() =>
        DrawingWindow.RunOnce(() =>
        {
            var picker = Picker(Color.red);
            try
            {
                picker.SetHsv(0.5f, 0.5f, 0.5f);
                picker.SetOpacity(0.5f);
                ExpectHandlesInside(picker, "Middle");
                Expect.IsTrue(
                    _handles.All(handle => Mathf.Approximately(handle.center.y, PickerSize / 2f)),
                    "In the middle"
                );

                picker.SetHsv(0f, 0f, 0f);
                picker.SetOpacity(0f);
                ExpectHandlesInside(picker, "Lowest");

                picker.SetHsv(1f, 1f, 1f);
                picker.SetOpacity(1f);
                ExpectHandlesInside(picker, "Highest");
            }
            finally
            {
                picker.PostClose();
            }
        });

    private static string DrawField(ColorPickerField<float> field, string? typed)
    {
        _typed = typed;
        using var hook = new ScopedMethodHook(
            typeof(Widgets)
                .GetMethods()
                .Where(method => method.Name == nameof(Widgets.TextField))
                .OrderBy(method => method.GetParameters().Length)
                .First(),
            prefix: new HarmonyMethod(typeof(Dialog_ColorPickerTests), nameof(OnTextField))
        );
        field.Draw(new Rect(0f, 0f, 50f, 24f));
        return _shown;
    }

    private static string? _typed;
    private static string _shown = "";

    private static bool OnTextField(string text, ref string __result)
    {
        _shown = text;
        __result = _typed ?? text;
        return false;
    }

    [Test]
    public static IEnumerator ATypedTextIsNotReplacedWhileItIsTyped() =>
        DrawingWindow.RunOnce(() =>
        {
            var values = new List<float>();
            ColorPickerField<float> field = null!;
            field = new ColorPickerField<float>(
                "test",
                value => $"{value:0.00}",
                text => float.TryParse(text, out var value) ? value : null,
                value =>
                {
                    values.Add(value);
                    // The picker shows the new colour in all of its fields.
                    field.Show(value);
                }
            );
            field.Show(1f);

            Expect.AreEqual("1.00", DrawField(field, "0"));
            Expect.AreEqual("0", DrawField(field, "oops"));
            Expect.AreEqual("oops", DrawField(field, null), "Not valid");
            Expect.AreEqual(1, values.Count);

            field.Show(0.5f);
            Expect.AreEqual("0.50", DrawField(field, null), "Changed elsewhere");
        });

    [Test]
    public static void RecentColorsAreSavedWithTheLatestFirst()
    {
        using var restorer = new StateRestorer();
        RestoreRecentColors(restorer);
        // Without a meta header, as other mods with this picker save it.
        File.WriteAllText(
            RecentColors.FilePath,
            "<ColorPicker><RecentColors><li>RGBA(1, 0, 0, 1)</li><li>RGBA(0, 1, 0, 1)</li>"
                + "</RecentColors></ColorPicker>"
        );
        RecentColors.Forget();
        Expect.AreEqual(2, RecentColors.Colors.Count);

        RecentColors.Add(Color.green);
        RecentColors.Forget();
        Expect.IsTrue(RecentColors.Colors.SequenceEqual([Color.green, Color.red]), "Moved");

        for (var i = 0; i < 25; i++)
        {
            RecentColors.Add(new Color(0f, 0f, i / 25f));
        }
        Expect.AreEqual(20, RecentColors.Colors.Count);
    }
}
