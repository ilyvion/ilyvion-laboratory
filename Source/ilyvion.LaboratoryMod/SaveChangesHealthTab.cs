// SaveChangesHealthTab.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.UI;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The mods that changed since the save of the current game was written. With all mods selected, this
/// includes the ones that don't use the Laboratory.
/// </summary>
internal sealed class SaveChangesHealthTab : HealthTab
{
    // Finding a mod goes through all installed ones, which is too slow for each frame. The pages of a
    // removed mod can differ between saves, so its package ID isn't enough as a key.
    private readonly Dictionary<ModSnapshot, List<ModPageLink>> _links = [];

    public override string Title => LanguageData.Health.Tab.SaveChanges;

    internal override HealthReportSection? ReportSection => SavedModVersions.Changes?.ReportSection;

    public override bool Show =>
        SavedModVersions.Changes is { } changes && (ShowsAllMods || SelectedOf(changes).Any());

    private IEnumerable<ModChange> SelectedOf(ChangesSinceSave changes) =>
        (changes.Mods ?? []).Where(change =>
            ShowsAllMods
            || Mods.Any(health =>
                string.Equals(
                    health.Mod?.PackageIdPlayerFacing,
                    change.Mod.PackageId,
                    StringComparison.OrdinalIgnoreCase
                )
            )
        );

    public override void DoTabContents(Rect inRect)
    {
        if (SavedModVersions.Changes is not { } changes)
        {
            return;
        }
        using var scrollView = GUIScope.ScrollView(inRect.ContractedBy(10f), ScrollStatus);
        var remaining = scrollView.ViewRect;
        // Neither good nor bad, so nothing has an icon.
        if (ShowsAllMods)
        {
            foreach (var text in Summarize(changes))
            {
                HealthDisplay.DrawText(ref remaining, text);
            }
        }
        foreach (var change in SelectedOf(changes))
        {
            DrawChange(ref remaining, change);
        }
        scrollView.Height = remaining.y;
    }

    private static IEnumerable<string> Summarize(ChangesSinceSave changes)
    {
        if (changes.GameChanged)
        {
            yield return LanguageData.Health.SaveChanges.Game(
                changes.OldGameVersion,
                changes.GameVersion
            );
        }
        yield return changes.Mods == null ? LanguageData.Health.SaveChanges.NotSaved
        : changes.Mods.Count == 0 ? LanguageData.Health.SaveChanges.None
        : LanguageData.Health.SaveChanges.Total(changes.Mods.Count);
    }

    /// <summary>Draws a change, with buttons that open the pages of the mod if it has any.</summary>
    private void DrawChange(ref Rect rect, ModChange change)
    {
        var text = Describe(change);
        var links = LinksOf(change.Mod);
        if (links.Count == 0)
        {
            HealthDisplay.DrawText(ref rect, text);
            return;
        }

        var textRect = rect with { height = ModPages.RowHeight };
        ModPages.DrawButtons(ref textRect, links);
        // Not measured with TextCache, whose use would show up among the cached values of mods.
        textRect.height = Mathf.Max(
            ModPages.RowHeight,
            Verse.Text.CalcHeight(text, textRect.width)
        );
        using (GUIScope.TextAnchor(TextAnchor.MiddleLeft))
        {
            Widgets.Label(textRect, text);
        }
        Widgets.DrawHighlightIfMouseover(rect with { height = textRect.height });
        rect.yMin += textRect.height + HealthDisplay.Gap;
    }

    private List<ModPageLink> LinksOf(ModSnapshot mod)
    {
        if (!_links.TryGetValue(mod, out var links))
        {
            links = ModPages.ChangeLinksOf(mod);
            _links.Add(mod, links);
        }
        return links;
    }

    private static string Describe(ModChange change)
    {
        VerbatimDetails details = new();
        var name = details.Add(change.Mod.Name);
        return details.InsertInto(
            change.Kind switch
            {
                ModChangeKind.Version => LanguageData.Health.SaveChanges.Version(
                    name,
                    details.Add(change.OldVersion),
                    details.Add(change.Mod.Version)
                ),
                ModChangeKind.Files => LanguageData.Health.SaveChanges.Files(name),
                ModChangeKind.Added => LanguageData.Health.SaveChanges.Added(name),
                ModChangeKind.Removed => LanguageData.Health.SaveChanges.Removed(name),
                ModChangeKind.Unknown => LanguageData.Health.SaveChanges.Unknown(name),
                _ => throw new InvalidOperationException($"Unknown kind {change.Kind}"),
            }
        );
    }
}
