// HealthTab.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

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
    internal static IReadOnlyList<HealthTab> CreateAll() =>
        [
            new PatchesHealthTab(),
            new FeaturesHealthTab(),
            new VersionsHealthTab(),
            new LoadOrderHealthTab(),
            new CoroutinesHealthTab(),
            new CachesHealthTab(),
            new ProfilingHealthTab(),
            new InjectedFieldsHealthTab(),
            new BackCompatHealthTab(),
            new SaveChangesHealthTab(),
            new EarlierReportsHealthTab(),
            new DebugLogHealthTab(),
        ];
}

/// <summary>
/// A tab that lists what it has about each of the selected mods, one mod after the other.
/// </summary>
internal abstract class ModListHealthTab : HealthTab
{
    protected const float Indent = 12f;

    public override bool Show => ListedMods.Any(HasContents);

    /// <summary>The mods to list if there is anything about them.</summary>
    protected virtual IEnumerable<ModHealth<ModContentPack>> ListedMods => Mods;

    /// <summary>
    /// The mods and, if all are selected, the unknown one, which the window only lists when it has
    /// events.
    /// </summary>
    protected IEnumerable<ModHealth<ModContentPack>> ModsAndUnknownOne =>
        ShowsAllMods && Mods.All(health => health.Mod != null)
            ? Mods.Append(new ModHealth<ModContentPack>(null, []))
            : Mods;

    /// <summary>Whether there is anything to list about a mod.</summary>
    protected abstract bool HasContents(ModHealth<ModContentPack> health);

    /// <summary>
    /// Draws what there is about a mod at the top of <paramref name="rect"/>, and takes the space it
    /// needs off it.
    /// </summary>
    protected abstract void DrawMod(ref Rect rect, ModHealth<ModContentPack> health);

    /// <summary>Draws <paramref name="events"/> like <see cref="DrawMod"/>.</summary>
    protected static void DrawEvents(ref Rect rect, IEnumerable<DiagnosticEvent> events)
    {
        foreach (var diagnosticEvent in events)
        {
            HealthDisplay.DrawStatusText(
                ref rect,
                diagnosticEvent.Status,
                diagnosticEvent.DisplayText
            );
        }
    }

    public override void DoTabContents(Rect inRect)
    {
        using var scrollView = GUIScope.ScrollView(inRect.ContractedBy(10f), ScrollStatus);
        var remaining = scrollView.ViewRect;
        foreach (var health in ListedMods.Where(HasContents))
        {
            if (ShowsAllMods)
            {
                HealthDisplay.DrawText(
                    ref remaining,
                    health.Mod?.Name ?? LanguageData.Diagnostics.UnknownMod
                );
                remaining.xMin += Indent;
            }
            DrawMod(ref remaining, health);
            if (ShowsAllMods)
            {
                remaining.xMin -= Indent;
            }
        }
        scrollView.Height = remaining.y;
    }
}

/// <summary>
/// A tab with data that changes while the game runs, which is read again a few times per second.
/// </summary>
internal abstract class LiveHealthTab : ModListHealthTab
{
    // Often enough to look live, and seldom enough to be readable.
    private const float RefreshInterval = 0.25f;

    private readonly Dictionary<Assembly, ModContentPack?> _mods = [];
    private object? _source;
    private RealTimeThrottle _refreshThrottle;

    public override bool Show
    {
        get
        {
            RefreshIfNeeded();
            return base.Show;
        }
    }

    protected override IEnumerable<ModHealth<ModContentPack>> ListedMods => ModsAndUnknownOne;

    /// <summary>
    /// The object that the data comes from. The data is read again immediately when it is another
    /// one.
    /// </summary>
    protected abstract object? Source { get; }

    /// <summary>Reads the data again.</summary>
    protected abstract void Refresh();

    /// <summary>Has the data read again before the tab is drawn the next time.</summary>
    protected void RefreshSoon() => _refreshThrottle = default;

    protected void RefreshIfNeeded()
    {
        var source = Source;
        if (source != _source)
        {
            _source = source;
            RefreshSoon();
        }
        if (RealTimeThrottle.Every(ref _refreshThrottle, RefreshInterval))
        {
            Refresh();
        }
    }

    protected ModContentPack? ModOf(Assembly assembly)
    {
        if (!_mods.TryGetValue(assembly, out var mod))
        {
            _mods[assembly] = mod = RunningModHealth.ModOf(assembly);
        }
        return mod;
    }
}

/// <summary>
/// The Harmony and XML patches that mods could not apply, their integrations with other mods, and the patches that
/// are in place.
/// </summary>
internal sealed class PatchesHealthTab : ModListHealthTab
{
    // Mods apply their patches while the game starts, so finding them once is enough.
    private RunningModPatches Patches => field ??= new RunningModPatches();

    // The methods whose patches of other mods are shown.
    private readonly HashSet<MethodBase> _expandedMethods = [];

