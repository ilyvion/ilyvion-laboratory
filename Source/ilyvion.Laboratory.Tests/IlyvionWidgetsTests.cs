// IlyvionWidgetsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;
using Verse.Sound;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class IlyvionWidgetsTests
{
    private const float DashLength = 10f;
    private const float DashSpacing = 2f;
    private const float Tolerance = 0.01f;

    private static readonly List<(Vector2 Start, Vector2 End)> _dashes = [];

    // Skips the drawing, which only works while the game draws its UI.
    private static bool RecordDash(Vector2 start, Vector2 end)
    {
        _dashes.Add((start, end));
        return false;
    }

    private static List<(Vector2 Start, Vector2 End)> DrawDashes(Vector2 start, Vector2 end)
    {
        _dashes.Clear();
        using (
            new ScopedMethodHook(
                AccessTools.Method(
                    typeof(Widgets),
                    nameof(Widgets.DrawLine),
                    [typeof(Vector2), typeof(Vector2), typeof(Color), typeof(float)]
                ),
                prefix: new HarmonyMethod(typeof(IlyvionWidgetsTests), nameof(RecordDash))
            )
        )
        {
            IlyvionWidgets.DrawDashedLine(start, end, DashLength, Color.white, 1f, DashSpacing);
        }
        return [.. _dashes];
    }

    private static void ExpectClose(float expected, float actual, string message) =>
        Expect.IsTrue(
            Mathf.Abs(expected - actual) <= Tolerance,
            $"{message}: expected {expected}, got {actual}"
        );

    private static void ExpectEvenDashes(
        List<(Vector2 Start, Vector2 End)> dashes,
        Vector2 start,
        Vector2 end
    )
    {
        var direction = (end - start).normalized;
        var length = (dashes[0].End - dashes[0].Start).magnitude;
        ExpectClose(0f, (dashes[0].Start - start).magnitude, "Distance of the first dash");
        for (var i = 0; i < dashes.Count; i++)
        {
            var dash = dashes[i].End - dashes[i].Start;
            ExpectClose(length, dash.magnitude, $"Length of dash {i}");
            ExpectClose(length, Vector2.Dot(dash, direction), $"Dash {i} along the line");
            if (i > 0)
            {
                var gap = dashes[i].Start - dashes[i - 1].End;
                ExpectClose(DashSpacing, Vector2.Dot(gap, direction), $"Gap before dash {i}");
            }
        }
        var left = Vector2.Dot(end - dashes[^1].End, direction);
        Expect.IsTrue(
            left is >= -Tolerance and <= DashSpacing + Tolerance,
            $"The dashes reach the end, {left} left"
        );
    }

    [Test]
    public static void DashesAreSpreadEvenlyOverADiagonalLine()
    {
        var start = new Vector2(10f, 100f);
        var end = new Vector2(70f, 20f);

        var dashes = DrawDashes(start, end);

        Expect.AreEqual(8, dashes.Count, "Whole dashes that fit in a line of 100");
        ExpectEvenDashes(dashes, start, end);
    }

    [Test]
    public static void DashesGetShorterWhenFewerThanFourFit()
    {
        var start = Vector2.zero;
        var end = new Vector2(20f, 0f);

        var dashes = DrawDashes(start, end);

        Expect.GreaterThanOrEqualTo(dashes.Count, 4);
        ExpectEvenDashes(dashes, start, end);
    }

    // Lines without room for the shortest dash and its spacing used to be invisible.
    [Test]
    public static void ALineTooShortForADashIsDrawnWhole()
    {
        var start = new Vector2(5f, 5f);
        var end = new Vector2(7f, 5f);

        var dashes = DrawDashes(start, end);

        Expect.AreEqual(1, dashes.Count, "Lines drawn");
        if (dashes.Count == 1)
        {
            Expect.AreEqual(start, dashes[0].Start);
            Expect.AreEqual(end, dashes[0].End);
        }
    }

    private static readonly List<Color> _labelColors = [];

    private static bool RecordLabelColor()
    {
        _labelColors.Add(GUI.color);
        return false;
    }

    private static bool PretendMouseIsOver(ref bool __result)
    {
        __result = true;
        return false;
    }

    // The hover color makes a disabled button look clickable.
    [Test]
    public static IEnumerator ADisabledButtonWithoutBackgroundKeepsItsColorOnHover()
    {
        var textColor = new Color(0.2f, 0.4f, 0.6f);
        _labelColors.Clear();

        return DrawingWindow.RunOnce(() =>
        {
            using var label = new ScopedMethodHook(
                AccessTools.Method(
                    typeof(Widgets),
                    nameof(Widgets.Label),
                    [typeof(Rect), typeof(string)]
                ),
                prefix: new HarmonyMethod(typeof(IlyvionWidgetsTests), nameof(RecordLabelColor))
            );
            using var mouse = new ScopedMethodHook(
                AccessTools.Method(typeof(Mouse), nameof(Mouse.IsOver)),
                prefix: new HarmonyMethod(typeof(IlyvionWidgetsTests), nameof(PretendMouseIsOver))
            );

            var clicked = IlyvionWidgets.DisableableButtonText(
                new Rect(0f, 0f, 100f, 30f),
                "Label",
                drawBackground: false,
                textColor: textColor,
                enabled: false
            );

            Expect.IsFalse(clicked);
            Expect.AreEqual(1, _labelColors.Count, "Labels drawn");
            Expect.AreEqual(textColor, _labelColors[0]);
        });
    }

    private enum Sample
    {
        First,
        Second,
        Third,
        Fourth,
    }

    private enum Empty { }

    [Test]
    public static void AnEnumRowHasACellOfEqualWidthForEachValue()
    {
        List<(Rect Cell, Sample Value)> cells = [];

        IlyvionWidgets.EnumRow<Sample>(
            new Rect(10f, 20f, 200f, 30f),
            (cell, value) => cells.Add((cell, value))
        );

        Expect.AreEqual(4, cells.Count, "Cells");
        Expect.IsTrue(
            cells.SequenceEqual([
                (new Rect(10f, 20f, 50f, 30f), Sample.First),
                (new Rect(60f, 20f, 50f, 30f), Sample.Second),
                (new Rect(110f, 20f, 50f, 30f), Sample.Third),
                (new Rect(160f, 20f, 50f, 30f), Sample.Fourth),
            ]),
            $"Cells side by side in the order of the values, got {string.Join("; ", cells)}"
        );
    }

    [Test]
    public static void AnEnumRowWithoutValuesDrawsNothing()
    {
        var drawn = 0;

        IlyvionWidgets.EnumRow<Empty>(new Rect(0f, 0f, 100f, 30f), (_, _) => drawn++);

        Expect.AreEqual(0, drawn);
    }

    [Test]
    public static void GridRectsAreIndexedByRowThenColumn()
    {
        var rects = IlyvionWidgets.BuildGridRects(Vector2.zero, [10f, 20f, 30f], [5f, 15f]);

        Expect.AreEqual(2, rects.GetLength(0), "Rows");
        Expect.AreEqual(3, rects.GetLength(1), "Columns");
    }

    [Test]
    public static void GridRectsHaveTheirColumnsWidthAndRowsHeightSideBySide()
    {
        var rects = IlyvionWidgets.BuildGridRects(
            new Vector2(100f, 200f),
            [10f, 20f, 30f],
            [5f, 15f]
        );

        Expect.AreEqual(new Rect(100f, 200f, 10f, 5f), rects[0, 0]);
        Expect.AreEqual(new Rect(110f, 200f, 20f, 5f), rects[0, 1]);
        Expect.AreEqual(new Rect(130f, 200f, 30f, 5f), rects[0, 2]);
        Expect.AreEqual(new Rect(100f, 205f, 10f, 15f), rects[1, 0]);
        Expect.AreEqual(new Rect(130f, 205f, 30f, 15f), rects[1, 2]);
    }

    [Test]
    public static void GapsBetweenGridRectsDoNotChangeTheirSize()
    {
        var rects = IlyvionWidgets.BuildGridRects(
            new Vector2(100f, 200f),
            [10f, 20f, 30f],
            [5f, 15f],
            columnGap: 3f,
            rowGap: 7f
        );

        Expect.AreEqual(new Rect(100f, 200f, 10f, 5f), rects[0, 0]);
        Expect.AreEqual(new Rect(113f, 200f, 20f, 5f), rects[0, 1]);
        Expect.AreEqual(new Rect(136f, 212f, 30f, 15f), rects[1, 2]);
    }

    private static readonly Rect _toggle = new(10f, 20f, 200f, 40f);

    private static readonly List<Rect> _labels = [];
    private static readonly List<(Rect Rect, Texture Texture)> _checkboxes = [];
    private static readonly List<Rect> _clickAreas = [];
    private static readonly List<SoundDef> _sounds = [];
    private static bool _click;

    private static bool RecordLabel(Rect rect)
    {
        _labels.Add(rect);
        return false;
    }

    private static bool RecordCheckbox(Rect position, Texture image)
    {
        if (
            image == Widgets.CheckboxOnTex
            || image == Widgets.CheckboxOffTex
            || image == Widgets.CheckboxPartialTex
        )
        {
            _checkboxes.Add((position, image));
        }
        return false;
    }

    private static bool ClickButton(Rect butRect, ref bool __result)
    {
        _clickAreas.Add(butRect);
        __result = _click;
        return false;
    }

    private static bool RecordSound(SoundDef soundDef)
    {
        _sounds.Add(soundDef);
        return false;
    }

    /// <summary>
    /// Runs <paramref name="draw"/> while the game draws its UI, with everything that is drawn
    /// or played recorded, and every toggle clicked if <paramref name="click"/>.
    /// </summary>
    private static IEnumerator WithToggles(bool click, Action draw) =>
        DrawingWindow.RunOnce(() =>
        {
            _labels.Clear();
            _checkboxes.Clear();
            _clickAreas.Clear();
            _sounds.Clear();
            _click = click;
            using var label = new ScopedMethodHook(
                AccessTools.Method(
                    typeof(Widgets),
                    nameof(Widgets.Label),
                    [typeof(Rect), typeof(string)]
                ),
                prefix: new HarmonyMethod(typeof(IlyvionWidgetsTests), nameof(RecordLabel))
            );
            using var texture = new ScopedMethodHook(
                AccessTools.Method(
                    typeof(GUI),
                    nameof(GUI.DrawTexture),
                    [typeof(Rect), typeof(Texture)]
                ),
                prefix: new HarmonyMethod(typeof(IlyvionWidgetsTests), nameof(RecordCheckbox))
            );
            using var button = new ScopedMethodHook(
                AccessTools.Method(typeof(Widgets), nameof(Widgets.ButtonInvisible)),
                prefix: new HarmonyMethod(typeof(IlyvionWidgetsTests), nameof(ClickButton))
            );
            using var sound = new ScopedMethodHook(
                AccessTools.Method(typeof(SoundStarter), nameof(SoundStarter.PlayOneShotOnCamera)),
                prefix: new HarmonyMethod(typeof(IlyvionWidgetsTests), nameof(RecordSound))
            );
            draw();
        });

    [Test]
    public static IEnumerator AToggleHasItsCheckboxAtTheRightAndCanBeClickedAnywhere() =>
        WithToggles(
            click: false,
            () =>
            {
                var on = true;
                IlyvionWidgets.DrawToggle(_toggle, "Label", ref on, checkboxSize: 16f, margin: 5f);

                Expect.IsTrue(on, "Unchanged without a click");
                Expect.AreEqual(new Rect(189f, 32f, 16f, 16f), _checkboxes.Single().Rect);
                Expect.AreEqual(new Rect(15f, 20f, 169f, 40f), _labels.Single(), "Label");
                Expect.AreEqual(_toggle, _clickAreas.Single(), "Click area");
            }
        );

    [Test]
    public static IEnumerator TheLabelOfAToggleKeepsTheIconSpaceClear() =>
        WithToggles(
            click: false,
            () =>
            {
                var on = false;
                IlyvionWidgets.DrawToggle(
                    _toggle,
                    "Label",
                    ref on,
                    checkboxSize: 16f,
                    margin: 5f,
                    iconSpace: 30f
                );
                IlyvionWidgets.DrawToggle(_toggle, "Label", ref on, iconSpace: 500f);

                Expect.AreEqual(new Rect(189f, 32f, 16f, 16f), _checkboxes[0].Rect);
                Expect.AreEqual(new Rect(15f, 20f, 139f, 40f), _labels[0]);
                Expect.AreEqual(0f, _labels[1].width, "Width without room for the label");
            }
        );

    [Test]
    public static IEnumerator ClickingAToggleSwitchesIt() =>
        WithToggles(
            click: true,
            () =>
            {
                var on = false;
                IlyvionWidgets.DrawToggle(_toggle, "Label", ref on);
                Expect.IsTrue(on, "Turned on");

                IlyvionWidgets.DrawToggle(_toggle, "Label", ref on);
                Expect.IsFalse(on, "Turned off");

                Expect.IsTrue(
                    _checkboxes
                        .Select(c => c.Texture)
                        .SequenceEqual([Widgets.CheckboxOffTex, Widgets.CheckboxOnTex]),
                    "Each shows the state before the click"
                );
                Expect.IsTrue(
                    _sounds.SequenceEqual([
                        SoundDefOf.Checkbox_TurnedOn,
                        SoundDefOf.Checkbox_TurnedOff,
                    ]),
                    $"Sounds of the state after each click, got {string.Join(", ", _sounds)}"
                );
            }
        );

    [Test]
    public static IEnumerator AToggleThatIsPartlyOnIsTurnedOnByAClick()
    {
        (MultiCheckboxState State, Texture Texture, bool SetOn)[] cases =
        [
            (MultiCheckboxState.On, Widgets.CheckboxOnTex, false),
            (MultiCheckboxState.Off, Widgets.CheckboxOffTex, true),
            (MultiCheckboxState.Partial, Widgets.CheckboxPartialTex, true),
        ];
        return WithToggles(
            click: true,
            () =>
            {
                foreach (var (state, texture, setOn) in cases)
                {
                    _checkboxes.Clear();
                    _sounds.Clear();
                    List<bool> calls = [];

                    IlyvionWidgets.DrawToggle(_toggle, "Label", state, calls.Add);

                    Expect.IsTrue(_checkboxes.Single().Texture == texture, $"Texture of {state}");
                    Expect.IsTrue(calls.SequenceEqual([setOn]), $"Click on {state}");
                    Expect.IsTrue(
                        _sounds.SequenceEqual([
                            setOn ? SoundDefOf.Checkbox_TurnedOn : SoundDefOf.Checkbox_TurnedOff,
                        ]),
                        $"Sound of a click on {state}, got {string.Join(", ", _sounds)}"
                    );
                }
            }
        );
    }

    [Test]
    public static IEnumerator AToggleThatIsNotClickedDoesNotCallBack() =>
        WithToggles(
            click: false,
            () =>
            {
                var calls = 0;

                IlyvionWidgets.DrawToggle(
                    _toggle,
                    "Label",
                    MultiCheckboxState.Partial,
                    _ => calls++
                );

                Expect.AreEqual(0, calls);
                Expect.AreEqual(0, _sounds.Count, "Sounds");
            }
        );
}
