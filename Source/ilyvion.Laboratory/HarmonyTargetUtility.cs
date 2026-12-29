// HarmonyTargetUtility.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Helpers for finding the methods a Harmony patch targets.
/// </summary>
[SinceVersion(0, 27, 0)]
public static class HarmonyTargetUtility
{
    /// <summary>
    /// Returns the methods declared on <paramref name="type"/> or on any type nested in it, at
    /// any depth, whose name contains every one of <paramref name="nameFragments"/>. Nested
    /// types include compiler-generated ones, such as the classes holding lambdas, local
    /// functions and iterators.
    /// </summary>
    [SinceVersion(0, 27, 0)]
    public static List<MethodInfo> FindMethods(Type type, params string[] nameFragments)
    {
        ArgumentNullException.ThrowIfNull(nameFragments);

        return FindMethods(
            type,
            method =>
                nameFragments.All(fragment =>
#if v1_6_OR_GREATER
                    method.Name.Contains(fragment, StringComparison.Ordinal)
#else
                    method.Name.IndexOf(fragment, StringComparison.Ordinal) >= 0
#endif
                )
        );
    }

    /// <summary>
    /// Returns the methods declared on <paramref name="type"/> or on any type nested in it, at
    /// any depth, that match <paramref name="predicate"/>. Nested types include
    /// compiler-generated ones, such as the classes holding lambdas, local functions and
    /// iterators.
    /// </summary>
    [SinceVersion(0, 27, 0)]
    public static List<MethodInfo> FindMethods(Type type, Func<MethodInfo, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(predicate);

        List<MethodInfo> methods = [];
        Stack<Type> types = new([type]);
        while (types.Count > 0)
        {
            var current = types.Pop();
            methods.AddRange(AccessTools.GetDeclaredMethods(current).Where(predicate));
            foreach (var nested in current.GetNestedTypes(AccessTools.all))
            {
                types.Push(nested);
            }
        }
        return methods;
    }

    /// <summary>
    /// Returns whether <paramref name="methods"/> holds exactly one method. Otherwise logs
    /// <c>Could not {target}, expected exactly one target method but found {count}</c>, with
    /// the methods found, through <paramref name="logError"/> and returns <see langword="false"/>.
    /// Meant to be returned from a patch's <c>[HarmonyPrepare]</c> method, with the same
    /// methods its <c>[HarmonyTargetMethods]</c> method returns, so the patch is skipped instead
    /// of failing or patching the wrong method when the target can't be told apart.
    /// </summary>
    /// <param name="methods">The candidate target methods.</param>
    /// <param name="target">
    /// What is being patched, including the verb, e.g. <c>patch Mineable.TrySpawnYield</c>.
    /// </param>
    /// <param name="logError">Where to log the error, e.g. the mod's <c>LogError</c>.</param>
    [SinceVersion(0, 27, 0)]
    public static bool ExpectSingle(
        IEnumerable<MethodBase> methods,
        string target,
        Action<string> logError
    )
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(logError);

        var list = methods.ToList();
        if (list.Count == 1)
        {
            return true;
        }

        var skipped = new SkippedPatchEvent(target, list, DiagnosticEvent.SourcesOf(logError));
        DiagnosticsRegistry.Current.Record(skipped);
        logError(skipped.ReportText);
        return false;
    }

    /// <summary>
    /// Makes a patch that is applied to <paramref name="method"/> later work for every caller.
    /// Before RimWorld 1.7, callers that were compiled before the patch was applied ignore it if
    /// they inlined the method, which happens with small methods that aren't virtual. Does nothing
    /// on RimWorld 1.7, where such callers use the patch.
    /// </summary>
    /// <remarks>
    /// Call this before the callers run for the first time, such as in the mod's constructor: it
    /// has no effect on those that already inlined the method. It isn't needed for patches that are
    /// applied at that time themselves. Harmony replaces the method with an unchanged copy, which
    /// takes about a millisecond and can't be undone.
    /// </remarks>
    /// <param name="method">
    /// The method to patch later. It must be one that Harmony can patch, so not an abstract or an
    /// open generic one.
    /// </param>
    [SinceVersion(0, 39, 0)]
    public static void PreventInlining(MethodBase method)
    {
        ArgumentNullException.ThrowIfNull(method);

#if !v1_7_OR_GREATER
        // Harmony has the patch info of a method for as long as it is replaced, even if all of its
        // patches were removed.
        if (Harmony.GetPatchInfo(method) == null)
        {
            _ = new Harmony("ilyvion.laboratory.preventinlining").Patch(method);
        }
#endif
    }
}
