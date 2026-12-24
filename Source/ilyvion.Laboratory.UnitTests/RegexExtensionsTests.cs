// RegexExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;

namespace ilyvion.Laboratory.UnitTests;

public sealed class RegexExtensionsTests
{
    [Fact]
    public static void InstanceCountReturnsTheNumberOfMatches()
    {
        var regex = new Regex("a+");

        Assert.Equal(3, regex.Count("a baa caaa"));
        Assert.Equal(0, regex.Count("xyz"));
    }

    [Fact]
    public static void StaticCountReturnsTheNumberOfMatches()
    {
        Assert.Equal(2, Regex.Count("pawn, Pawn, PAWN, pawn", "pawn"));
        Assert.Equal(0, Regex.Count("", "pawn"));
    }

    [Fact]
    public static void StaticCountAppliesTheOptions()
    {
        Assert.Equal(4, Regex.Count("pawn, Pawn, PAWN, pawn", "pawn", RegexOptions.IgnoreCase));
        Assert.Equal(
            4,
            Regex.Count(
                "pawn, Pawn, PAWN, pawn",
                "pawn",
                RegexOptions.IgnoreCase,
                TimeSpan.FromSeconds(1)
            )
        );
    }
}
