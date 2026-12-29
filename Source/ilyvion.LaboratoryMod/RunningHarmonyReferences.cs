// RunningHarmonyReferences.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The running mods that were built against a newer Harmony than the one that is running, for the
/// copied health report. It is only a hint, so it isn't a problem of the mod.
/// </summary>
internal static class RunningHarmonyReferences
{
    /// <summary>
    /// The section for the report. The assemblies only change between launches, so it is made once.
    /// Tests substitute their own.
    /// </summary>
    internal static HealthReportSection Section
    {
        get =>
            field ??= CreateSection(
                typeof(Harmony).Assembly.GetName().Version ?? new Version(),
                LoadedModManager.RunningMods
            );
        set;
    }

    /// <summary>Has the section made again, because the game loads all mods again.</summary>
    internal static void Forget() => Section = null!;

    /// <param name="running">The version of the Harmony that is running.</param>
    /// <param name="mods">The mods to look at.</param>
    internal static HealthReportSection CreateSection(
        Version running,
        IEnumerable<ModContentPack> mods
    ) =>
        NewerHarmonyReferences.CreateSection(
            running,
            mods.Select(mod =>
                (
                    RunningHealthReport.Describe(mod),
                    AssembliesOf(mod).SelectMany(assembly => assembly.GetReferencedAssemblies())
                )
            )
        );

    // An assembly with a type that needs something the running Harmony lacks is one that the game
    // leaves out of the mod's assemblies, although it is loaded.
    private static IEnumerable<Assembly> AssembliesOf(ModContentPack mod) =>
        RunningLoadOrder.HasUnloadedAssemblies(mod)
            ? mod.assemblies.loadedAssemblies.Union(LeftOutAssembliesOf(mod))
            : mod.assemblies.loadedAssemblies;

    private static IEnumerable<Assembly> LeftOutAssembliesOf(ModContentPack mod)
    {
        var names = RunningLoadOrder
            .AssemblyFilesOf(mod)
            .Select(file => NameOf(file.Item2))
            .OfType<string>()
            .ToHashSet();
        return AppDomain
            .CurrentDomain.GetAssemblies()
            .Where(assembly => assembly.FullName is { } name && names.Contains(name));
    }

    private static string? NameOf(FileInfo file)
    {
        try
        {
            return AssemblyName.GetAssemblyName(file.FullName).FullName;
        }
        catch (Exception e)
            when (e
                    is BadImageFormatException
                        or IOException
                        or UnauthorizedAccessException
                        or System.Security.SecurityException
            )
        {
            // Not a .NET assembly, or not readable, so the game couldn't load it either.
            return null;
        }
    }
}
