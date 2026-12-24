// ScribeReversePatch.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Reflection.Emit;
using ilyvion.Laboratory;
using Logger = ilyvion.Laboratory.Logger;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// What the reverse patches of the game's Scribe initialization methods have in common.
/// </summary>
internal static class ScribeReversePatch
{
    /// <summary>
    /// Like <see cref="TranspilerUtility.PatchOrOriginal"/>, but returns
    /// <see cref="FailedReversePatch.Body"/> after a mismatch.
    /// </summary>
    /// <param name="instructions">The transpiler's incoming instructions.</param>
    /// <param name="generator">The transpiler's <see cref="ILGenerator"/>.</param>
    /// <param name="patchedMethod">The game method, e.g. <c>ScribeSaver.InitSaving</c>.</param>
    /// <param name="feature">The public type that is unavailable without the reverse patch.</param>
    /// <param name="transpile">The transpiler body.</param>
    internal static IEnumerable<CodeInstruction> PatchOrThrowingBody(
        IEnumerable<CodeInstruction> instructions,
        ILGenerator generator,
        string patchedMethod,
        string feature,
        Action<CodeMatcher> transpile
    )
    {
        var mismatched = false;
        var patched = TranspilerUtility.PatchOrOriginal(
            instructions,
            $"reverse patch {patchedMethod}",
            error =>
            {
                mismatched = true;
                Logger.LogError(error);
            },
            transpile,
            generator
        );
        return mismatched ? FailedReversePatch.Body(feature) : patched;
    }

    /// <summary>
    /// Replaces everything the next <c>catch (Exception)</c> block does to log the exception, up to
    /// and including its <see cref="Log.Error(string)"/> call, with a call to
    /// <paramref name="logException"/>.
    /// </summary>
    internal static void ReplaceExceptionLogging(CodeMatcher codeMatcher, MethodInfo logException)
    {
        var loadException = codeMatcher
            .ExpectForward(
                i => i.IsStloc() && i.blocks.Any(StartsExceptionHandler),
                "storing of Exception"
            )
            .Instruction.LoadSameLocal();
        var start = codeMatcher.Pos + 1;

        var end = codeMatcher
            .ExpectForward(
                i =>
                    i.CallMatches(m =>
                        m.DeclaringType == typeof(Log) && m.Name == nameof(Log.Error)
                    ),
                "call to Log.Error after storing Exception"
            )
            .Pos;

        _ = codeMatcher
            .Start()
            .Advance(start)
            .RemoveInstructions(end - start + 1)
            .Insert([loadException, new(OpCodes.Call, logException)]);
    }

    private static bool StartsExceptionHandler(ExceptionBlock block) =>
        block.blockType == ExceptionBlockType.BeginCatchBlock
        && block.catchType == typeof(Exception);
}
