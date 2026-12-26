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
    /// The mods with an assembly that references the library. It is another list once the game has
    /// loaded all mods again.
    /// </summary>
    internal static List<ModContentPack> LaboratoryMods
    {
        get =>
            field ??= [
                .. LoadedModManager.RunningMods.Where(mod =>
                    mod.assemblies.loadedAssemblies.Any(UsesLaboratory)
                ),
            ];
        private set;
    }

    /// <summary>Has the mods found again, because the game loads all of them again.</summary>
    internal static void Forget() => LaboratoryMods = null!;

    /// <summary>
    /// The mods from the worst to the best, with the events in the
    /// <see cref="DiagnosticsRegistry"/> and the version mismatches, or the
    /// <see cref="FakePatchProblems"/> while some are shown.
    /// </summary>
    internal static List<ModHealth<ModContentPack>> GetAll() =>
        ModHealth.ForMods(
            // A mod without code can have version checks and migrations too.
            LaboratoryMods
                .Concat(
                    RunningVersionChecks
                        .All.Select(check => check.RequiringMod)
                        .OfType<ModContentPack>()
                )
                .Concat(
                    DefDatabase<MigrationDef>
                        .AllDefs.Select(def => def.modContentPack)
                        .OfType<ModContentPack>()
                ),
            FakePatchProblems.Shown ?? DiagnosticsRegistry.Current.GetEvents(),
            ModOf,
            mod => mod.Name,
            FakePatchProblems.Shown == null ? RunningVersionChecks.GetEvents() : null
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

    internal static ModContentPack? ModOf(string? packageId) =>
        packageId == null
            ? null
            : LoadedModManager.RunningMods.FirstOrDefault(mod => mod.PackageId == packageId);
}
