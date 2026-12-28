// FillableBarTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class FillableBarTests
{
    private const float Tolerance = 0.01f;

    private static readonly Rect _bar = new(10f, 20f, 100f, 50f);

    private static readonly List<(Rect Rect, Texture Texture, Color Color)> _drawn = [];

    private static bool RecordTexture(Rect position, Texture image)
    {
        _drawn.Add((position, image, GUI.color));
        return false;
    }

    /// <summary>
    /// Runs <paramref name="draw"/> while the game draws its UI, and <paramref name="check"/> with
    /// the textures that it drew.
    /// </summary>
    private static IEnumerator Record(
        Action draw,
        Action<List<(Rect Rect, Texture Texture, Color Color)>> check
    ) =>
        DrawingWindow.RunOnce(() =>
        {
            _drawn.Clear();
            using (
                new ScopedMethodHook(
                    AccessTools.Method(
                        typeof(GUI),
                        nameof(GUI.DrawTexture),
                        [typeof(Rect), typeof(Texture)]
                    ),
                    prefix: new HarmonyMethod(typeof(FillableBarTests), nameof(RecordTexture))
                )
            )
            {
                draw();
            }
            check([.. _drawn]);
        });

    private static void ExpectRect(Rect expected, Rect actual, string message) =>
        Expect.IsTrue(
            Mathf.Abs(expected.x - actual.x) <= Tolerance
                && Mathf.Abs(expected.y - actual.y) <= Tolerance
                && Mathf.Abs(expected.width - actual.width) <= Tolerance
                && Mathf.Abs(expected.height - actual.height) <= Tolerance,
            $"{message}: expected {expected}, got {actual}"
        );

    [Test]
    public static void TheFillStartsAtTheEdgeThatTheDirectionNames()
    {
        (BarDirection Direction, Rect Expected)[] cases =
        [
            (BarDirection.LeftToRight, new Rect(10f, 20f, 25f, 50f)),
            (BarDirection.RightToLeft, new Rect(85f, 20f, 25f, 50f)),
            (BarDirection.BottomToTop, new Rect(10f, 57.5f, 100f, 12.5f)),
            (BarDirection.TopToBottom, new Rect(10f, 20f, 100f, 12.5f)),
        ];
        foreach (var (direction, expected) in cases)
        {
            var bar = new FillableBar(_bar, 8f, direction, BarFrame.None);
            ExpectRect(expected, bar.FillRect(2f), $"A quarter, {direction}");
        }
    }

    [Test]
    public static void ValuesOutsideTheBarStayInsideIt()
    {
        BarDirection[] directions =
        [
            BarDirection.LeftToRight,
            BarDirection.RightToLeft,
            BarDirection.BottomToTop,
            BarDirection.TopToBottom,
        ];
        foreach (var direction in directions)
        {
            var bar = new FillableBar(_bar, 8f, direction, BarFrame.None);
            ExpectRect(_bar, bar.FillRect(20f), $"Above the maximum, {direction}");

            var empty = bar.FillRect(-3f);
            ExpectRect(bar.FillRect(0f), empty, $"Below zero, {direction}");
            Expect.AreEqual(0f, empty.width * empty.height, $"Area below zero, {direction}");
        }
    }

    [Test]
    public static void ABarWithoutAMaximumIsEmpty() =>
        Expect.AreEqual(0f, new FillableBar(_bar, 0f).FillRect(0f).width);

    [Test]
    public static void TheFrameTakesRoomFromTheBar()
    {
        (BarFrame Frame, Rect Expected)[] cases =
        [
            (BarFrame.None, _bar),
            (BarFrame.Outline, new Rect(12f, 22f, 96f, 46f)),
            (BarFrame.Border, new Rect(13f, 23f, 94f, 44f)),
        ];
        foreach (var (frame, expected) in cases)
        {
            ExpectRect(expected, new FillableBar(_bar, frame: frame).InnerRect, $"{frame}");
        }
    }

    [Test]
    public static void ABarSmallerThanItsFrameHasNoNegativeSize()
    {
        var inner = new FillableBar(new Rect(0f, 0f, 4f, 5f), frame: BarFrame.Border).InnerRect;

        Expect.AreEqual(Vector2.zero, inner.size);
    }

    [Test]
    public static void TheMaximumIsALittlePastTheTarget()
    {
        Expect.AreEqual(120f, FillableBar.MaxForTarget(100f, 5f), "A fifth past the target");
        Expect.AreEqual(14f, FillableBar.MaxForTarget(12f, 5f), "Rounded down");
        Expect.AreEqual(3f, FillableBar.MaxForTarget(2f, 1f), "At least 1 past the target");
        Expect.AreEqual(1f, FillableBar.MaxForTarget(0f, 0f), "No target");
        Expect.AreEqual(300f, FillableBar.MaxForTarget(100f, 300f), "Room for the value");
        Expect.GreaterThanOrEqualTo(
            FillableBar.MaxForTarget(int.MaxValue, 0f),
            int.MaxValue,
            "A target as high as a whole number can be"
        );
    }

    [Test]
    public static IEnumerator TheExpectedSegmentIsDrawnBehindTheFill()
    {
        var fill = BaseContent.WhiteTex;
        var expected = BaseContent.GreyTex;
        var background = BaseContent.ClearTex;
        return Record(
            () =>
                new FillableBar(_bar, 10f, frame: BarFrame.None).Draw(
                    2f,
                    fill,
                    background,
                    expected: 3f,
                    expectedTexture: expected
                ),
            drawn =>
            {
                Expect.IsTrue(
                    drawn.Select(d => d.Texture).SequenceEqual([background, expected, fill]),
                    "Background, expected segment and fill, in this order"
                );
                ExpectRect(_bar, drawn[0].Rect, "Background");
                ExpectRect(new Rect(10f, 20f, 50f, 50f), drawn[1].Rect, "Expected segment");
                ExpectRect(new Rect(10f, 20f, 20f, 50f), drawn[2].Rect, "Fill");
            }
        );
    }

    [Test]
    public static IEnumerator OnlyTheFillIsDrawnByDefaultInsideTheFrame() =>
        Record(
            () => new FillableBar(_bar, frame: BarFrame.None).Draw(1f, BaseContent.WhiteTex),
            drawn => Expect.AreEqual(1, drawn.Count, "Textures drawn")
        );

    [Test]
    public static IEnumerator TheBorderIsBlackBehindTheWholeBar() =>
        Record(
            () => new FillableBar(_bar, frame: BarFrame.Border).Draw(1f, BaseContent.WhiteTex),
            drawn =>
            {
                Expect.AreEqual(2, drawn.Count, "Textures drawn");
                Expect.IsTrue(drawn[0].Texture == BaseContent.BlackTex, "The border is black");
                ExpectRect(_bar, drawn[0].Rect, "Border");
                ExpectRect(new Rect(13f, 23f, 94f, 44f), drawn[1].Rect, "Fill");
            }
        );

    [Test]
    public static IEnumerator TheOutlineIsGrayAndLeavesTheColorAsItWas()
    {
        var color = new Color(0.2f, 0.4f, 0.6f);
        return Record(
            () =>
            {
                var previous = GUI.color;
                GUI.color = color;
                try
                {
                    new FillableBar(_bar, frame: BarFrame.Outline).Draw(1f, BaseContent.BlackTex);
                    Expect.AreEqual(color, GUI.color, "Color afterwards");
                }
                finally
                {
                    GUI.color = previous;
                }
            },
            drawn =>
            {
                Expect.AreEqual(5, drawn.Count, "Four lines and the fill");
                Expect.IsTrue(drawn.Take(4).All(d => d.Color == Color.gray), "The lines are gray");
                Expect.AreEqual(color, drawn[4].Color, "Color of the fill");
            }
        );
    }

    [Test]
    public static IEnumerator MarksAreWhereTheFillEndsAndCrossTheFrame()
    {
        // The value 5 of 10 is in the middle of the bar, and 0 at the edge where the fill starts.
        (BarDirection Direction, Rect Middle, Rect Start)[] cases =
        [
            (BarDirection.LeftToRight, new Rect(60f, 20f, 1f, 50f), new Rect(12f, 20f, 1f, 50f)),
            (BarDirection.RightToLeft, new Rect(60f, 20f, 1f, 50f), new Rect(108f, 20f, 1f, 50f)),
            (BarDirection.BottomToTop, new Rect(10f, 45f, 100f, 1f), new Rect(10f, 68f, 100f, 1f)),
            (BarDirection.TopToBottom, new Rect(10f, 45f, 100f, 1f), new Rect(10f, 22f, 100f, 1f)),
        ];
        return Record(
            () =>
            {
                foreach (var (direction, _, _) in cases)
                {
                    var bar = new FillableBar(_bar, 10f, direction);
                    bar.DrawMark(5f);
                    bar.DrawMark(0f);
                }
            },
            drawn =>
            {
                Expect.AreEqual(cases.Length * 2, drawn.Count, "Marks drawn");
                for (var i = 0; i < cases.Length; i++)
                {
                    var (direction, middle, start) = cases[i];
                    ExpectRect(middle, drawn[i * 2].Rect, $"Mark in the middle, {direction}");
                    ExpectRect(start, drawn[(i * 2) + 1].Rect, $"Mark at zero, {direction}");
                }
            }
        );
    }
}
