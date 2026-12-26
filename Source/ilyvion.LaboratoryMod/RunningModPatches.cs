// RunningModPatches.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The patches and integrations that the running mods had in place when this was created.
/// </summary>
internal sealed class RunningModPatches
{
    private readonly ILookup<ModContentPack?, PatchSet> _patchSets;
    private readonly ILookup<PatchSet, string> _patchedMethods;
    private readonly ILookup<ModContentPack?, IntegrationResult> _integrations;

    internal RunningModPatches()
    {
        var patchSets = DiagnosticsRegistry.Current.GetPatchSets();
        _patchSets = patchSets.ToLookup(set => RunningModHealth.ModOf(set.Assembly));
        // The integrations with a problem are among the mod's events.
        _integrations = DiagnosticsRegistry
            .Current.GetIntegrations()
            .Where(result =>
                result.Integration.Status
                    is ModIntegrationStatus.Active
                        or ModIntegrationStatus.ModNotActive
            )
            .ToLookup(result => RunningModHealth.ModOf(result.Source));
        _patchedMethods = AppliedPatches.Describe(
            patchSets.Concat(_integrations.SelectMany(results => results).Select(r => r.Patches))
        );
    }

    /// <summary>
    /// Whether <paramref name="mod"/> applied its patches with the library. If not, its patches
    /// aren't known.
    /// </summary>
    internal bool KnowsPatchesOf(ModContentPack? mod) => _patchSets.Contains(mod);

    /// <summary>
    /// Describes each method that <paramref name="mod"/> has patched, without the ones patched by
    /// its integrations.
    /// </summary>
    internal List<string> PatchedMethodsOf(ModContentPack? mod) =>
        [.. _patchSets[mod].SelectMany(set => _patchedMethods[set]).Distinct()];

    /// <summary>Describes each method that <paramref name="integration"/> has patched.</summary>
    internal List<string> PatchedMethodsOf(IntegrationResult integration) =>
        [.. _patchedMethods[integration.Patches]];

    /// <summary>
    /// The integrations of <paramref name="mod"/> that are active, or skipped because the other mod
    /// isn't.
    /// </summary>
    internal IEnumerable<IntegrationResult> IntegrationsOf(ModContentPack? mod) =>
        _integrations[mod];
}
