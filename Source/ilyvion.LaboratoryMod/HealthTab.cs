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
/// The patches that mods could not apply, their integrations with other mods, and the patches that
/// are in place.
/// </summary>
internal sealed class PatchesHealthTab : HealthTab
{
    private const float Indent = 12f;

    // Mods apply their patches while the game starts, so finding them once is enough.
    private RunningModPatches Patches => field ??= new RunningModPatches();

    public override string Title => LanguageData.Health.Tab.Patches;

    public override bool Show => Mods.Any(HasContents);

    internal override HealthReportSection? ReportSection =>
        new("Patches in place", [.. Mods.Where(HasPatchesOrIntegrations).Select(ReportItem)]);

    private static IEnumerable<PatchProblemEvent> ProblemsOf(ModHealth<ModContentPack> health) =>
        health.Events.OfType<PatchProblemEvent>();

    private bool HasContents(ModHealth<ModContentPack> health) =>
        ProblemsOf(health).Any() || HasPatchesOrIntegrations(health);

    private bool HasPatchesOrIntegrations(ModHealth<ModContentPack> health) =>
        Patches.KnowsPatchesOf(health.Mod) || Patches.IntegrationsOf(health.Mod).Any();

    private string ReportItem(ModHealth<ModContentPack> health)
    {
        List<string> lines = [health.Mod?.Name ?? "Unknown mod"];
        foreach (var result in Patches.IntegrationsOf(health.Mod))
        {
            var integration = result.Integration;
            if (integration.Status != ModIntegrationStatus.Active)
            {
                lines.Add(
                    $"Integration with {integration.PackageId}: skipped, the mod isn't active"
                );
                continue;
            }
            var patched = Patches.PatchedMethodsOf(result);
            lines.Add($"Integration with {integration.ModName} ({integration.PackageId}): active");
            lines.Add($"  Patched methods: {patched.Count}");
            lines.AddRange(patched.Select(method => $"  {method}"));
        }
        if (Patches.KnowsPatchesOf(health.Mod))
        {
            var methods = Patches.PatchedMethodsOf(health.Mod);
            lines.Add($"Methods patched by the mod itself: {methods.Count}");
            lines.AddRange(methods);
        }
        return string.Join("\n", lines);
    }

    private void DrawIntegrationsAndPatches(ref Rect rect, ModContentPack? mod)
    {
        foreach (var result in Patches.IntegrationsOf(mod))
        {
            var integration = result.Integration;
            if (integration.Status == ModIntegrationStatus.Active)
            {
                HealthDisplay.DrawStatusText(
                    ref rect,
                    HealthStatus.Healthy,
                    LanguageData.Health.Patches.IntegrationActive(integration.ModName)
                );
                rect.xMin += Indent;
                var patched = Patches.PatchedMethodsOf(result);
                DrawPatchedMethods(
                    ref rect,
                    LanguageData.Health.Patches.AppliedByIntegration(patched.Count),
                    patched
                );
                rect.xMin -= Indent;
            }
            else
            {
                HealthDisplay.DrawText(
                    ref rect,
                    LanguageData.Health.Patches.IntegrationNotNeeded(integration.PackageId)
                );
            }
        }

        if (Patches.KnowsPatchesOf(mod))
        {
            var patched = Patches.PatchedMethodsOf(mod);
            DrawPatchedMethods(
                ref rect,
                LanguageData.Health.Patches.AppliedByMod(patched.Count),
                patched
            );
        }
    }

    private void DrawPatchedMethods(ref Rect rect, string title, List<string> methods)
    {
        HealthDisplay.DrawText(ref rect, title);
        // With all mods selected, the lists would bury the problems of the mods further down.
        if (!ShowsAllMods)
        {
            rect.xMin += Indent;
            foreach (var method in methods)
            {
                HealthDisplay.DrawText(ref rect, method);
            }
            rect.xMin -= Indent;
        }
    }

    public override void DoTabContents(Rect inRect)
    {
        using var scrollView = GUIScope.ScrollView(inRect.ContractedBy(10f), ScrollStatus);
        var remaining = scrollView.ViewRect;
        foreach (var health in Mods.Where(HasContents))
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
            DrawIntegrationsAndPatches(ref remaining, health.Mod);
            if (ShowsAllMods)
            {
                remaining.xMin -= Indent;
            }
        }
        scrollView.Height = remaining.y;
    }
}
