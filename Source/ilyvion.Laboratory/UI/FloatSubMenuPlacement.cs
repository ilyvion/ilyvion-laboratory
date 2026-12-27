// FloatSubMenuPlacement.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UI;

/// <summary>Calculates where a <see cref="FloatSubMenu"/> opens its menu.</summary>
internal static class FloatSubMenuPlacement
{
    /// <summary>How far the menu overlaps the option it belongs to, so that no gap is left.</summary>
    internal const float Overlap = 1f;

    /// <summary>
    /// The left side of a menu that opens to the right of its option, or to the left when only that
    /// side has room for it.
    /// </summary>
    internal static float GetX(
        float optionLeft,
        float optionRight,
        float menuWidth,
        float screenWidth
    )
    {
        var right = optionRight - Overlap;
        if (right + menuWidth <= screenWidth)
        {
            return right;
        }

        var left = optionLeft + Overlap - menuWidth;
        return left >= 0f ? left : Math.Max(0f, screenWidth - menuWidth);
    }

    /// <summary>
    /// The top of a menu that starts level with its option, or higher up when it would otherwise
    /// extend below the screen.
    /// </summary>
    internal static float GetY(float optionTop, float menuHeight, float screenHeight) =>
        Math.Max(0f, Math.Min(optionTop, screenHeight - menuHeight));
}
