// CachesHealthTab.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The cached values of mods whose updates fail, or have failed since the game was started.
/// </summary>
internal sealed class CachesHealthTab : ModListHealthTab
{
    public override string Title => LanguageData.Health.Tab.Caches;

    internal override HealthReportSection? ReportSection => null;

    private static IEnumerable<CacheUpdateFailedEvent> FailuresOf(
        ModHealth<ModContentPack> health
    ) => health.Events.OfType<CacheUpdateFailedEvent>();

    protected override bool HasContents(ModHealth<ModContentPack> health) =>
        FailuresOf(health).Any();

    protected override void DrawMod(ref Rect rect, ModHealth<ModContentPack> health) =>
        DrawEvents(ref rect, FailuresOf(health));
}
