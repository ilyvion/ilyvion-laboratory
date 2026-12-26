// PatchProblemsSection.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.UI;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The part of the settings page that lists the events in the <see cref="DiagnosticsRegistry"/>,
/// grouped by mod, or the <see cref="FakePatchProblems"/> while some are shown.
/// </summary>
internal sealed class PatchProblemsSection
{
    private const float Gap = 6f;
    private const float Indent = 12f;
    private const float ButtonHeight = 30f;

    private readonly ScrollViewStatus _scrollStatus = new();

    /// <summary>
    /// Puts text on the clipboard. Tests substitute it, to leave the player's clipboard alone.
    /// </summary>
    internal static Action<string> CopyToClipboard { get; set; } =
        text => GUIUtility.systemCopyBuffer = text;

    internal static List<IGrouping<ModContentPack?, DiagnosticEvent>> GetGroups() =>
        DiagnosticsRegistry.GroupByMod(
            FakePatchProblems.Shown ?? DiagnosticsRegistry.Current.GetEvents(),
            ModOf
        );

    private static ModContentPack? ModOf(Assembly assembly) =>
        LoadedModManager.RunningMods.FirstOrDefault(mod =>
            mod.assemblies.loadedAssemblies.Contains(assembly)
        );

    internal void Draw(Rect rect)
    {
        var groups = GetGroups();

        DrawText(ref rect, LanguageData.Diagnostics.Settings.Title);
        if (groups.Count == 0)
        {
            using (GUIScope.Color(Color.gray))
            {
                DrawText(ref rect, LanguageData.Diagnostics.Settings.None);
            }
            return;
        }

        var buttonRect = new Rect(rect.x, rect.y, rect.width, ButtonHeight);
        TooltipHandler.TipRegion(buttonRect, LanguageData.Diagnostics.Settings.Copy.Tip);
        if (Widgets.ButtonText(buttonRect, LanguageData.Diagnostics.Settings.Copy.Self))
        {
            CopyToClipboard(DiagnosticsRegistry.FormatReport(groups, mod => mod.Name));
            Messages.Message(
                LanguageData.Diagnostics.Settings.Copy.Done,
                MessageTypeDefOf.TaskCompletion,
                historical: false
            );
        }
        rect.yMin += ButtonHeight + Gap;

        DrawGroups(rect, groups);
    }

    private void DrawGroups(Rect rect, List<IGrouping<ModContentPack?, DiagnosticEvent>> groups)
    {
        using var scrollView = GUIScope.ScrollView(rect, _scrollStatus);
        var remaining = scrollView.ViewRect;
        foreach (var group in groups)
        {
            DrawText(ref remaining, group.Key?.Name ?? LanguageData.Diagnostics.UnknownMod);
            remaining.xMin += Indent;
            foreach (var diagnosticEvent in group)
            {
                DrawText(ref remaining, diagnosticEvent.DisplayText);
            }
            remaining.xMin -= Indent;
        }
        scrollView.Height = remaining.y;
    }

    /// <summary>
    /// Draws <paramref name="text"/> at the top of <paramref name="rect"/> and takes the space it
    /// needs off it.
    /// </summary>
    private static void DrawText(ref Rect rect, string text)
    {
        var height = Verse.Text.CalcHeight(text, rect.width);
        Widgets.Label(new Rect(rect.x, rect.y, rect.width, height), text);
        rect.yMin += height + Gap;
    }
}
