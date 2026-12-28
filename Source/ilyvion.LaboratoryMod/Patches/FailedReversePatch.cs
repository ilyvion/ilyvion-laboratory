// FailedReversePatch.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Reflection.Emit;

namespace ilyvion.LaboratoryMod;

internal static class FailedReversePatch
{
    private static readonly ConstructorInfo _constructor_InvalidOperationException =
        AccessTools.Constructor(typeof(InvalidOperationException), [typeof(string)])
        ?? throw new MissingMethodException(nameof(InvalidOperationException), ".ctor");

    /// <summary>
    /// The complete method body for a reverse patch whose transpiler could not be applied: it
    /// throws an <see cref="InvalidOperationException"/>. The original instructions can't be used,
    /// since the reverse patch's parameters have different types than the original method's.
    /// </summary>
    /// <param name="feature">The public type that is unavailable without the reverse patch.</param>
    internal static IEnumerable<CodeInstruction> Body(string feature) =>
        [
            new(
                OpCodes.Ldstr,
                $"{feature} is unavailable: the game method it is based on could not be patched. "
                    + "See the 'Could not reverse patch' error logged when the game started."
            ),
            new(OpCodes.Newobj, _constructor_InvalidOperationException),
            new(OpCodes.Throw),
        ];
}
