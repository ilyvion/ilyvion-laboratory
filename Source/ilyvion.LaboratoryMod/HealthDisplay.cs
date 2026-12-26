// HealthDisplay.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.UI;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// How a <see cref="HealthStatus"/> looks. Each has an icon with its own shape, so that players who
/// can't tell the colors apart can read it too.
/// </summary>
internal static class HealthDisplay
{
    internal const float Gap = 6f;
    internal const float IconSize = 18f;

    internal static Color ColorOf(HealthStatus status) =>
        status switch
        {
            HealthStatus.Healthy => new Color(0.247f, 0.725f, 0.314f),
            HealthStatus.Degraded => new Color(0.95f, 0.7f, 0.15f),
            HealthStatus.Broken => new Color(0.973f, 0.318f, 0.286f),
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

    internal static Texture2D? IconOf(HealthStatus status) =>
        status switch
        {
            HealthStatus.Healthy => Widgets.CheckboxOnTex,
            HealthStatus.Degraded => Laboratory.Resources.AdmonitionWarning,
            HealthStatus.Broken => Laboratory.Resources.AdmonitionCaution,
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

    internal static void DrawIcon(Rect rect, HealthStatus status)
    {
        if (IconOf(status) is not { } icon)
        {
            return;
        }
        // The check mark is green by itself; the other icons are white.
        using (GUIScope.Color(status == HealthStatus.Healthy ? Color.white : ColorOf(status)))
        {
            GUI.DrawTexture(rect, icon);
        }
    }

    /// <summary>The status of <paramref name="mods"/> together, which is that of the worst.</summary>
    internal static HealthStatus Worst(IEnumerable<ModHealth<ModContentPack>> mods) =>
        mods.Select(health => health.Status).DefaultIfEmpty(HealthStatus.Healthy).Max();

    /// <summary>A sentence about <paramref name="mods"/> together.</summary>
    internal static string Summarize(IReadOnlyCollection<ModHealth<ModContentPack>> mods)
    {
        var broken = mods.Count(health => health.Status == HealthStatus.Broken);
        var degraded = mods.Count(health => health.Status == HealthStatus.Degraded);
        return broken > 0 ? LanguageData.Health.Summary.Broken(broken, degraded)
            : degraded > 0 ? LanguageData.Health.Summary.Degraded(degraded)
            : LanguageData.Health.Summary.Healthy;
    }

    /// <summary>
    /// Draws <paramref name="text"/> at the top of <paramref name="rect"/> and takes the space it
    /// needs off it.
    /// </summary>
    internal static void DrawText(ref Rect rect, string text)
    {
        var height = Verse.Text.CalcHeight(text, rect.width);
        Widgets.Label(new Rect(rect.x, rect.y, rect.width, height), text);
        rect.yMin += height + Gap;
    }

    /// <summary>
    /// Like <see cref="DrawText"/>, with an icon before the text that says whether what belongs to it
    /// is expanded.
    /// </summary>
    /// <returns>Whether it was clicked, which should expand or collapse it.</returns>
    internal static bool DrawExpandable(ref Rect rect, bool isExpanded, string text)
    {
        var row = rect;
        GUI.DrawTexture(
            new Rect(rect.x, rect.y + 2f, IconSize, IconSize),
            isExpanded ? TexButton.Collapse : TexButton.Reveal
        );
        rect.xMin += IconSize + Gap;
        DrawText(ref rect, text);
        rect.xMin -= IconSize + Gap;
        row.yMax = rect.yMin - Gap;
        Widgets.DrawHighlightIfMouseover(row);
        return Widgets.ButtonInvisible(row);
    }

    /// <summary>
    /// Like <see cref="DrawText"/>, with the icon of <paramref name="status"/> before the text.
    /// </summary>
    internal static void DrawStatusText(ref Rect rect, HealthStatus status, string text)
    {
        DrawIcon(new Rect(rect.x, rect.y + 2f, IconSize, IconSize), status);
        rect.xMin += IconSize + Gap;
        DrawText(ref rect, text);
        rect.xMin -= IconSize + Gap;
    }
}
