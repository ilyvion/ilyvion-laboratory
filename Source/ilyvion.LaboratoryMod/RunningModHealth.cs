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
    /// <see cref="DiagnosticsRegistry"/>, the version mismatches, the failed XML patches and the mods
    /// that load too early, or the <see cref="FakePatchProblems"/> while some are shown.
    /// </summary>
    internal static List<ModHealth<ModContentPack>> GetAll()
    {
        var mods = FindMods();
        return ModHealth.ForMods(
            mods,
            FakePatchProblems.Shown ?? DiagnosticsRegistry.Current.GetEvents(),
            ModOf,
            mod => mod.Name,
            FakePatchProblems.Shown == null ? StartupEventsOf(mods) : null
        );
    }

    /// <summary>
    /// The problems that are there as soon as the game has loaded, and again in each session until
    /// the mods or the game change: the version mismatches, the mods that load too early and the
    /// failed XML patches. Each is with the mod it belongs to. They aren't in the
    /// <see cref="DiagnosticsRegistry"/>.
    /// </summary>
    internal static List<(ModContentPack? Mod, DiagnosticEvent Event)> GetStartupProblems() =>
        [.. StartupEventsOf(FindMods())];

    // A mod without code can have version checks and migrations too.
    private static HashSet<ModContentPack> FindMods() =>
        [
            .. LaboratoryMods,
            .. RunningVersionChecks
                .All.Select(check => check.RequiringMod)
                .OfType<ModContentPack>(),
            .. DefDatabase<MigrationDef>
                .AllDefs.Select(def => def.modContentPack)
                .OfType<ModContentPack>(),
        ];

    private static IEnumerable<(ModContentPack? Mod, DiagnosticEvent Event)> StartupEventsOf(
        HashSet<ModContentPack> mods
    ) =>
        RunningVersionChecks
            .GetEvents()
            .Concat(RunningLoadOrder.GetEvents())
            .Concat(XmlPatchEventsOf(mods));

    /// <summary>
    /// The failed XML patches of <paramref name="mods"/> and of the mods that only name the
    /// Laboratory in their About.xml, such as those that use its patch operations.
    /// </summary>
    private static IEnumerable<(ModContentPack? Mod, DiagnosticEvent Event)> XmlPatchEventsOf(
        HashSet<ModContentPack> mods
    ) =>
        (RunningXmlPatches.Failures ?? [])
            .Where(failure =>
                mods.Contains(failure.Mod) || RunningLoadOrder.NamesLaboratory(failure.Mod)
            )
            .Select(failure => ((ModContentPack?)failure.Mod, (DiagnosticEvent)failure.Event));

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
