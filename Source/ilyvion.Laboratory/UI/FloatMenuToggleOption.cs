// FloatMenuToggleOption.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UI;

/// <summary>
/// An option in a <see cref="FloatMenu"/> with a check mark that turns something on or off. The menu
/// stays open when it is clicked, so that the player can change several things at once.
/// </summary>
/// <remarks>
/// It works in any <see cref="FloatMenu"/>, in a <see cref="FloatSubMenu"/> and in a
/// <see cref="SearchableFloatMenu"/>, where Enter also leaves the menu open. Each change plays the
/// sound of the game's checkboxes.
/// </remarks>
[SinceVersion(0, 40, 0)]
public sealed class FloatMenuToggleOption : AlignedFloatMenuOption
{
    private const float CheckSize = 20f;
    private const float CheckGap = 6f;
    private const float DisabledAlpha = 0.5f;

    private readonly Func<bool> isOn;

    /// <summary>Creates an option that turns something on or off.</summary>
    /// <param name="label">The text of the option.</param>
    /// <param name="isOn">
    /// Whether it is on. It is asked each time that the option is drawn, so the check mark also shows
    /// changes made elsewhere.
    /// </param>
    /// <param name="toggle">
    /// Turns it on if it is off, and off if it is on. Without any, the option is disabled.
    /// </param>
    /// <param name="checkSide">The edge that the check mark is at.</param>
    /// <param name="priority">Where this option is placed among the others in its menu.</param>
    /// <param name="orderInPriority">
    /// Where this option is placed among those with the same priority. Higher ones come first.
    /// </param>
    [SinceVersion(0, 40, 0)]
    public FloatMenuToggleOption(
        string label,
        Func<bool> isOn,
        Action? toggle,
        ExtraPartSide checkSide = ExtraPartSide.Right,
        MenuOptionPriority priority = MenuOptionPriority.Default,
        int orderInPriority = 0
    )
        : base(
            label,
            toggle == null ? null : () => ToggleWithSound(toggle, isOn),
            CheckSize + CheckGap,
            extraPartOnGUI: null,
            checkSide,
            priority,
            orderInPriority
        )
    {
        ArgumentNullException.ThrowIfNull(isOn);

        this.isOn = isOn;
        extraPartOnGUI = DrawCheck;
    }

    /// <inheritdoc/>
    // Toggling gives no order, so it doesn't make the sound of one. The menu closes when this returns
    // true, as it also does for a click on any other disabled option.
    public override bool DoGUI(Rect rect, bool colonistOrdering, FloatMenu? floatMenu) =>
        base.DoGUI(rect, colonistOrdering: false, floatMenu) && Disabled;

    private static void ToggleWithSound(Action toggle, Func<bool> isOn)
    {
        toggle();
        IlyvionWidgets.PlayToggleSound(isOn());
    }

    private bool DrawCheck(Rect rect)
    {
        if (Event.current.type != EventType.Repaint)
        {
            return false;
        }

        // Options with tiny text are lower than the check mark.
        var size = Mathf.Min(CheckSize, rect.height);
        var checkRect = new Rect(
            Side == ExtraPartSide.Left ? rect.x : rect.xMax - size,
            Mathf.Round(rect.center.y - (size / 2f)),
            size,
            size
        );
        var color = GUI.color;
        color.a *= Disabled ? DisabledAlpha : 1f;
        using var _ = GUIScope.Color(color);
        GUI.DrawTexture(checkRect, isOn() ? Widgets.CheckboxOnTex : Widgets.CheckboxOffTex);
        return false;
    }
}
