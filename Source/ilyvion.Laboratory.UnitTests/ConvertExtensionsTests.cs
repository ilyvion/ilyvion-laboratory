// ConvertExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class ConvertExtensionsTests
{
    [Fact]
    public static void ToHexStringEncodesEveryByteAsTwoUppercaseHexDigits()
    {
        Assert.Equal("00010A0FF0FF", Convert.ToHexString([0x00, 0x01, 0x0A, 0x0F, 0xF0, 0xFF]));
        Assert.Equal("", Convert.ToHexString([]));
    }

    [Fact]
    public static void ToHexStringWithOffsetAndLengthEncodesOnlyThatRange()
    {
        byte[] bytes = [0x12, 0x34, 0x56, 0x78];

        Assert.Equal("3456", Convert.ToHexString(bytes, 1, 2));
        Assert.Equal("", Convert.ToHexString(bytes, 4, 0));
    }

    [Fact]
    public static void ToHexStringThrowsOnARangeOutsideTheArray()
    {
        byte[] bytes = [0x12, 0x34];

        _ = Assert.ThrowsAny<ArgumentOutOfRangeException>(() => Convert.ToHexString(bytes, 1, 2));
        _ = Assert.ThrowsAny<ArgumentOutOfRangeException>(() => Convert.ToHexString(bytes, -1, 1));
    }
}