    public override string Title => LanguageData.Health.Tab.Patches;

    internal override HealthReportSection? ReportSection =>
        new("Patches in place", [.. Mods.Where(HasPatchesOrIntegrations).Select(ReportItem)]);

    private static IEnumerable<PatchProblemEvent> ProblemsOf(ModHealth<ModContentPack> health) =>
        health.Events.OfType<PatchProblemEvent>();

    protected override bool HasContents(ModHealth<ModContentPack> health) =>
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
            lines.Add($"Integration with {integration.ModName} ({integration.PackageId}): active");
            if (result.Patches == null)
            {
                continue;
            }
            var patched = Patches.PatchedMethodsOf(result);
            lines.Add($"  Patched methods: {patched.Count}");
            lines.AddRange(ReportLines(patched, health.Mod).Select(line => $"  {line}"));
        }
        if (Patches.KnowsPatchesOf(health.Mod))
        {
            var methods = Patches.PatchedMethodsOf(health.Mod);
            lines.Add($"Methods patched by the mod itself: {methods.Count}");
            lines.AddRange(ReportLines(methods, health.Mod));
        }
        return string.Join("\n", lines);
    }

    private IEnumerable<string> ReportLines(List<PatchedMethod> methods, ModContentPack? mod)
    {
        foreach (var method in methods)
        {
            yield return method.Text;
            if (method.Obsolete is { } obsolete)
            {
                yield return string.IsNullOrWhiteSpace(obsolete.Message)
                    ? "  Marked as obsolete"
                    : $"  Marked as obsolete: {obsolete.Message}";
            }
            if (method.AlwaysReplaced)
            {
                yield return "  Always replaced: a prefix always returns false";
            }
            var others = Patches.OtherModsPatchesOn(method.Method, mod);
            if (others.Count > 0)
            {
                yield return "  Also patched by: "
                    + string.Join(
                        "; ",
                        others.Select(other =>
                            $"{other.ModName ?? "Unknown mod"} [{other.HarmonyId}] ({other.Kinds}"
                            + (other.AlwaysReplace ? "; a prefix always returns false)" : ")")
                        )
                    );
            }
        }
    }

    private void DrawIntegrationsAndPatches(ref Rect rect, ModContentPack? mod)
    {
        foreach (var result in Patches.IntegrationsOf(mod))
        {
            var integration = result.Integration;
            VerbatimDetails details = new();
            if (integration.Status == ModIntegrationStatus.Active)
            {
                HealthDisplay.DrawStatusText(
                    ref rect,
                    HealthStatus.Healthy,
                    details.InsertInto(
                        LanguageData.Health.Patches.IntegrationActive(
                            details.Add(integration.ModName)
                        )
                    )
                );
                if (result.Patches == null)
                {
                    continue;
                }
                rect.xMin += Indent;
                var patched = Patches.PatchedMethodsOf(result);
                DrawPatchedMethods(
                    ref rect,
                    LanguageData.Health.Patches.AppliedByIntegration(patched.Count),
                    patched,
                    mod
                );
                rect.xMin -= Indent;
            }
            else
            {
                HealthDisplay.DrawText(
                    ref rect,
                    details.InsertInto(
                        LanguageData.Health.Patches.IntegrationNotNeeded(
                            details.Add(integration.PackageId)
                        )
                    )
                );
            }
        }

        if (Patches.KnowsPatchesOf(mod))
        {
            var patched = Patches.PatchedMethodsOf(mod);
            DrawPatchedMethods(
                ref rect,
                LanguageData.Health.Patches.AppliedByMod(patched.Count),
                patched,
                mod
            );
        }
    }

    private void DrawPatchedMethods(
        ref Rect rect,
        string title,
        List<PatchedMethod> methods,
        ModContentPack? mod
    )
    {
        HealthDisplay.DrawText(ref rect, title);
        // With all mods selected, the lists would bury the problems of the mods further down.
        if (!ShowsAllMods)
        {
            rect.xMin += Indent;
            foreach (var method in methods)
            {
                HealthDisplay.DrawText(ref rect, method.Text);
                rect.xMin += Indent;
                if (method.Obsolete != null)
                {
                    HealthDisplay.DrawText(ref rect, LanguageData.Health.Patches.Obsolete);
                }
                DrawAlwaysReplacedBy(ref rect, method, mod);
                DrawOtherModsPatches(ref rect, method.Method, mod);
                rect.xMin -= Indent;
            }
            rect.xMin -= Indent;
        }
    }

    // Without a status, since a mod can do this on purpose. Shown even if the other mods aren't
    // listed, since it can be why a patch has no effect.
    private void DrawAlwaysReplacedBy(ref Rect rect, PatchedMethod method, ModContentPack? mod)
    {
        var names = Patches
            .OtherModsPatchesOn(method.Method, mod)
            .Where(other => other.AlwaysReplace)
            .Select(other =>
                other.ModName ?? $"{LanguageData.Diagnostics.UnknownMod} [{other.HarmonyId}]"
            );
        if (method.AlwaysReplaced)
        {
            names = names.Prepend(mod?.Name ?? LanguageData.Diagnostics.UnknownMod);
        }
        foreach (var name in names.Distinct())
        {
            VerbatimDetails details = new();
            HealthDisplay.DrawText(
                ref rect,
                details.InsertInto(LanguageData.Health.Patches.AlwaysReplaced(details.Add(name)))
            );
        }
    }

    // Without a status, since mods that patch the same method usually work together.
    private void DrawOtherModsPatches(ref Rect rect, MethodBase method, ModContentPack? mod)
    {
        var others = Patches.OtherModsPatchesOn(method, mod);
        if (others.Count == 0)
        {
            return;
        }

        var isExpanded = _expandedMethods.Contains(method);
        var modCount = others.Select(other => other.ModName ?? other.HarmonyId).Distinct().Count();
        var clicked = HealthDisplay.DrawExpandable(
            ref rect,
            isExpanded,
            LanguageData.Health.Patches.OtherMods(modCount)
        );
        if (isExpanded)
        {
            rect.xMin += Indent;
            foreach (var other in others)
            {
                HealthDisplay.DrawText(
                    ref rect,
                    $"{other.ModName ?? LanguageData.Diagnostics.UnknownMod} [{other.HarmonyId}]: {other.Kinds}"
                );
            }
            rect.xMin -= Indent;
        }
        if (clicked)
        {
            _ = isExpanded ? _expandedMethods.Remove(method) : _expandedMethods.Add(method);
        }
    }

    protected override void DrawMod(ref Rect rect, ModHealth<ModContentPack> health)
    {
        DrawEvents(ref rect, ProblemsOf(health));
        DrawIntegrationsAndPatches(ref rect, health.Mod);
    }
}

