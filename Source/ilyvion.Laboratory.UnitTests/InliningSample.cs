// InliningSample.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Reflection.Emit;
#if v1_7_OR_GREATER
using System.Diagnostics;
#endif

namespace ilyvion.Laboratory.UnitTests;

/// <summary>
/// A method small enough to be inlined, a method that calls it, and one that calls that one. They
/// are new for each instance, so none is compiled until it is called. They are in an assembly of
/// their own because the runtime inlines nothing in one that is built for debugging, as the tests
/// are. The in-game test project compiles this file too.
/// </summary>
// Public because the methods in the other assembly call GetValue.
public sealed class InliningSample : IDisposable
{
    /// <summary>What the methods return while the patch has no effect.</summary>
    internal const int Original = 1;

    /// <summary>What the methods return when the patch has an effect.</summary>
    internal const int Patched = 2;

    // Optimizes a method when it is first called, not after many calls. Mono always does.
    private const MethodImplAttributes AggressiveOptimization = (MethodImplAttributes)512;

    private static int _count;

#if v1_7_OR_GREATER
    private static bool _smallWasOnStack;
#endif

    private readonly Harmony _harmony;

    internal InliningSample(bool optimizeAtOnce = true)
    {
        var name = $"InliningSample{Interlocked.Increment(ref _count)}";
        _harmony = new Harmony($"ilyvion.laboratory.tests.{name}");

#if v1_7_OR_GREATER
        // The game's runtime can't patch methods of an assembly that only exists in memory.
        PersistedAssemblyBuilder assembly = new(new AssemblyName(name), typeof(object).Assembly);
#else
        var assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName(name),
            AssemblyBuilderAccess.Run
        );
#endif
        var type = assembly
            .DefineDynamicModule(name)
            .DefineType(name, TypeAttributes.Public | TypeAttributes.Abstract);
#if v1_7_OR_GREATER
        var small = DefineMethod(
            nameof(Small),
            il => il.Emit(OpCodes.Call, ((Func<int>)GetValue).Method)
        );
#else
        var small = DefineMethod(nameof(Small), il => il.Emit(OpCodes.Ldc_I4, Original));
#endif
        var caller = DefineMethod(nameof(Caller), il => il.Emit(OpCodes.Call, small));
        _ = DefineMethod(nameof(OuterCaller), il => il.Emit(OpCodes.Call, caller));
        var created = type.CreateType()!;
#if v1_7_OR_GREATER
        using MemoryStream stream = new();
        assembly.Save(stream);
        created = Assembly.Load(stream.ToArray()).GetType(name)!;
#endif

        Small = created.GetMethod(nameof(Small))!;
        Caller = created.GetMethod(nameof(Caller))!;
        OuterCaller = created.GetMethod(nameof(OuterCaller))!;
        CallSmall = CreateDelegate(Small);
        CallCaller = CreateDelegate(Caller);
        CallOuterCaller = CreateDelegate(OuterCaller);

        MethodBuilder DefineMethod(string methodName, Action<ILGenerator> emitValue)
        {
            var method = type.DefineMethod(
                methodName,
                MethodAttributes.Public | MethodAttributes.Static,
                typeof(int),
                Type.EmptyTypes
            );
            if (optimizeAtOnce && methodName != nameof(Small))
            {
                method.SetImplementationFlags(AggressiveOptimization);
            }
            var il = method.GetILGenerator();
            emitValue(il);
            il.Emit(OpCodes.Ret);
            return method;
        }
    }

#if v1_7_OR_GREATER
    /// <summary>What the original <see cref="Small"/> calls.</summary>
    [System.Runtime.CompilerServices.MethodImpl(
        System.Runtime.CompilerServices.MethodImplOptions.NoInlining
    )]
    public static int GetValue()
    {
        _smallWasOnStack = new StackTrace()
            .GetFrames()
            .Any(f => f.GetMethod()?.Name == nameof(Small));
        return Original;
    }

    /// <summary>Whether <paramref name="caller"/> runs its own copy of <see cref="Small"/>.</summary>
    internal static bool HasInlinedSmall(Func<int> caller)
    {
        _smallWasOnStack = true;
        _ = caller();
        return !_smallWasOnStack;
    }
#endif

    private static Func<int> CreateDelegate(MethodInfo method) =>
        (Func<int>)Delegate.CreateDelegate(typeof(Func<int>), method);

    internal MethodInfo Small { get; }

    internal MethodInfo Caller { get; }

    internal MethodInfo OuterCaller { get; }

    internal Func<int> CallSmall { get; }

    internal Func<int> CallCaller { get; }

    internal Func<int> CallOuterCaller { get; }

    /// <summary>Makes <see cref="Small"/> return <see cref="Patched"/>.</summary>
    internal void PatchSmall() =>
        _ = _harmony.Patch(
            Small,
            postfix: new HarmonyMethod(typeof(InliningSample), nameof(Postfix))
        );

    /// <summary>
    /// Makes Harmony replace <paramref name="method"/> with a copy that has no patches.
    /// </summary>
    internal void PatchWithNothing(MethodInfo method) => _ = _harmony.Patch(method);

    internal void PatchWithEmptyPrefix(MethodInfo method) =>
        _ = _harmony.Patch(
            method,
            prefix: new HarmonyMethod(typeof(InliningSample), nameof(EmptyPrefix))
        );

    internal void Unpatch(MethodInfo method) =>
        _harmony.Unpatch(method, HarmonyPatchType.All, _harmony.Id);

    /// <inheritdoc/>
    public void Dispose()
    {
        Unpatch(Small);
        Unpatch(Caller);
        Unpatch(OuterCaller);
    }

    private static void Postfix(ref int __result) => __result = Patched;

    private static void EmptyPrefix() { }
}
