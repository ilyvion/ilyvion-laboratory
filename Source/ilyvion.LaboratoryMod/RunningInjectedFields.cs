// RunningInjectedFields.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The injected fields of the running mods that use the Laboratory.
/// </summary>
/// <param name="Fields">
/// The bound fields, or all the declared ones if it isn't known which are bound.
/// </param>
/// <param name="BindingIsKnown">Whether it is known which fields are bound.</param>
internal sealed record RunningInjectedFields(
    IReadOnlyList<InjectedField> Fields,
    bool BindingIsKnown
)
{
    /// <summary>
    /// The fields in the running game. Mods can't add any while it runs, so they are only found
    /// once. Tests substitute their own.
    /// </summary>
    internal static RunningInjectedFields Current
    {
        get => field ??= Find();
        set;
    }

    /// <summary>Has the fields found again, because the game loads all mods again.</summary>
    internal static void Forget() => Current = null!;

    private static RunningInjectedFields Find() =>
#if v1_7_OR_GREATER
        // The game binds the fields before it runs any code of mods, and only logs the outcome.
        new(InjectedFieldShim.FindDeclaredInRunningMods(), BindingIsKnown: false);
#else
        new(DiagnosticsRegistry.Current.GetInjectedFields(), BindingIsKnown: true);
#endif
}
