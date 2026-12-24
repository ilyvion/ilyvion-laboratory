// NumericFieldTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.UnitTests;

public sealed class NumericFieldTests
{
    [Fact]
    public static void BufferShowsInitialValue()
    {
        var field = new NumericField<int>(5);

        Assert.Equal(5, field.Value);
        Assert.Equal("5", field.Buffer);
    }

    [Fact]
    public static void BufferUsesFormat()
    {
        var field = new NumericField<float>(3f, "F1");

        Assert.Equal(3f.ToString("F1", CultureInfo.CurrentCulture), field.Buffer);
    }

    [Fact]
    public static void BufferIsRebuiltWhenValueIsAssigned()
    {
        var field = new NumericField<int>(1);
        _ = field.Buffer;

        field.Value = 42;

        Assert.Equal("42", field.Buffer);
    }
}
