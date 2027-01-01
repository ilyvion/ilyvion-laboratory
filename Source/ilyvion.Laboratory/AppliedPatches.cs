// AppliedPatches.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Collections.Concurrent;
using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory;

/// <summary>
/// The patches a mod applies with one call to <see cref="IlyvionMod.PatchAll"/>,
/// <see cref="IlyvionMod.PatchIntegration"/> or <see cref="IlyvionMod.BindIntegration"/>.
/// </summary>
/// <param name="Assembly">The assembly with the patches.</param>
/// <param name="HarmonyId">The Harmony id they are applied with.</param>
internal sealed record PatchSet(Assembly Assembly, string HarmonyId);

/// <summary>
/// The outcome of a call to <see cref="IlyvionMod.PatchIntegration"/> or
/// <see cref="IlyvionMod.BindIntegration"/>.
/// </summary>
/// <param name="Source">The assembly of the mod class that made the call.</param>
/// <param name="Integration">The outcome.</param>
/// <param name="Patches">
/// The integration's patches, which are only applied if it is active, or <see langword="null"/> if
/// it has none.
/// </param>
internal sealed record IntegrationResult(
    Assembly Source,
    ModIntegration Integration,
    PatchSet? Patches
);

/// <summary>
/// A method that a <see cref="PatchSet"/> has patched.
/// </summary>
/// <param name="Method">The method.</param>
/// <param name="Text">The method's name and the kinds of patches that the patch set has on it.</param>
/// <param name="Obsolete">
/// The attribute that marks the method as obsolete, or <see langword="null"/> if it isn't. The game
/// often no longer calls such a method, which leaves the patch without an effect.
/// </param>
/// <param name="AlwaysReplaced">
/// Whether a prefix of the patch set always returns <see langword="false"/>, so that the method
/// never runs.
/// </param>
internal sealed record PatchedMethod(
    MethodBase Method,
    string Text,
    ObsoleteAttribute? Obsolete,
    bool AlwaysReplaced
);

/// <summary>
/// The patches on a method that come from the same assembly and have the same Harmony id.
/// </summary>
/// <param name="Assembly">
/// The assembly, or <see langword="null"/> if the patch method can't be found.
/// </param>
/// <param name="HarmonyId">The Harmony id they are applied with.</param>
/// <param name="Kinds">The kinds of patches, such as 'prefix, postfix'.</param>
/// <param name="AlwaysReplace">
/// Whether one of them is a prefix that always returns <see langword="false"/>, so that the method
/// never runs.
/// </param>
internal sealed record PatchesOnMethod(
    Assembly? Assembly,
    string HarmonyId,
    string Kinds,
    bool AlwaysReplace
);

/// <summary>
/// The patches on a method that come from the same assembly and have the same Harmony id, described
/// for an error that passed through the method.
/// </summary>
/// <param name="Assembly"><inheritdoc cref="PatchesOnMethod" path="/param[@name='Assembly']"/></param>
/// <param name="HarmonyId"><inheritdoc cref="PatchesOnMethod" path="/param[@name='HarmonyId']"/></param>
/// <param name="Text">The method's name and the kinds of patches.</param>
/// <param name="AlwaysReplace">
/// <inheritdoc cref="PatchesOnMethod" path="/param[@name='AlwaysReplace']"/>
/// </param>
internal sealed record DescribedPatches(
    Assembly? Assembly,
    string HarmonyId,
    string Text,
    bool AlwaysReplace
);

/// <summary>
/// Finds the patches that are in place in the running game.
/// </summary>
internal static class AppliedPatches
{
    private const string PrefixKind = "prefix";

    // Kept, since Harmony deserializes all patches of a method each time it is asked for them, which
    // is slow for errors that are logged every tick. Errors can be logged on any thread.
    private static readonly ConcurrentDictionary<
        MethodBase,
        (byte[] State, DescribedPatches[] Patches)
    > _describedPatches = new();