/// <summary>
/// The features, callbacks and queued actions that have failed, and the features that are turned off
/// by their <see cref="FailureGuard"/>.
/// </summary>
internal sealed class FeaturesHealthTab : ModListHealthTab
{
    public override string Title => LanguageData.Health.Tab.Features;

    internal override HealthReportSection? ReportSection => null;

    private static IEnumerable<FeatureFailedEvent> FailuresOf(ModHealth<ModContentPack> health) =>
        health.Events.OfType<FeatureFailedEvent>();

    protected override bool HasContents(ModHealth<ModContentPack> health) =>
        FailuresOf(health).Any();

    protected override void DrawMod(ref Rect rect, ModHealth<ModContentPack> health) =>
        DrawEvents(ref rect, FailuresOf(health));
}

/// <summary>
/// The mods that load before the Laboratory, but should load after it.
/// </summary>
internal sealed class LoadOrderHealthTab : ModListHealthTab
{
    public override string Title => LanguageData.Health.Tab.LoadOrder;

    internal override HealthReportSection? ReportSection => null;

    private static IEnumerable<LoadedTooEarlyEvent> ProblemsOf(ModHealth<ModContentPack> health) =>
        health.Events.OfType<LoadedTooEarlyEvent>();

    protected override bool HasContents(ModHealth<ModContentPack> health) =>
        ProblemsOf(health).Any();

    protected override void DrawMod(ref Rect rect, ModHealth<ModContentPack> health) =>
        DrawEvents(ref rect, ProblemsOf(health));
}

/// <summary>
/// The versions of other mods that mods work with, compared with the installed ones.
/// </summary>
internal sealed class VersionsHealthTab : ModListHealthTab
{
    public override string Title => LanguageData.Health.Tab.Versions;

    internal override HealthReportSection? ReportSection =>
        new(
            "Version checks without problems",
            [
                .. Mods.SelectMany(health => RunningVersionChecks.WithoutMismatchOf(health.Mod))
                    .Select(check => check.ReportText),
            ]
        );

    private static IEnumerable<VersionMismatchEvent> MismatchesOf(
        ModHealth<ModContentPack> health
    ) => health.Events.OfType<VersionMismatchEvent>();

    protected override bool HasContents(ModHealth<ModContentPack> health) =>
        MismatchesOf(health).Any() || RunningVersionChecks.WithoutMismatchOf(health.Mod).Any();

    protected override void DrawMod(ref Rect rect, ModHealth<ModContentPack> health)
    {
        DrawEvents(ref rect, MismatchesOf(health));
        foreach (var check in RunningVersionChecks.WithoutMismatchOf(health.Mod))
        {
            if (check.InstalledVersion != null)
            {
                HealthDisplay.DrawStatusText(ref rect, HealthStatus.Healthy, check.DisplayText);
            }
            else
            {
                // Neither good nor bad, so it has no icon.
                HealthDisplay.DrawText(ref rect, check.DisplayText);
            }
        }
    }
}
