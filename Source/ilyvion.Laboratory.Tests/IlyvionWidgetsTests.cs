// IlyvionWidgetsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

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
}