    /// <summary>
    /// Finds each method patched by one of <paramref name="patchSets"/>, by patch set. Goes
    /// through every patched method in the game, so it is too slow to call each frame.
    /// </summary>
    internal static ILookup<PatchSet, PatchedMethod> Describe(IEnumerable<PatchSet> patchSets)
    {
        var sets = patchSets.ToHashSet();
        var ids = sets.Select(set => set.HarmonyId).ToHashSet();
        return Harmony
            .GetAllPatchedMethods()
            .SelectMany(method =>
                PatchesOf(method)
                    // Finding the patch method can fail for patches of other mods.
                    .Where(p => ids.Contains(p.Patch.owner))
                    .Select(p => (Patch: p, Set: SetOf(p.Patch)))
                    .Where(p => p.Set != null && sets.Contains(p.Set))
                    .GroupBy(p => p.Set!, p => p.Patch)
                    .Select(patches =>
                        (
                            Set: patches.Key,
                            Patched: new PatchedMethod(
                                method,
                                $"{NameOf(method)}: {KindsOf(patches)}",
                                ObsoleteAttributeOf(method),
                                patches.Any(AlwaysReplaces)
                            )
                        )
                    )
            )
            .OrderBy(patched => patched.Patched.Text, StringComparer.Ordinal)
            .ToLookup(patched => patched.Set, patched => patched.Patched);
    }

