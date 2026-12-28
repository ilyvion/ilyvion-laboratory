// ReplacingPrefixes.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Collections.Concurrent;
using System.Reflection.Emit;

namespace ilyvion.Laboratory;

/// <summary>
/// Finds prefixes that always return <see langword="false"/>. The patched method then never runs,
/// which leaves transpilers on it without an effect.
/// </summary>
internal static class ReplacingPrefixes
{
    private static readonly ConcurrentDictionary<MethodInfo, bool> _results = new();

    /// <summary>
    /// Whether <paramref name="prefix"/> clearly always returns <see langword="false"/>. It is
    /// <see langword="false"/> for one that can't be read, or whose result isn't a constant. Reads
    /// the code of each method only once.
    /// </summary>
    internal static bool AlwaysSkipsOriginal(MethodInfo prefix) =>
        prefix.ReturnType == typeof(bool) && _results.GetOrAdd(prefix, ReadAlwaysReturnsFalse);

    private static bool ReadAlwaysReturnsFalse(MethodInfo method)
    {
        try
        {
            return AlwaysReturnsFalse(PatchProcessor.GetOriginalInstructions(method));
        }
#pragma warning disable CA1031 // Do not catch general exception types - reading the code can fail for a method of another mod, which must not hide the other patches
        catch (Exception)
        {
            return false;
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Whether every return in <paramref name="code"/> returns the constant <see langword="false"/>,
    /// directly or through a local variable that is never set to anything else.
    /// </summary>
    internal static bool AlwaysReturnsFalse(IReadOnlyList<CodeInstruction> code)
    {
        var returns = IndicesOf(code, instruction => instruction.opcode == OpCodes.Ret);
        return returns.Count > 0
            && returns.All(index =>
                SourceOfValue(code, index) is { } source
                && (LoadsFalse(source) || LoadsLocalThatIsAlwaysFalse(code, source))
            );
    }

    private static bool LoadsLocalThatIsAlwaysFalse(
        IReadOnlyList<CodeInstruction> code,
        CodeInstruction source
    )
    {
        if (!source.IsLdloc() || LoadsAddress(source))
        {
            return false;
        }

        var local = source.LocalVariableIndex();
        // Code that has the address of the variable can change it.
        if (code.Any(i => LoadsAddress(i) && i.LocalVariableIndex() == local))
        {
            return false;
        }

        var stores = IndicesOf(code, i => i.IsStloc() && i.LocalVariableIndex() == local);
        return stores.Count > 0
            && stores.All(index => SourceOfValue(code, index) is { } value && LoadsFalse(value));
    }

    /// <summary>
    /// The instruction before <paramref name="index"/>, or <see langword="null"/> if the
    /// instruction there can also be reached by a jump, which can bring another value.
    /// </summary>
    private static CodeInstruction? SourceOfValue(IReadOnlyList<CodeInstruction> code, int index) =>
        index > 0 && code[index].labels.Count == 0 ? code[index - 1] : null;

    private static bool LoadsFalse(CodeInstruction instruction) => instruction.LoadsConstant(0);

    private static bool LoadsAddress(CodeInstruction instruction) =>
        instruction.opcode == OpCodes.Ldloca || instruction.opcode == OpCodes.Ldloca_S;

    private static List<int> IndicesOf(
        IReadOnlyList<CodeInstruction> code,
        Func<CodeInstruction, bool> predicate
    ) => [.. Enumerable.Range(0, code.Count).Where(index => predicate(code[index]))];
}
