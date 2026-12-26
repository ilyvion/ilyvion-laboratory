// RunningModHealth.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The health of the running mods that use the Laboratory, for the settings page and the
/// <see cref="HealthWindow"/>.
/// </summary>
internal static class RunningModHealth
{
    /// <summary>
    /// The mods with an assembly that references the library. The running mods and their assemblies
    /// don't change after the game has started.
    /// </summary>
    internal static List<ModContentPack> LaboratoryMods =>
        field ??= [
            .. LoadedModManager.RunningMods.Where(mod =>
                mod.assemblies.loadedAssemblies.Any(UsesLaboratory)
            ),
        ];

    /// <summary>
    /// The mods from the worst to the best, with the events in the
    /// <see cref="DiagnosticsRegistry"/>, or the <see cref="FakePatchProblems"/> while some are
    /// shown.
    /// </summary>
    internal static List<ModHealth<ModContentPack>> GetAll() =>
        ModHealth.ForMods(
            LaboratoryMods,
            FakePatchProblems.Shown ?? DiagnosticsRegistry.Current.GetEvents(),
            ModOf,
            mod => mod.Name
        );

    private static bool UsesLaboratory(Assembly assembly)
    {
        var library = typeof(DiagnosticsRegistry).Assembly.GetName().Name;
        return assembly.GetReferencedAssemblies().Any(reference => reference.Name == library);
    }

    internal static ModContentPack? ModOf(Assembly assembly) =>
        LoadedModManager.RunningMods.FirstOrDefault(mod =>
            mod.assemblies.loadedAssemblies.Contains(assembly)
        );
}
