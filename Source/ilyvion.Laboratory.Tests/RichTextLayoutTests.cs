// RichTextLayoutTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class RichTextLayoutTests
{
    private const float Tolerance = 2f;

    private static List<Rect> SpanRects(Rect rect, string text, string span, TextAnchor anchor)
    {
        using var _ = GUIScope.Multiple(
            gameFont: GameFont.Small,
            wordWrap: true,
            textAnchor: anchor
        );
        var start = text.IndexOf(span, StringComparison.Ordinal);
        return RichTextLayout.GetSpanRects(rect, text, start, start + span.Length);
    }

    private static Vector2 Size(string text)
    {
        using var _ = GUIScope.Multiple(gameFont: GameFont.Small, wordWrap: true);
        return Text.CalcSize(text);
    }

    private static void ExpectClose(float expected, float actual) =>
        Expect.LessThanOrEqualTo(
            Mathf.Abs(expected - actual),
            Tolerance,
            $"Expected about {expected}, got {actual}"
        );

    [Test]
    public static void SpanStartsAfterTheTextBeforeItAndIsAsWideAsItsText()
    {
        var rects = SpanRects(
            new Rect(30f, 50f, 1000f, 100f),
            "Before <color=#8caaee>label</color> after",
            "label",
            TextAnchor.UpperLeft
        );

        Expect.AreEqual(1, rects.Count);
        ExpectClose(30f + Size("Before label").x - Size("label").x, rects[0].x);
        ExpectClose(Size("label").x, rects[0].width);
        ExpectClose(50f, rects[0].y);
        Expect.GreaterThan(rects[0].height, 10f);
    }

    [Test]
    public static void SpanOnALaterLineIsBelowTheEarlierLines()
    {
        var rects = SpanRects(
            new Rect(30f, 50f, 1000f, 100f),
            "First\n<color=#8caaee>label</color>",
            "label",
            TextAnchor.UpperLeft
        );

        Expect.AreEqual(1, rects.Count);
        ExpectClose(30f, rects[0].x);
        Expect.GreaterThan(rects[0].y, 50f + 10f);
    }

    [Test]
    public static void WrappedSpanHasARectForEachLine()
    {
        var width = Size("Before first").x + 4f;
        var rects = SpanRects(
            new Rect(30f, 50f, width, 100f),
            "Before <color=#8caaee>first second</color>",
            "first second",
            TextAnchor.UpperLeft
        );

        Expect.AreEqual(2, rects.Count);
        Expect.GreaterThan(rects[0].x, 30f + 10f);
        ExpectClose(30f, rects[1].x);
        ExpectClose(Size("second").x, rects[1].width);
        Expect.GreaterThan(rects[1].y, rects[0].y + 10f);
    }

    [Test]
    public static void SpanInAVerticallyCenteredLabelIsVerticallyCentered()
    {
        var rects = SpanRects(
            new Rect(30f, 50f, 1000f, 100f),
            "<color=#8caaee>label</color>",
            "label",
            TextAnchor.MiddleLeft
        );

        Expect.AreEqual(1, rects.Count);
        Expect.LessThan(rects[0].y, 100f);
        Expect.GreaterThan(rects[0].yMax, 100f);
        ExpectClose(100f, rects[0].center.y);
    }

    [Test]
    public static void EmptySpanHasNoRects() =>
        Expect.AreEqual(
            0,
            RichTextLayout.GetSpanRects(new Rect(0f, 0f, 100f, 100f), "text", 2, 2).Count
        );
}
