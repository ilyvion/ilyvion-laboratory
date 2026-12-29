// Verse_ScribeLoader_InitLoading_Reverse.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

using System.Reflection.Emit;
using ilyvion.Laboratory;
using Logger = ilyvion.Laboratory.Logger;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch]
internal static class Verse_ScribeLoader_InitLoading_Reverse
{
    private static void LogException(Exception ex) =>
        Logger.LogError($"Exception while init loading using custom StreamReader:\n{ex}");

#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.
    private static readonly MethodInfo _method_LogException = SymbolExtensions.GetMethodInfo(() =>
        LogException(default)
    );
#pragma warning restore CS8625 // Cannot convert null literal to non-nullable reference type.

    [HarmonyReversePatch]
    [HarmonyPatch(typeof(ScribeLoader), nameof(ScribeLoader.InitLoading))]
    internal static void InitLoadingWithCustomStreamReader(
        ScribeLoader scribeLoader,
        StreamReader streamReader
    )
    {
        IEnumerable<CodeInstruction> Transpiler(
            IEnumerable<CodeInstruction> instructions,
            ILGenerator generator
        )
        {
            return ScribeReversePatch.PatchOrThrowingBody(
                instructions,
                generator,
                "ScribeLoader.InitLoading",
                nameof(CustomStreamReaderScribeLoader),
                codeMatcher =>
                {
                    // The first argument is the stream reader itself, not the file path to create
                    // one from.
                    _ = codeMatcher
                        .ExpectMatchEndForward(
                            "instantiation of StreamReader",
                            new CodeMatch(i => i.IsLdarg(1)),
                            new CodeMatch(i => i.CallsConstructorOf(typeof(StreamReader)))
                        )
                        .RemoveInstruction();

                    ScribeReversePatch.ReplaceExceptionLogging(codeMatcher, _method_LogException);
                }
            );
        }

        // Make compiler happy. This gets patched out anyway.
        _ = scribeLoader;
        _ = streamReader;
        _ = Transpiler(null!, null!);
    }
}
