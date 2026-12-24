// StringBuilderAppendExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text;

namespace ilyvion.Laboratory.UnitTests;

public sealed class StringBuilderAppendExtensionsTests
{
    private static readonly NumberFormatInfo CommaDecimals = new() { NumberDecimalSeparator = "," };

    private sealed class Shouting : IFormatProvider, ICustomFormatter
    {
        public object? GetFormat(Type? formatType) =>
            formatType == typeof(ICustomFormatter) ? this : null;

        public string Format(string? format, object? arg, IFormatProvider? formatProvider) =>
            $"{arg}!".ToUpperInvariant();
    }

    [Fact]
    public static void ValuesAreFormattedWithTheProvider()
    {
        var value = 1.5;

        Assert.Equal("1,5", new StringBuilder().Append(CommaDecimals, $"{value}").ToString());
        Assert.Equal(
            "1.5",
            new StringBuilder().Append(CultureInfo.InvariantCulture, $"{value}").ToString()
        );
    }

    [Fact]
    public static void LiteralsAndValuesAreAppendedInOrder()
    {
        var name = "pawns";
        var count = 3;
        var builder = new StringBuilder("Found ");

        var returned = builder.Append(CultureInfo.InvariantCulture, $"{count} {name}.");

        Assert.True(ReferenceEquals(builder, returned));
        Assert.Equal("Found 3 pawns.", builder.ToString());
    }

    [Fact]
    public static void FormatStringsAndAlignmentAreApplied()
    {
        var value = 255;

        Assert.Equal(
            "[FF][  255][255  ][   FF]",
            new StringBuilder()
                .Append(
                    CultureInfo.InvariantCulture,
                    $"[{value:X}][{value, 5}][{value, -5}][{value, 5:X}]"
                )
                .ToString()
        );
    }

    [Fact]
    public static void NullValuesAppendNothing()
    {
        string? text = null;
        object? value = null;

        Assert.Equal(
            "[][]",
            new StringBuilder()
                .Append(CultureInfo.InvariantCulture, $"[{text}][{value}]")
                .ToString()
        );
    }

    [Fact]
    public static void AppendLineAppendsTheFormattedStringThenALineTerminator()
    {
        var value = 1.5;
        var builder = new StringBuilder("Found ");

        var returned = builder.AppendLine(CommaDecimals, $"{value} pawns.").Append("Next");

        Assert.True(ReferenceEquals(builder, returned));
        Assert.Equal($"Found 1,5 pawns.{Environment.NewLine}Next", builder.ToString());
    }

    [Fact]
    public static void ACustomFormatterFormatsEveryValue()
    {
        var name = "pawn";
        var count = 2;

        Assert.Equal(
            "PAWN! x 2!",
            new StringBuilder().Append(new Shouting(), $"{name} x {count}").ToString()
        );
    }
}
