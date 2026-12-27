// FloatSubMenuPlacementTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.UnitTests;

public sealed class FloatSubMenuPlacementTests
{
    [Theory]
    // Fits on the right
    [InlineData(100f, 200f, 150f, 199f)]
    // Just fits on the right
    [InlineData(700f, 851f, 150f, 850f)]
    // Only fits on the left
    [InlineData(700f, 900f, 150f, 551f)]
    // Fits on neither side
    [InlineData(100f, 900f, 150f, 850f)]
    // Wider than the screen
    [InlineData(100f, 200f, 1200f, 0f)]
    public static void OpensOnTheSideWithRoom(
        float optionLeft,
        float optionRight,
        float menuWidth,
        float expected
    ) =>
        Assert.Equal(
            expected,
            FloatSubMenuPlacement.GetX(optionLeft, optionRight, menuWidth, screenWidth: 1000f)
        );

    [Theory]
    // Fits below the option's top
    [InlineData(100f, 200f, 100f)]
    // Would extend below the screen
    [InlineData(700f, 200f, 600f)]
    // Taller than the screen
    [InlineData(100f, 900f, 0f)]
    public static void StartsLevelWithTheOptionWhenItFits(
        float optionTop,
        float menuHeight,
        float expected
    ) =>
        Assert.Equal(
            expected,
            FloatSubMenuPlacement.GetY(optionTop, menuHeight, screenHeight: 800f)
        );
}
