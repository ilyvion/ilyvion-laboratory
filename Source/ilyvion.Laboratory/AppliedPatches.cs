// AppliedPatches.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// The patches a mod applies with one call to <see cref="IlyvionMod.PatchAll"/> or
/// <see cref="IlyvionMod.PatchIntegration"/>.
/// </summary>
/// <param name="Assembly">The assembly with the patches.</param>
/// <param name="HarmonyId">The Harmony id they are applied with.</param>
internal sealed record PatchSet(Assembly Assembly, string HarmonyId);

/// <summary>
/// The outcome of a call to <see cref="IlyvionMod.PatchIntegration"/>.
/// </summary>
/// <param name="Source">The assembly of the mod class that made the call.</param>
/// <param name="Integration">The outcome.</param>
/// <param name="Patches">The integration's patches, which are only applied if it is active.</param>
internal sealed record IntegrationResult(
    Assembly Source,
    ModIntegration Integration,
    PatchSet Patches
);

/// <summary>
/// Finds the patches that are in place in the running game.
/// </summary>
internal static class AppliedPatches
{
    /// <summary>
    /// Describes each method patched by one of <paramref name="patchSets"/>, by patch set. Goes
    /// through every patched method in the game, so it is too slow to call each frame.
    /// </summary>
    internal static ILookup<PatchSet, string> Describe(IEnumerable<PatchSet> patchSets)
    {
        var sets = patchSets.ToHashSet();
        var ids = sets.Select(set => set.HarmonyId).ToHashSet();
        return Harmony
            .GetAllPatchedMethods()
            .SelectMany(method =>
                PatchesOf(method)
                    // Finding the patch method can fail for patches of other mods.
                    .Where(p => ids.Contains(p.Patch.owner))
                    .Select(p => (p.Kind, Set: SetOf(p.Patch)))
                    .Where(p => p.Set != null && sets.Contains(p.Set))
                    .GroupBy(p => p.Set!, p => p.Kind)
                    .Select(kinds =>
                        (
                            Set: kinds.Key,
                            Text: $"{NameOf(method)}: {string.Join(", ", kinds.Distinct())}"
                        )
                    )
            )
            .OrderBy(patched => patched.Text, StringComparer.Ordinal)
            .ToLookup(patched => patched.Set, patched => patched.Text);
    }

    /// <summary>
    /// Describes the patches on <paramref name="method"/>, one for each assembly and Harmony id that
    /// has any. The assembly is <see langword="null"/> if the patch method can't be found.
    /// </summary>
    internal static IEnumerable<(
        Assembly? Assembly,
        string HarmonyId,
        string Text
    )> DescribePatchesOf(MethodBase method) =>
        PatchesOf(method)
            .GroupBy(p => (Assembly: AssemblyOf(p.Patch), p.Patch.owner), p => p.Kind)
            .Select(kinds =>
                (
                    kinds.Key.Assembly,
                    kinds.Key.owner,
                    $"{NameOf(method)}: {string.Join(", ", kinds.Distinct())}"
                )
            );

    private static Assembly? AssemblyOf(Patch patch)
    {
        try
        {
            return patch.PatchMethod?.DeclaringType?.Assembly;
        }
#pragma warning disable CA1031 // Do not catch general exception types - a problem in one mod's patch must not hide the others
        catch (Exception)
        {
            return null;
        }
#pragma warning restore CA1031
    }

    private static PatchSet? SetOf(Patch patch) =>
        patch.PatchMethod.DeclaringType?.Assembly is { } assembly
            ? new PatchSet(assembly, patch.owner)
            : null;

    private static IEnumerable<(string Kind, Patch Patch)> PatchesOf(MethodBase method)
    {
        if (Harmony.GetPatchInfo(method) is not { } info)
        {
            return [];
        }
        (string Kind, IEnumerable<Patch> Patches)[] kinds =
        [
            ("prefix", info.Prefixes),
            ("postfix", info.Postfixes),
            ("transpiler", info.Transpilers),
            ("finalizer", info.Finalizers),
#if v1_6_OR_GREATER
            ("inner prefix", info.InnerPrefixes),
            ("inner postfix", info.InnerPostfixes),
#endif
#if v1_7_OR_GREATER
            ("inner finalizer", info.InnerFinalizers),
#endif
        ];
        return kinds.SelectMany(kind => kind.Patches.Select(patch => (kind.Kind, patch)));
    }

    // The parameters tell overloads apart.
    private static string NameOf(MethodBase method) =>
        $"{method.DeclaringType?.FullDescription()}.{method.Name}"
        + $"({string.Join(", ", method.GetParameters().Select(p => p.ParameterType.Name))})";
}
