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
        foreach (var text in TextsOf(changes))
        {
            HealthDisplay.DrawText(ref remaining, text);
        }
        scrollView.Height = remaining.y;
    }

    private IEnumerable<string> TextsOf(ChangesSinceSave changes)
    {
        if (ShowsAllMods)
        {
            if (changes.GameChanged)
            {
                yield return LanguageData.Health.SaveChanges.Game(
                    changes.OldGameVersion,
                    changes.GameVersion
                );
            }
            if (changes.Mods == null)
            {
                yield return LanguageData.Health.SaveChanges.NotSaved;
                yield break;
            }
            yield return changes.Mods.Count == 0
                ? LanguageData.Health.SaveChanges.None
                : LanguageData.Health.SaveChanges.Total(changes.Mods.Count);
        }
        foreach (var change in SelectedOf(changes))
        {
            yield return Describe(change);
        }
    }

    private static string Describe(ModChange change)
    {
        var name = change.Mod.Name;
        return change.Kind switch
        {
            ModChangeKind.Version => LanguageData.Health.SaveChanges.Version(
                name,
                change.OldVersion,
                change.Mod.Version
            ),
            ModChangeKind.Files => LanguageData.Health.SaveChanges.Files(name),
            ModChangeKind.Added => LanguageData.Health.SaveChanges.Added(name),
            ModChangeKind.Removed => LanguageData.Health.SaveChanges.Removed(name),
            ModChangeKind.Unknown => LanguageData.Health.SaveChanges.Unknown(name),
            _ => throw new InvalidOperationException($"Unknown kind {change.Kind}"),
        };
    }
}