    /// <summary>
    /// The attribute that marks <paramref name="method"/> as obsolete, or the property, event or
    /// type it belongs to.
    /// </summary>
    internal static ObsoleteAttribute? ObsoleteAttributeOf(MethodBase method)
    {
        try
        {
            IEnumerable<MemberInfo> members = [method];
            if (method.IsSpecialName && method.DeclaringType is { } declaringType)
            {
                members = members
                    .Concat(
                        declaringType
                            .GetProperties(AccessTools.allDeclared)
                            .Where(p => p.GetAccessors(nonPublic: true).Contains(method))
                    )
                    .Concat(
                        declaringType
                            .GetEvents(AccessTools.allDeclared)
                            .Where(e =>
                                e.GetAddMethod(nonPublic: true) == method
                                || e.GetRemoveMethod(nonPublic: true) == method
                            )
                    );
            }
            for (var type = method.DeclaringType; type != null; type = type.DeclaringType)
            {
                members = members.Append(type);
            }
            return members
                .Select(member => member.GetCustomAttribute<ObsoleteAttribute>(inherit: false))
                .FirstOrDefault(attribute => attribute != null);
        }
#pragma warning disable CA1031 // Do not catch general exception types - reading attributes can fail for a method of another mod, which must not hide the others
        catch (Exception)
        {
            return null;
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// The patches on <paramref name="method"/>, one item for each assembly and Harmony id that has
    /// any.
    /// </summary>
    internal static IEnumerable<PatchesOnMethod> GetPatchesOn(MethodBase method) =>
        PatchesByOwner(method)
            .Select(patches => new PatchesOnMethod(
                patches.Key.Assembly,
                patches.Key.HarmonyId,
                KindsOf(patches),
                patches.Any(AlwaysReplaces)
            ));

    /// <summary>
    /// Describes the patches on <paramref name="method"/>, one for each assembly and Harmony id that
    /// has any.
    /// </summary>
    /// <param name="method">The patched method.</param>
    /// <param name="readPrefixes">
    /// Whether to find out which patches always replace the method. Reads the code of its prefixes
    /// each time. Without it, <see cref="DescribedPatches.AlwaysReplace"/> is
    /// <see langword="false"/> for all of them, and the result is kept until the patches change.
    /// </param>
    internal static IReadOnlyList<DescribedPatches> DescribePatchesOf(
        MethodBase method,
        bool readPrefixes
    )
    {
        if (readPrefixes)
        {
            return ReadPatchesOf(method, readPrefixes: true);
        }

        byte[]? state;
        try
        {
            state = HarmonyStateOf(method);
        }
#pragma warning disable CA1031 // Do not catch general exception types - another version of Harmony may not have its private state there, which must not hide the patches
        catch (Exception)
        {
            return ReadPatchesOf(method, readPrefixes: false);
        }
#pragma warning restore CA1031
        if (state == null)
        {
            return [];
        }
        if (
            !_describedPatches.TryGetValue(method, out var described)
            || !ReferenceEquals(described.State, state)
        )
        {
            // If the patches change meanwhile, the state is already outdated the next time.
            described = (state, ReadPatchesOf(method, readPrefixes: false));
            _describedPatches[method] = described;
        }
        return described.Patches;
    }

    /// <summary>
    /// The serialized patches of <paramref name="method"/>, or <see langword="null"/> if it never
    /// had any. Harmony stores a new array each time they change.
    /// </summary>
    // Not inlined, so that a missing field throws where the caller can catch it.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static byte[]? HarmonyStateOf(MethodBase method)
    {
        lock (HarmonySharedState.state)
        {
            return HarmonySharedState.state.TryGetValue(method, out var state) ? state : null;
        }
    }

    private static DescribedPatches[] ReadPatchesOf(MethodBase method, bool readPrefixes) =>
        [
            .. PatchesByOwner(method)
                .Select(patches =>
                {
                    var alwaysReplace = readPrefixes && patches.Any(AlwaysReplaces);
                    return new DescribedPatches(
                        patches.Key.Assembly,
                        patches.Key.HarmonyId,
                        $"{NameOf(method)}: {KindsOf(patches)}"
                            + (alwaysReplace ? "; a prefix always returns false" : ""),
                        alwaysReplace
                    );
                }),
        ];

    private static IEnumerable<
        IGrouping<(Assembly? Assembly, string HarmonyId), (string Kind, Patch Patch)>
    > PatchesByOwner(MethodBase method) =>
        PatchesOf(method).GroupBy(p => (AssemblyOf(p.Patch), p.Patch.owner));

    private static string KindsOf(IEnumerable<(string Kind, Patch Patch)> patches) =>
        string.Join(", ", patches.Select(p => p.Kind).Distinct());

    private static bool AlwaysReplaces((string Kind, Patch Patch) patch)
    {
        // An inner prefix only skips a call inside the method.
        if (patch.Kind != PrefixKind)
        {
            return false;
        }
        try
        {
            return patch.Patch.PatchMethod is { } method
                && ReplacingPrefixes.AlwaysSkipsOriginal(method);
        }
#pragma warning disable CA1031 // Do not catch general exception types - a problem in one mod's patch must not hide the others
        catch (Exception)
        {
            return false;
        }
#pragma warning restore CA1031
    }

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
            (PrefixKind, info.Prefixes),
            ("postfix", info.Postfixes),
#if v1_7_OR_GREATER
            ("transpiler", info.Transpilers),
#else
            .. info
                .Transpilers.GroupBy(patch => TranspilerKindOf(patch))
                .Select(kind => (kind.Key, (IEnumerable<Patch>)kind)),
#endif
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

#if !v1_7_OR_GREATER
    /// <summary>
    /// The kind of a patch that Harmony lists as a transpiler, which is also how
    /// <see cref="InfixShim"/> registers infix patches.
    /// </summary>
    private static string TranspilerKindOf(Patch patch)
    {
        try
        {
            return InfixShim.RoleOf(patch.PatchMethod) switch
            {
                InfixRole.Prefix => "inner prefix",
                InfixRole.Postfix => "inner postfix",
                InfixRole.Finalizer => "inner finalizer",
                null or _ => "transpiler",
            };
        }
#pragma warning disable CA1031 // Do not catch general exception types - finding the patch method can fail for a patch of another mod, which must not hide the others
        catch (Exception)
        {
            return "transpiler";
        }
#pragma warning restore CA1031
    }
#endif

    /// <summary>
    /// The full name of <paramref name="method"/>, with its parameters to tell overloads apart.
    /// </summary>
    internal static string NameOf(MethodBase method)
    {
        var type = method.DeclaringType is { } declaringType
            ? ReadableNameExtensions.GetFullTypeName(declaringType)
            : "";
        var parameters = method.GetParameters().Select(ReadableNameExtensions.GetParameterTypeName);
        return $"{type}.{method.Name}({string.Join(", ", parameters)})";
    }
}
