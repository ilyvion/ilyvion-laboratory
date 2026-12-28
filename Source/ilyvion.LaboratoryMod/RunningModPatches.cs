// RunningModPatches.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The patches that a mod has on a method that another mod has patched too.
/// </summary>
/// <param name="ModName">The mod's name, or <see langword="null"/> if it isn't known.</param>
/// <param name="HarmonyId">The Harmony id the patches are applied with.</param>
/// <param name="Kinds">The kinds of patches, such as 'prefix, postfix'.</param>
/// <param name="AlwaysReplace">
/// Whether one of them is a prefix that always returns <see langword="false"/>, so that the method
/// never runs.
/// </param>
internal sealed record OtherModsPatches(
    string? ModName,
    string HarmonyId,
    string Kinds,
    bool AlwaysReplace
);

/// <summary>
/// The patches and integrations that the running mods had in place when this was created.
/// </summary>
internal sealed class RunningModPatches
{
    private readonly ILookup<ModContentPack?, PatchSet> _patchSets;
    private readonly ILookup<PatchSet, PatchedMethod> _patchedMethods;
    private readonly ILookup<ModContentPack?, IntegrationResult> _integrations;
    private readonly Dictionary<
        (ModContentPack? Mod, MethodBase Method),
        List<OtherModsPatches>
    > _otherModsPatches = [];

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
            patchSets.Concat(_integrations.SelectMany(PatchSetsOf))
        );
    }

    private static IEnumerable<PatchSet> PatchSetsOf(IEnumerable<IntegrationResult> integrations) =>
        integrations.Select(result => result.Patches).OfType<PatchSet>();

    /// <summary>
    /// Whether <paramref name="mod"/> applied its patches with the library. If not, its patches
    /// aren't known.
    /// </summary>
    internal bool KnowsPatchesOf(ModContentPack? mod) => _patchSets.Contains(mod);

    /// <summary>
    /// The methods that <paramref name="mod"/> has patched, without the ones patched by its
    /// integrations.
    /// </summary>
    internal List<PatchedMethod> PatchedMethodsOf(ModContentPack? mod) =>
        [.. _patchSets[mod].SelectMany(set => _patchedMethods[set]).Distinct()];

    /// <summary>The methods that <paramref name="integration"/> has patched.</summary>
    internal List<PatchedMethod> PatchedMethodsOf(IntegrationResult integration) =>
        integration.Patches is { } patches ? [.. _patchedMethods[patches]] : [];

    /// <summary>
    /// The patches on <paramref name="method"/> that don't belong to <paramref name="mod"/>, sorted
    /// by mod. They are only looked up the first time.
    /// </summary>
    internal IReadOnlyList<OtherModsPatches> OtherModsPatchesOn(
        MethodBase method,
        ModContentPack? mod
    )
    {
        if (!_otherModsPatches.TryGetValue((mod, method), out var patches))
        {
            _otherModsPatches[(mod, method)] = patches = FindOtherModsPatches(method, mod);
        }
        return patches;
    }

    private List<OtherModsPatches> FindOtherModsPatches(MethodBase method, ModContentPack? mod)
    {
        var ownSets = _patchSets[mod].Concat(PatchSetsOf(_integrations[mod])).ToList();
        return
        [
            .. AppliedPatches
                .GetPatchesOn(method)
                .Where(patches =>
                    // The Harmony id is all that is known if the patch method can't be found.
                    patches.Assembly == null
                        ? ownSets.All(set => set.HarmonyId != patches.HarmonyId)
                        : ownSets.All(set => set.Assembly != patches.Assembly)
                )
                .Select(patches =>
                    (
                        Mod: patches.Assembly == null
                            ? null
                            : RunningModHealth.ModOf(patches.Assembly),
                        Patches: patches
                    )
                )
                // A mod can have patches in assemblies that it didn't patch with the library.
                .Where(other => other.Mod == null || other.Mod != mod)
                .Select(other => new OtherModsPatches(
                    other.Mod?.Name,
                    other.Patches.HarmonyId,
                    other.Patches.Kinds,
                    other.Patches.AlwaysReplace
                ))
                .OrderBy(other => other.ModName ?? other.HarmonyId, StringComparer.Ordinal)
                .ThenBy(other => other.HarmonyId, StringComparer.Ordinal),
        ];
    }

    /// <summary>
    /// The integrations of <paramref name="mod"/> that are active, or skipped because the other mod
    /// isn't.
    /// </summary>
    internal IEnumerable<IntegrationResult> IntegrationsOf(ModContentPack? mod) =>
        _integrations[mod];
}
