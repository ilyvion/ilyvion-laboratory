// GraphScaleTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.UnitTests;

public sealed class GraphScaleTests
{
    [Theory]
    [InlineData(0f, 0f, "0..5")]
    [InlineData(0f, 8f, "0..10")]
    [InlineData(3f, 25f, "0..25")]
    [InlineData(0f, 50f, "0..50")]
    [InlineData(0f, 51f, "0..55")]
    [InlineData(0f, 1234f, "0..1300")]
    [InlineData(0f, 2500f, "0..2500")]
    public static void WholeNumbersFromZeroUpStartAtZero(float min, float max, string expected) =>
        Assert.Equal(expected, Describe(GraphScale.For(min, max, breaks: 4, wholeNumbers: true)));

    [Fact]
    public static void OnlyNegativeValuesEndAtZero() =>
        Assert.Equal("-25..0", Describe(GraphScale.For(-25, -3, 4, wholeNumbers: true)));

    [Fact]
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
                Assert.True(scale.Bottom <= min, description);
                Assert.True(scale.Top >= max, description);
                for (var tick = 0; tick <= breaks + 1; tick++)
                {
                    var value = scale.ValueAtTick(tick);
                    Assert.True((float)Math.Round(value) == value, $"Tick {tick} of {description}");
                }
            }
        }
    }

    [Theory]
    [InlineData(-5f, 8f)]
    [InlineData(-1f, 1000f)]
    [InlineData(-1000f, 1f)]
    [InlineData(-0.3f, 0.1f)]
    public static void MixedValuesFitAndHaveATickAtZero(float min, float max)
    {
        foreach (var wholeNumbers in new[] { true, false })
        {
            var scale = GraphScale.For(min, max, breaks: 4, wholeNumbers);

            Assert.True(scale.Bottom <= min);
            Assert.True(scale.Top >= max);
            Assert.Equal(scale.Top - scale.Bottom, scale.Interval * 5, 1e-5f);
            Assert.Equal(1, Enumerable.Range(0, 6).Count(i => scale.ValueAtTick(i) == 0f));
        }
    }

    [Fact]
    public static void MixedValuesFitWithoutBreaks()
    {
        var scale = GraphScale.For(-5, 8, breaks: 0, wholeNumbers: true);

        Assert.Equal("-5..8", Describe(scale));
        Assert.Equal(-5f, scale.ValueAtTick(0));
        Assert.Equal(8f, scale.ValueAtTick(1));
    }

    [Fact]
    public static void SmallFractionsFillTheScale()
    {
        var scale = GraphScale.For(0f, 0.042f, breaks: 4, wholeNumbers: false);

        Assert.True(scale.Top >= 0.042f);
        Assert.True(scale.Top < 0.05f);
        Assert.Equal(4, scale.Decimals);
    }

    // The tick intervals are 0.01, 0.1, 1 and 1000.
    [Theory]
    [InlineData(0.05f, 3)]
    [InlineData(0.5f, 2)]
    [InlineData(5f, 1)]
    [InlineData(5000f, 1)]
    public static void DecimalsTellTicksApart(float max, int expected) =>
        Assert.Equal(expected, GraphScale.For(0f, max, breaks: 4, wholeNumbers: false).Decimals);

    [Fact]
    public static void ZeroFractionsHaveAScale()
    {
        var scale = GraphScale.For(0f, 0f, breaks: 4, wholeNumbers: false);

        Assert.Equal("0..1", Describe(scale));
    }

    private static string Describe(GraphScale scale) => $"{scale.Bottom:0.##}..{scale.Top:0.##}";
}
