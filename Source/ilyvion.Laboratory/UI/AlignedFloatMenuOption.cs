// AlignedFloatMenuOption.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

// Based on FloatMenuOption_Aligned in FluffyUI (MIT):
// Copyright Karel Kroeze

using Verse.Sound;

namespace ilyvion.Laboratory.UI;

/// <summary>The side of a <see cref="AlignedFloatMenuOption"/> that its extra part is on.</summary>
[SinceVersion(0, 40, 0)]
public enum ExtraPartSide
{
    /// <summary>At the left edge, before the text.</summary>
    [SinceVersion(0, 40, 0)]
    Left,

    /// <summary>At the right edge, after the text.</summary>
    [SinceVersion(0, 40, 0)]
    Right,
}

/// <summary>
/// An option in a <see cref="FloatMenu"/> whose extra part, such as a button or an icon, is at the
/// left or right edge of the menu. In the game's own options, it directly follows the text, so that
/// the extra parts of several options aren't below each other.
/// </summary>
/// <remarks>It works in any <see cref="FloatMenu"/>. The option has no icon of its own.</remarks>
/// <param name="label">The text of the option.</param>
/// <param name="action">What choosing the option does. Without any, the option is disabled.</param>
/// <param name="extraPartWidth">
/// The width of the extra part, including any space between it and the text.
/// </param>
/// <param name="extraPartOnGUI">
/// Draws the extra part in the given rect, which is as high as the option, and handles clicks on it.
/// The menu closes when it returns <see langword="true"/>. Clicks that it doesn't use choose the
/// option.
/// </param>
/// <param name="side">The edge that the extra part is at.</param>
/// <param name="priority">Where this option is placed among the others in its menu.</param>
/// <param name="orderInPriority">
/// Where this option is placed among those with the same priority. Higher ones come first.
/// </param>
[SinceVersion(0, 40, 0)]
[method: SinceVersion(0, 40, 0)]
public class AlignedFloatMenuOption(
    string label,
    Action? action,
    float extraPartWidth,
    Func<Rect, bool>? extraPartOnGUI,
    ExtraPartSide side = ExtraPartSide.Right,
    MenuOptionPriority priority = MenuOptionPriority.Default,
    int orderInPriority = 0
)
    : FloatMenuOption(
        label,
        action,
        priority,
        extraPartWidth: extraPartWidth,
        extraPartOnGUI: extraPartOnGUI,
        orderInPriority: orderInPriority
    )
{
    /// <summary>How far the text moves to the right while the mouse is over the option.</summary>
    private const float MouseOverShift = 4f;

    /// <summary>The edge that the extra part is at.</summary>
    [SinceVersion(0, 40, 0)]
    public ExtraPartSide Side { get; } = side;

    /// <inheritdoc/>
    public override bool DoGUI(Rect rect, bool colonistOrdering, FloatMenu? floatMenu)
    {
        // Options overlap by a pixel.
        var ownRect = new Rect(rect.x, rect.y, rect.width, rect.height - 1f);
        var isOver = !Disabled && Mouse.IsOver(ownRect);

        if (tooltip is { } tip)
        {
            TooltipHandler.TipRegion(rect, tip);
        }
        if (!Disabled)
        {
            MouseoverSounds.DoRegion(ownRect);
        }

        DrawBackground(rect, isOver);
        DrawLabel(rect, isOver);

        if (extraPartOnGUI != null)
        {
            using (GUIScope.Color(GUI.color))
            {
                if (extraPartOnGUI(GetExtraPartRect(ownRect)))
                {
                    return true;
                }
            }
        }

        if (isOver)
        {
            mouseoverGuiAction?.Invoke(rect);
        }
        if (tutorTag != null)
        {
            UIHighlighter.HighlightOpportunity(rect, tutorTag);
        }

        if (
            !Widgets.ButtonInvisible(ownRect)
            || (tutorTag != null && !TutorSystem.AllowAction(tutorTag))
        )
        {
            return false;
        }

        Chosen(colonistOrdering, floatMenu);
        if (tutorTag != null)
        {
            TutorSystem.Notify_Event(tutorTag);
        }
        return true;
    }

    internal Rect GetExtraPartRect(Rect rect) =>
        new(
            Side == ExtraPartSide.Left
                ? rect.x + HorizontalMargin
                : rect.xMax - HorizontalMargin - extraPartWidth,
            rect.y,
            extraPartWidth,
            rect.height
        );

    internal Rect GetLabelRect(Rect rect, bool isOver) =>
        new(
            rect.x
                + HorizontalMargin
                + (Side == ExtraPartSide.Left ? extraPartWidth : 0f)
                + (isOver ? MouseOverShift : 0f),
            rect.y,
            rect.width - (2f * HorizontalMargin) - MouseOverShift - extraPartWidth,
            rect.height
        );

    private void DrawBackground(Rect rect, bool isOver)
    {
        var background =
            Disabled ? ColorBGDisabled
            : isOver ? ColorBGActiveMouseover
            : ColorBGActive;
        using (GUIScope.Color(background * GUI.color))
        {
            GUI.DrawTexture(rect, BaseContent.WhiteTex);
        }
    }

    private void DrawLabel(Rect rect, bool isOver)
    {
        var textColor = Disabled ? ColorTextDisabled : ColorTextActive;
        using var color = GUIScope.Color(textColor * GUI.color);
        using var font = GUIScope.Font(CurrentFont);
        using var anchor = GUIScope.TextAnchor(TextAnchor.MiddleLeft);
        Widgets.DrawAtlas(rect, TexUI.FloatMenuOptionBG);

        var labelRect = GetLabelRect(rect, isOver);
        if (sizeMode == FloatMenuSizeMode.Tiny)
        {
            labelRect.y += 1f;
        }
        Widgets.Label(labelRect, Label);
    }
}
