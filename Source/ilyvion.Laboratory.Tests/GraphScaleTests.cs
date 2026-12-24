// GraphScaleTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class GraphScaleTests
{
    [TestCase(0f, 0f, ExpectedResult = "0..2")]
    [TestCase(0f, 8f, ExpectedResult = "0..9")]
    [TestCase(3f, 25f, ExpectedResult = "0..26")]
    public static string WholeNumbersFromZeroUpStartAtZero(float min, float max) =>
        Describe(GraphScale.For(min, max, breaks: 4, wholeNumbers: true));

    [Test]
    public static void OnlyNegativeValuesEndAtZero() =>
        Expect.AreEqual("-26..0", Describe(GraphScale.For(-25, -3, 4, wholeNumbers: true)));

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

        Expect.AreEqual("-6..9", Describe(scale));
        Expect.AreEqual(-6f, scale.ValueAtTick(0));
        Expect.AreEqual(9f, scale.ValueAtTick(1));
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
