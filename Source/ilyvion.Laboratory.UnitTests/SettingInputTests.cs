// SettingInputTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.UnitTests;

public class SettingInputTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AChangeWithTheMouseIsFinishedWhenItIsReleased(bool isMouseHeld, bool expected)
    {
        var change = new SettingInput(IsMouseHeld: true, IsTyping: false, FocusedControl: 0);

        Assert.Equal(expected, new SettingInput(isMouseHeld, false, 0).Finishes(change));
    }

    [Theory]
    [InlineData(false, true, 7, false)]
    [InlineData(false, false, 7, false)]
    [InlineData(false, false, 8, true)]
    [InlineData(true, false, 7, true)]
    public void ATypedChangeIsFinishedWhenTheFieldIsLeftOrTheMouseIsPressed(
        bool isMouseHeld,
        bool isTyping,
        int focusedControl,
        bool expected
    )
    {
        var change = new SettingInput(IsMouseHeld: false, IsTyping: true, FocusedControl: 7);

        Assert.Equal(
            expected,
            new SettingInput(isMouseHeld, isTyping, focusedControl).Finishes(change)
        );
    }
}
