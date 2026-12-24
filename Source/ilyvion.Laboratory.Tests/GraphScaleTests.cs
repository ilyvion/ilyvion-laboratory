// GraphScaleTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class GraphScaleTests
{
    [TestCase(0f, 0f, ExpectedResult = "0..5")]
    [TestCase(0f, 8f, ExpectedResult = "0..10")]
    [TestCase(3f, 25f, ExpectedResult = "0..25")]
    [TestCase(0f, 50f, ExpectedResult = "0..50")]
    [TestCase(0f, 51f, ExpectedResult = "0..55")]
    [TestCase(0f, 1234f, ExpectedResult = "0..1300")]
    [TestCase(0f, 2500f, ExpectedResult = "0..2500")]
    public static string WholeNumbersFromZeroUpStartAtZero(float min, float max) =>
        Describe(GraphScale.For(min, max, breaks: 4, wholeNumbers: true));

    [Test]
    public static void OnlyNegativeValuesEndAtZero() =>
        Expect.AreEqual("-25..0", Describe(GraphScale.For(-25, -3, 4, wholeNumbers: true)));

    [Test]
    public static void WholeNumbersFitAndHaveWholeNumberTicks()
    {
        (float Min, float Max)[] ranges =
        [
            (0f, 0f),
            (0f, 1f),
            (0f, 8f),
            (0f, 99f),
            (0f, 101f),
            (0f, int.MaxValue),
            (-7f, 0f),
            (-7f, 12f),
            (-1f, 1000f),
        ];
        foreach (var (min, max) in ranges)
        {
            for (var breaks = 0; breaks <= 7; breaks++)
            {
                var scale = GraphScale.For(min, max, breaks, wholeNumbers: true);

                var description = $"{min}..{max} with {breaks} breaks";
                Expect.LessThanOrEqualTo(scale.Bottom, min, description);
                Expect.GreaterThanOrEqualTo(scale.Top, max, description);
                for (var tick = 0; tick <= breaks + 1; tick++)
                {
                    var value = scale.ValueAtTick(tick);
                    Expect.AreEqual(Mathf.Round(value), value, $"Tick {tick} of {description}");
                }
            }
        }
    }

    [TestCase(-5f, 8f)]
    [TestCase(-1f, 1000f)]
    [TestCase(-1000f, 1f)]
    [TestCase(-0.3f, 0.1f)]
    public static void MixedValuesFitAndHaveATickAtZero(float min, float max)
    {
        foreach (var wholeNumbers in new[] { true, false })
        {
            var scale = GraphScale.For(min, max, breaks: 4, wholeNumbers);

            Expect.LessThanOrEqualTo(scale.Bottom, min);
            Expect.GreaterThanOrEqualTo(scale.Top, max);
            Expect.AreApproximatelyEqual(scale.Top - scale.Bottom, scale.Interval * 5);
            Expect.AreEqual(1, Enumerable.Range(0, 6).Count(i => scale.ValueAtTick(i) == 0f));
        }
    }

    [Test]
    public static void MixedValuesFitWithoutBreaks()
    {
        var scale = GraphScale.For(-5, 8, breaks: 0, wholeNumbers: true);

        Expect.AreEqual("-5..8", Describe(scale));
        Expect.AreEqual(-5f, scale.ValueAtTick(0));
        Expect.AreEqual(8f, scale.ValueAtTick(1));
    }

    [Test]
    public static void SmallFractionsFillTheScale()
    {
        var scale = GraphScale.For(0f, 0.042f, breaks: 4, wholeNumbers: false);

        Expect.GreaterThanOrEqualTo(scale.Top, 0.042f);
        Expect.LessThan(scale.Top, 0.05f);
        Expect.AreEqual(4, scale.Decimals);
    }

    [Test]
    public static void ZeroFractionsHaveAScale()
    {
        var scale = GraphScale.For(0f, 0f, breaks: 4, wholeNumbers: false);

        Expect.AreEqual("0..1", Describe(scale));
    }

    [Test]
    public static void MappingPutsTheScaleInsideThePlot()
    {
        var mapping = new GraphMapping(100f, WidthUnit: 10f, HeightUnit: 5f, Bottom: -10f);

        Expect.AreEqual(100f, mapping.Y(-10f));
        Expect.AreEqual(50f, mapping.Y(0f));
        Expect.AreEqual(0f, mapping.Y(10f));
        Expect.AreEqual(new Vector2(3f, -10f), mapping.ToUnits(new(30f, 100f)));
    }

    private static string Describe(GraphScale scale) => $"{scale.Bottom:0.##}..{scale.Top:0.##}";
}
