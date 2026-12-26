// HealthTab.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.UI;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// A subsystem's part of the <see cref="HealthWindow"/>. It is hidden while
/// <see cref="Tab.Show"/> says that it has nothing about the selected mods.
/// </summary>
internal abstract class HealthTab : Tab
{
    protected ScrollViewStatus ScrollStatus { get; private set; } = new();

    /// <summary>
    /// The mods selected in the window: all of them, or a single one.
    /// </summary>
    protected IReadOnlyList<ModHealth<ModContentPack>> Mods { get; private set; } = [];

    /// <summary>
    /// Whether every mod is selected, so that the contents have to say which mod they are about.
    /// </summary>
    protected bool ShowsAllMods { get; private set; }

    /// <summary>Called by the window each time before it draws its tabs.</summary>
    internal void SetMods(IReadOnlyList<ModHealth<ModContentPack>> mods, bool showsAllMods)
    {
        Mods = mods;
        ShowsAllMods = showsAllMods;
    }

    internal void ScrollToTop() => ScrollStatus = new();

    /// <summary>
    /// What the copied health report says about the subsystem and the selected mods, or
    /// <see langword="null"/> for nothing. The report lists the mods' events by itself, so this only
    /// has the data that isn't recorded as events.
    /// </summary>
    internal abstract HealthReportSection? ReportSection { get; }

    /// <summary>
    /// A tab for every subsystem, in the order in which they are shown. The
    /// <see cref="HealthWindow"/> and the copied health report both use them.
    /// </summary>
    internal static IReadOnlyList<HealthTab> CreateAll() => [new PatchesHealthTab()];
}

/// <summary>
/// The patches that mods could not apply.
/// </summary>
internal sealed class PatchesHealthTab : HealthTab
{
    private const float Indent = 12f;

    public override string Title => LanguageData.Health.Tab.Patches;

    public override bool Show => Mods.Any(health => ProblemsOf(health).Any());

    internal override HealthReportSection? ReportSection => null;

    private static IEnumerable<PatchProblemEvent> ProblemsOf(ModHealth<ModContentPack> health) =>
        health.Events.OfType<PatchProblemEvent>();

    public override void DoTabContents(Rect inRect)
    {
        using var scrollView = GUIScope.ScrollView(inRect.ContractedBy(10f), ScrollStatus);
        var remaining = scrollView.ViewRect;
        foreach (var health in Mods.Where(health => ProblemsOf(health).Any()))
        {
            if (ShowsAllMods)
            {
                HealthDisplay.DrawText(
                    ref remaining,
                    health.Mod?.Name ?? LanguageData.Diagnostics.UnknownMod
                );
                remaining.xMin += Indent;
            }
            foreach (var problem in ProblemsOf(health))
            {
                HealthDisplay.DrawStatusText(ref remaining, problem.Status, problem.DisplayText);
            }
            if (ShowsAllMods)
            {
                remaining.xMin -= Indent;
            }
        }
        scrollView.Height = remaining.y;
    }
}
