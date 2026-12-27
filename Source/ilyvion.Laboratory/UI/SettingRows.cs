// SettingRows.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UI;

/// <summary>
/// The default rows of declared settings. While <see cref="GUI.enabled"/> is
/// <see langword="false"/>, they show the value, but the player can't change it.
/// </summary>
internal static class SettingRows
{
    public const float RowHeight = 30f;

    private const float CheckboxSize = 24f;
    private const float Spacing = 10f;

    // The limits of the game's numeric fields.
    private const float FieldLimit = 1E+09f;

    private static readonly Color _noticeColor = new(0.95f, 0.7f, 0.15f);

    /// <summary>
    /// Draws a text that tells the player to restart the game as the next row of
    /// <paramref name="listing"/>.
    /// </summary>
    public static void RestartNotice(Listing_Standard listing)
    {
        string text = LanguageData.Settings.NeedsRestart;
        var rect = listing.GetRect(TextCache.Height(text, listing.ColumnWidth));
        listing.Gap(listing.verticalSpacing);
        using (GUIScope.Color(_noticeColor))
        {
            Widgets.Label(rect, text);
        }
    }

    /// <summary>
    /// Draws the title of a section as the next row of <paramref name="listing"/>.
    /// </summary>
    public static void SectionHeading(Listing_Standard listing, string title)
    {
        Widgets.Label(listing.GetRect(TextCache.Height(title, listing.ColumnWidth)), title);
        listing.GapLine(6f);
    }

    /// <summary>Returns what draws the default row of <paramref name="setting"/>.</summary>
    public static Action<Listing_Standard> DefaultFor<T>(Setting<T> setting)
        where T : struct
    {
        switch ((object)setting)
        {
            case Setting<bool> flag:
                return listing => Checkbox(listing, flag);
            case Setting<int> number:
                return Number(
                    number,
                    value => value,
                    value => (int)Math.Round(value, MidpointRounding.AwayFromZero),
                    defaultStep: 1
                );
            case Setting<float> number:
                return Number(number, value => value, value => (float)value, defaultStep: null);
            default:
                if (typeof(T).IsEnum)
                {
                    return listing => Dropdown(listing, setting);
                }
                return _ =>
                    Log.ErrorOnce(
                        $"The setting '{setting.Name}' has no {nameof(setting.DrawRow)}, and there "
                            + $"is no default row for the type {typeof(T)}.",
                        setting.GetHashCode()
                    );
        }
    }

    private static void Checkbox(Listing_Standard listing, Setting<bool> setting)
    {
        var label = setting.LabelText;
        var height = TextCache.Height(label, listing.ColumnWidth - CheckboxSize - Spacing);
        var rect = listing.GetRect(Math.Max(height, CheckboxSize));
        listing.Gap(listing.verticalSpacing);

        DrawTooltip(rect, setting.TooltipText);
        var value = setting.Value;
        Widgets.CheckboxLabeled(rect, label, ref value, disabled: !GUI.enabled);
        setting.Value = value;
    }

    private static Action<Listing_Standard> Number<T>(
        Setting<T> setting,
        Func<T, double> toDouble,
        Func<double, T> fromDouble,
        double? defaultStep
    )
        where T : struct, IFormattable
    {
        NumericField<T>? field = null;
        // While the player types a number that isn't valid, the field keeps it, and not the value of
        // the setting.
        int? refusedInControl = null;
        T valueWhenRefused = default;
        return listing =>
        {
            var rect = LabeledRow(listing, setting);
            if (setting is { Min: { } min, Max: { } max })
            {
                Slider(rect, min, max);
                return;
            }

            field ??= new NumericField<T>(setting.Value);
            if (
                refusedInControl != GUIUtility.keyboardControl
                || !EqualityComparer<T>.Default.Equals(setting.Value, valueWhenRefused)
            )
            {
                refusedInControl = null;
                field.Value = setting.Value;
            }

            bool changed;
            using (GUIScope.Color(refusedInControl != null ? Color.red : GUI.color))
            {
                changed = field.DrawAndCheckChanged(
                    rect,
                    (float)(setting.Min ?? -FieldLimit),
                    (float)(setting.Max ?? FieldLimit)
                );
            }
            if (!changed)
            {
                return;
            }

            if (setting.IsValid(field.Value))
            {
                refusedInControl = null;
                setting.Value = field.Value;
            }
            else
            {
                refusedInControl = GUIUtility.keyboardControl;
                valueWhenRefused = setting.Value;
            }
        };

        void Slider(Rect rect, double min, double max)
        {
            var valueRect = rect.LeftPart(0.3f);
            using (GUIScope.TextAnchor(TextAnchor.MiddleRight))
            {
                Widgets.Label(valueRect, setting.ValueText(setting.Value));
            }

#if !v1_3
            // The game's slider doesn't obey GUI.enabled, but it only reacts to a mouse event.
            if (!GUI.enabled && Event.current.type is not (EventType.Layout or EventType.Repaint))
            {
                return;
            }
#endif

            var sliderRect = rect;
            sliderRect.xMin = valueRect.xMax + Spacing;
            // A value outside the limits must not count as moved by the player, which would change
            // the setting by only looking at it.
            var position = Mathf.Clamp((float)toDouble(setting.Value), (float)min, (float)max);
#if v1_4
            var newPosition = Widgets.HorizontalSlider_NewTemp(
#else
            var newPosition = Widgets.HorizontalSlider(
#endif
                sliderRect,
                position,
                (float)min,
                (float)max,
                middleAlignment: true
            );
            if (GUI.enabled && newPosition != position)
            {
                setting.Value = fromDouble(
                    SettingUtility.Snap(newPosition, min, max, setting.Step ?? defaultStep)
                );
            }
        }
    }

    private static void Dropdown<T>(Listing_Standard listing, Setting<T> setting)
        where T : struct
    {
        var rect = LabeledRow(listing, setting);
        if (Widgets.ButtonText(rect, setting.ValueText(setting.Value), active: GUI.enabled))
        {
            var options = Enum.GetValues(typeof(T))
                .Cast<T>()
                .Distinct()
                .Select(value => new FloatMenuOption(
                    setting.ValueText(value),
                    setting.IsValid(value) ? () => setting.Value = value : null
                ))
                .ToList();
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }

    /// <summary>
    /// Draws the label of <paramref name="setting"/> in the left half of the next row of
    /// <paramref name="listing"/>, and returns the rectangle for its control in the right half.
    /// </summary>
    private static Rect LabeledRow<T>(Listing_Standard listing, Setting<T> setting)
        where T : struct
    {
        var label = setting.LabelText;
        var labelWidth = (listing.ColumnWidth / 2f) - Spacing;
        var rect = listing.GetRect(Math.Max(TextCache.Height(label, labelWidth), RowHeight));
        listing.Gap(listing.verticalSpacing);

        var labelRect = rect;
        labelRect.width = labelWidth;
        DrawTooltip(labelRect, setting.TooltipText);
        using (GUIScope.TextAnchor(TextAnchor.MiddleLeft))
        {
            Widgets.Label(labelRect, label);
        }

        var controlRect = rect.RightHalf();
        controlRect.y += (controlRect.height - RowHeight) / 2f;
        controlRect.height = RowHeight;
        return controlRect;
    }

    private static void DrawTooltip(Rect rect, string? tooltip)
    {
        if (!tooltip.NullOrEmpty())
        {
            Widgets.DrawHighlightIfMouseover(rect);
            TooltipHandler.TipRegion(rect, tooltip);
        }
    }
}
