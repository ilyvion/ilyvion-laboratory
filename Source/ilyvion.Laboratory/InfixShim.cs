// InfixShim.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if !v1_7_OR_GREATER
using System.Reflection.Emit;

namespace ilyvion.Laboratory;

/// <summary>
/// Makes Harmony apply patches marked with <see cref="HarmonyInfix"/> on RimWorld 1.6 and earlier.
/// Harmony keeps track of them as transpilers, so that ids, priorities and unpatching work as for
/// any patch. When it builds a method, <see cref="ApplyInfixes"/> takes the place of all of them.
/// </summary>
internal static class InfixShim
{
    private const string HarmonyId = "ilyvion.Laboratory.Infixes";

    private static readonly Lock gate = new();
    private static bool isInstalled;

    /// <summary>
    /// The method that Harmony is building on this thread, if it has infix patches.
    /// </summary>
    [ThreadStatic]
    private static Build? current;

    private sealed class Build(MethodBase original, List<InfixPatch> patches)
    {
        public MethodBase Original { get; } = original;
        public List<InfixPatch> Patches { get; } = patches;
        public bool HasStarted { get; set; }
    }

    /// <summary>
    /// Patches Harmony. Does nothing if that was done before.
    /// </summary>
    internal static void Install()
    {
        lock (gate)
        {
            if (isInstalled)
            {
                return;
            }
            Harmony harmony = new(HarmonyId);
            try
            {
                Patch(
                    typeof(AttributePatch),
                    nameof(AttributePatch.Create),
                    postfix: ((Action<MethodInfo, AttributePatch?>)RegisterAsTranspiler).Method
                );
                Patch(
                    typeof(PatchTools),
                    nameof(PatchTools.GetOriginalMethod),
                    postfix: ((RefAction<HarmonyMethod, MethodBase?>)FindStateMachine).Method
                );
                Patch(
                    typeof(CodeTranspiler),
                    nameof(CodeTranspiler.GetResult),
                    prefix: ((Action<List<MethodInfo>, MethodBase>)ReplaceInfixes).Method
                );
                Patch(
                    typeof(PatchFunctions),
                    nameof(PatchFunctions.UpdateWrapper),
                    prefix: ((OutAction<MethodBase, PatchInfo, Build?>)StartBuild).Method,
                    finalizer: ((Action<Build?>)EndBuild).Method
                );
                isInstalled = true;
            }
            catch
            {
                harmony.UnpatchAll(HarmonyId);
                throw;
            }

            void Patch(
                Type type,
                string name,
                MethodInfo? prefix = null,
                MethodInfo? postfix = null,
                MethodInfo? finalizer = null
            )
            {
                var target =
                    AccessTools.Method(type, name)
                    ?? throw new MissingMethodException(type.FullName, name);
                _ = harmony.Patch(target, Wrap(prefix), Wrap(postfix), null, Wrap(finalizer));
            }

            static HarmonyMethod? Wrap(MethodInfo? method)
            {
                return method == null ? null : new(method);
            }
        }
    }

    private delegate void RefAction<in T1, T2>(T1 first, ref T2 second);

    private delegate void OutAction<in T1, in T2, T3>(T1 first, T2 second, out T3 third);

