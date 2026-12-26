// WidgetRowExtensions.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.Extensions;

[SinceVersion(0, 37, 0)]
public static class WidgetRowExtensions
{
    /// <summary>
    /// Draws a button that shows <paramref name="value"/> and changes it to the next constant of
    /// <typeparamref name="TEnum"/> when clicked, going back to the first one after the last.
    /// </summary>
    /// <param name="row">The row to draw the button in.</param>
    /// <param name="value">The value to show and change.</param>
    /// <param name="labelFor">Returns the translated label of a value.</param>
    /// <param name="tooltip">The tooltip of the button, if any.</param>
    /// <param name="fixedWidth">
    /// The width of the button. By default, it fits the label of the current value, so it changes
    /// with the value.
    /// </param>
    /// <returns>Whether <paramref name="value"/> was changed.</returns>
    [SinceVersion(0, 37, 0)]
    public static bool ButtonCycleEnum<TEnum>(
        this WidgetRow row,
        ref TEnum value,
        Func<TEnum, string> labelFor,
        string? tooltip = null,
        float? fixedWidth = null
    )
        where TEnum : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(labelFor);

        if (!row.ButtonText(labelFor(value), tooltip, fixedWidth: fixedWidth))
        {
            return false;
        }

        var next = EnumCycle<TEnum>.Next(value);
        var changed = !EqualityComparer<TEnum>.Default.Equals(value, next);
        value = next;
        return changed;
    }
}
