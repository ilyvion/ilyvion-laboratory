// GraphScale.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UI;

/// <summary>The part of the y axis a graph shows, and the distance between its ticks.</summary>
/// <param name="Bottom">The value at the bottom of the plot.</param>
/// <param name="Top">The value at the top of the plot.</param>
/// <param name="Interval">The difference in value between two ticks.</param>
/// <param name="Decimals">The most decimals a value needs to be told apart on this scale.</param>
internal readonly record struct GraphScale(float Bottom, float Top, float Interval, int Decimals)
{
    private const int MaxDecimals = 10;

    /// <summary>
    /// The smallest scale that holds zero, <paramref name="min"/> and <paramref name="max"/>. If
    /// it has values on both sides of zero, one of its ticks is at zero. If every value is a whole
    /// number, so is every tick.
    /// </summary>
    /// <param name="min">The lowest value to show.</param>
    /// <param name="max">The highest value to show.</param>
    /// <param name="breaks">The number of ticks between the bottom and the top.</param>
    /// <param name="wholeNumbers">Whether every value is a whole number.</param>
    public static GraphScale For(float min, float max, int breaks, bool wholeNumbers)
    {
        var intervals = breaks + 1;
        var below = min < 0f ? RoundUp(-min, wholeNumbers) : 0f;
        var above = max > 0f || below == 0f ? RoundUp(Math.Max(max, 0f), wholeNumbers) : 0f;

        var isOneSided = below == 0f || above == 0f;
        if (isOneSided && wholeNumbers && intervals > 0)
        {
            var height = RoundUp((above + below) / intervals, wholeNumbers) * intervals;
            (below, above) = below > 0f ? (height, 0f) : (0f, height);
        }
        else if (!isOneSided && intervals > 1)
        {
            var interval = float.PositiveInfinity;
            var intervalsBelow = 0;
            for (var i = 1; i < intervals; i++)
            {
                var candidate = Math.Max(below / i, above / (intervals - i));
                if (candidate < interval)
                {
                    interval = candidate;
                    intervalsBelow = i;
                }
            }
            if (wholeNumbers)
            {
                interval = RoundUp(interval, wholeNumbers);
            }
            below = interval * intervalsBelow;
            above = interval * (intervals - intervalsBelow);
        }

        var tickInterval = (above + below) / intervals;
        return new(
            // Negating zero would give '-0'.
            0f - below,
            above,
            tickInterval,
            wholeNumbers
                ? 1
                : (int)
                    Math.Max(
                        Math.Min(Math.Ceiling(-(float)Math.Log10(tickInterval)) + 1, MaxDecimals),
                        1
                    )
        );
    }

    /// <summary>The value at a tick, counted from the bottom.</summary>
    public float ValueAtTick(int tick)
    {
        var value = Bottom + (tick * Interval);
        // Rounding errors would make the tick at zero show as '-0'.
        return Math.Abs(value) < Interval / 1000f ? 0f : value;
    }

    /// <summary>
    /// Rounds up to two significant digits, and to a whole number if
    /// <paramref name="wholeNumbers"/> is true. A value that is already round stays the same.
    /// </summary>
    private static float RoundUp(float value, bool wholeNumbers)
    {
        // Too close to zero to show as anything else.
        if (value < 1e-30f)
        {
            return 1f;
        }

        var unit = Math.Pow(10, Math.Floor(Math.Log10(value)) - 1);
        if (wholeNumbers)
        {
            unit = Math.Max(unit, 1);
        }
        return (float)Math.Min(Math.Ceiling(value / unit) * unit, float.MaxValue);
    }
}

/// <summary>Where the entries and values of a graph are in its plot.</summary>
/// <param name="PlotHeight">The height of the plot.</param>
/// <param name="WidthUnit">The distance between two entries.</param>
/// <param name="HeightUnit">The height of a difference in value of one.</param>
/// <param name="Bottom">The value at the bottom of the plot.</param>
internal readonly record struct GraphMapping(
    float PlotHeight,
    float WidthUnit,
    float HeightUnit,
    float Bottom
)
{
    public float X(int index) => WidthUnit * index;

    public float Y(float value) => PlotHeight - (HeightUnit * (value - Bottom));

    /// <summary>The entry (as a fraction) and the value at a position in the plot.</summary>
    public Vector2 ToUnits(Vector2 position) =>
        new(position.x / WidthUnit, ((PlotHeight - position.y) / HeightUnit) + Bottom);
}