    /// <summary>
    /// The role of <paramref name="method"/> if it's an infix patch, and otherwise
    /// <see langword="null"/>.
    /// </summary>
    internal static InfixRole? RoleOf(MethodInfo method)
    {
        try
        {
            return InfixPatch.From(method)?.Role;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static void RegisterAsTranspiler(MethodInfo patch, AttributePatch? __result)
    {
        if (InfixPatch.From(patch) is not { } infix)
        {
            if (
                __result != null
                && patch.GetParameters().Any(p => p.IsDefined(typeof(HarmonyOuter), inherit: true))
            )
            {
                throw new ArgumentException(
                    $"{patch.FullDescription()} uses [HarmonyOuter], but is not an infix patch."
                );
            }
            return;
        }
        if (__result == null)
        {
            throw new ArgumentException(
                $"Harmony did not recognize the infix patch {patch.FullDescription()}. Name it Prefix, Postfix or Finalizer, or add the HarmonyPrefix, HarmonyPostfix or HarmonyFinalizer attribute."
            );
        }
        if (infix.FindsStateMachine && FindsItsOwnTargets(patch.DeclaringType))
        {
            throw new NotSupportedException(
                $"{patch.FullDescription()} can't use InfixOuterBody.Auto in a class that finds its own target methods on this RimWorld version. Return the state machine's MoveNext method from the class instead."
            );
        }
        if (__result.info.methodType == HarmonyInfix.Marker)
        {
            __result.info.methodType = null;
        }
        __result.type = HarmonyPatchType.Transpiler;
    }

    private static bool FindsItsOwnTargets(Type type) =>
        type.IsDefined(typeof(HarmonyPatchAll), inherit: true)
        || AccessTools
            .GetDeclaredMethods(type)
            .Exists(method =>
                method.Name is "TargetMethod" or "TargetMethods"
                || method.IsDefined(typeof(HarmonyTargetMethod), inherit: true)
                || method.IsDefined(typeof(HarmonyTargetMethods), inherit: true)
            );

    private static void FindStateMachine(HarmonyMethod attr, ref MethodBase? __result)
    {
        if (
            __result is MethodInfo method
            && attr.method is { } patch
            && InfixPatch.IsInfix(patch)
            && InfixPatch.From(patch) is { FindsStateMachine: true }
        )
        {
            __result = StateMachineMethodOf(method) ?? method;
        }
    }

    /// <summary>
    /// The method with the code of <paramref name="method"/> if that is an iterator or async method,
    /// and otherwise <see langword="null"/>.
    /// </summary>
    internal static MethodInfo? StateMachineMethodOf(MethodInfo method)
    {
        var type = method
            .GetCustomAttribute<StateMachineAttribute>(inherit: false)
            ?.StateMachineType;
        if (type == null)
        {
            // Some compilers don't add the attribute to iterators, which only create the object.
            if (
                (
                    !typeof(IEnumerable).IsAssignableFrom(method.ReturnType)
                    && !typeof(IEnumerator).IsAssignableFrom(method.ReturnType)
                )
                || method.GetMethodBody() == null
            )
            {
                return null;
            }
            type = PatchProcessor
                .ReadMethodBody(method)
                .Where(instruction => instruction.Key == OpCodes.Newobj)
                .Select(instruction => (instruction.Value as ConstructorInfo)?.DeclaringType)
                .FirstOrDefault(created =>
                    created is { IsNested: true }
                    && created.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false)
                    && typeof(IEnumerator).IsAssignableFrom(created)
                );
        }
        if (type is { IsGenericTypeDefinition: true })
        {
            // It has the type parameters of the class, followed by those of the method.
            type = type.MakeGenericType([
                .. method.DeclaringType?.GetGenericArguments() ?? [],
                .. method.GetGenericArguments(),
            ]);
        }
        return type == null ? null : AccessTools.DeclaredMethod(type, nameof(IEnumerator.MoveNext));
    }

    private static void StartBuild(MethodBase original, PatchInfo patchInfo, out Build? __state)
    {
        __state = current;
        var infixes = patchInfo
            .transpilers.Where(patch => InfixPatch.IsInfix(patch.PatchMethod))
            .ToArray();
        current =
            infixes.Length == 0
                ? null
                : new(
                    original,
                    [
                        .. infixes
                            .GroupBy(patch => InfixPatch.From(patch.PatchMethod)!.Role)
                            .SelectMany(role =>
                                PatchProcessor.GetSortedPatchMethods(original, [.. role])
                            )
                            .Select(method => InfixPatch.From(method)!),
                    ]
                );
    }

    private static void EndBuild(Build? __state) => current = __state;

    /// <summary>
    /// Keeps Harmony from calling infix patches as transpilers. While it builds the method, they are
    /// applied after all transpilers, so that they find the operations that these add.
    /// </summary>
    private static void ReplaceInfixes(List<MethodInfo> ___transpilers, MethodBase method)
    {
        _ = ___transpilers.RemoveAll(InfixPatch.IsInfix);
        if (current is { HasStarted: false } build && build.Original == method)
        {
            build.HasStarted = true;
            ___transpilers.Add(
                (
                    (Func<
                        IEnumerable<CodeInstruction>,
                        MethodBase,
                        ILGenerator,
                        IEnumerable<CodeInstruction>
                    >)
                        ApplyInfixes
                ).Method
            );
        }
    }

    private static IEnumerable<CodeInstruction> ApplyInfixes(
        IEnumerable<CodeInstruction> instructions,
        MethodBase original,
        ILGenerator generator
    ) =>
        current is { } build
            ? InfixRewriter.Rewrite(original, generator, instructions, build.Patches)
            : instructions;
}
#endif
