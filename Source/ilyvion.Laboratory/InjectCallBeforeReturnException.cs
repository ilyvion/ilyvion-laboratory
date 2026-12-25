// InjectCallBeforeReturnException.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

#pragma warning disable CA1032 // Implement standard exception constructors
/// <summary>
/// Exception thrown when <see cref="TranspilerUtility.InjectCallBeforeReturn"/> fails to inject
/// its call. <see cref="TranspilerUtility.PatchOrOriginal"/> handles it like any other
/// <see cref="TranspilerMismatchException"/>.
/// </summary>
/// <param name="instructions">The instructions at the point the exception was thrown.</param>
/// <param name="detail">What could not be injected, and why.</param>
[method: SinceVersion(0, 35, 0)]
[Serializable]
[SinceVersion(0, 27, 0)]
public class InjectCallBeforeReturnException(
    IEnumerable<CodeInstruction> instructions,
    string detail
) : TranspilerMismatchException(detail)
{
    /// <summary>
    /// Creates the exception with a detail that doesn't say why the call could not be injected.
    /// </summary>
    /// <param name="instructions">The instructions at the point the exception was thrown.</param>
    [SinceVersion(0, 27, 0)]
    public InjectCallBeforeReturnException(IEnumerable<CodeInstruction> instructions)
        : this(instructions, "could not inject a call before the return.") { }

    /// <summary>
    /// Gets the instructions at the point the exception was thrown.
    /// </summary>
    [SinceVersion(0, 27, 0)]
    public IEnumerable<CodeInstruction> Instructions { get; } = instructions;
}
#pragma warning restore CA1032 // Implement standard exception constructors
