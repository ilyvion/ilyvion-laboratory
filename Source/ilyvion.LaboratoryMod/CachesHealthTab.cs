// CachesHealthTab.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The cached values of mods whose updates fail, or have failed since the game was started, and how
/// often the caches of each mod are used and updated while the <see cref="HealthWindow"/> is open.
/// </summary>
internal sealed class CachesHealthTab : LiveHealthTab
{
    private ILookup<ModContentPack?, CacheUse> _uses = Enumerable
        .Empty<CacheUse>()
        .ToLookup(_ => (ModContentPack?)null);

    public override string Title => LanguageData.Health.Tab.Caches;

    protected override object? Source => CacheMeter.Current;

    internal override HealthReportSection? ReportSection
    {
        get
        {
            RefreshIfNeeded();
            return new(
                "Cache hit rates",
                [.. ListedMods.Where(health => _uses.Contains(health.Mod)).Select(ReportItem)]
            );
        }
    }

    private static IEnumerable<CacheUpdateFailedEvent> FailuresOf(
        ModHealth<ModContentPack> health
    ) => health.Events.OfType<CacheUpdateFailedEvent>();

    protected override bool HasContents(ModHealth<ModContentPack> health) =>
        FailuresOf(health).Any() || _uses.Contains(health.Mod);

    // By name, so that the lines don't change places while the counts go up.
    protected override void Refresh() =>
        _uses = (CacheMeter.Current?.GetUses() ?? [])
            .OrderBy(use => use.Name, StringComparer.Ordinal)
            .ToLookup(use => ModOf(use.Owner));

    private (int Hits, int Updates) TotalOf(ModContentPack? mod) =>
        (_uses[mod].Sum(use => use.Hits), _uses[mod].Sum(use => use.Updates));

    // A cache is only listed once it has been used or updated.
    private static string FormatRate(int hits, int updates, CultureInfo culture) =>
        (hits * 100d / ((double)hits + updates)).ToString("0.0", culture) + "%";

    private static string Describe(int hits, int updates) =>
        LanguageData.Health.Caches.Counts(
            FormatRate(hits, updates, CultureInfo.CurrentCulture),
            hits,
            updates
        );

    protected override void DrawMod(ref Rect rect, ModHealth<ModContentPack> health)
    {
        DrawEvents(ref rect, FailuresOf(health));
        if (!_uses.Contains(health.Mod))
        {
            return;
        }

        var (hits, updates) = TotalOf(health.Mod);
        HealthDisplay.DrawText(ref rect, LanguageData.Health.Caches.Total(Describe(hits, updates)));
        // With all mods selected, the lists would bury the problems of the mods further down.
        if (ShowsAllMods)
        {
            return;
        }
        foreach (var use in _uses[health.Mod])
        {
            HealthDisplay.DrawText(ref rect, use.Name);
            rect.xMin += Indent;
            HealthDisplay.DrawText(ref rect, Describe(use.Hits, use.Updates));
            rect.xMin -= Indent;
        }
    }

    private static string ReportLine(string name, int hits, int updates) =>
        $"{name}: {FormatRate(hits, updates, CultureInfo.InvariantCulture)} ({hits} hits, {updates} updates)";

    private string ReportItem(ModHealth<ModContentPack> health)
    {
        var (hits, updates) = TotalOf(health.Mod);
        return string.Join(
            "\n",
            [
                health.Mod?.Name ?? "Unknown mod",
                ReportLine("All caches together", hits, updates),
                .. _uses[health.Mod].Select(use => ReportLine(use.Name, use.Hits, use.Updates)),
            ]
        );
    }
}
