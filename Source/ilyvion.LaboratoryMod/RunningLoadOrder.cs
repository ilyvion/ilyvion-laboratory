// RunningLoadOrder.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The running mods that load before the Laboratory although they need it, for the warning at the
/// main menu, the <see cref="HealthWindow"/> and the copied health report.
/// </summary>
internal static class RunningLoadOrder
{
    /// <summary>
    /// The mods that load too early. The load order only changes between launches, so they are found
    /// once. Tests substitute their own.
    /// </summary>
    internal static IReadOnlyList<LoadedTooEarly> All
    {
        get => field ??= FindAll(LoadedModManager.RunningMods);
        set;
    }

    /// <summary>Has the mods found again, because the game loads all of them again.</summary>
    internal static void Forget() => All = null!;

    /// <summary>The mods as events, each with its mod.</summary>
    internal static IEnumerable<(ModContentPack? Mod, DiagnosticEvent Event)> GetEvents() =>
        All.Select(problem =>
            ((ModContentPack?)problem.Mod, (DiagnosticEvent)new LoadedTooEarlyEvent(problem))
        );

    /// <param name="mods">The mods, in load order.</param>
    internal static List<LoadedTooEarly> FindAll(IEnumerable<ModContentPack> mods) =>
        [
            .. mods.TakeWhile(mod => !IsLaboratory(mod.ModMetaData?.PackageIdNonUnique))
                .Where(NamesLaboratory)
                .Select(mod => new LoadedTooEarly(mod, HasUnloadedAssemblies(mod))),
        ];

    /// <summary>
    /// Whether the About.xml of <paramref name="mod"/> says that it needs the Laboratory or loads
    /// after it. This also finds mods whose assemblies the game couldn't load.
    /// </summary>
    internal static bool NamesLaboratory(ModContentPack mod) =>
        mod.ModMetaData is { } metaData
        && (
            metaData.Dependencies?.Any(dependency => IsLaboratory(dependency.packageId)) == true
            || metaData.LoadAfter?.Any(IsLaboratory) == true
            || metaData.ForceLoadAfter?.Any(IsLaboratory) == true
        );

    private static bool IsLaboratory(string? packageId) =>
        string.Equals(packageId, VersionCheck.OurModId, StringComparison.OrdinalIgnoreCase);

    // The game leaves out an assembly with a type that it can't load, such as one that derives from
    // a class of the Laboratory while that isn't loaded.
    internal static bool HasUnloadedAssemblies(ModContentPack mod) =>
        AssemblyFilesOf(mod).Count > mod.assemblies.loadedAssemblies.Count;

    /// <summary>The files that the game loads the assemblies of <paramref name="mod"/> from.</summary>
    internal static List<Tuple<string, FileInfo>> AssemblyFilesOf(ModContentPack mod) =>
        ModContentPack.GetAllFilesForModPreserveOrder(
            mod,
            "Assemblies/",
            extension => extension.Equals(".dll", StringComparison.OrdinalIgnoreCase)
        );
}

/// <summary>
/// A mod that needs the Laboratory, but loads before it.
/// </summary>
/// <param name="Mod">The mod.</param>
/// <param name="HasUnloadedAssemblies">Whether the game left out some of the mod's code.</param>
internal sealed record LoadedTooEarly(ModContentPack Mod, bool HasUnloadedAssemblies)
{
    /// <summary>
    /// The problem as the warning at the main menu shows it, and as the player can turn it off.
    /// </summary>
    internal VersionMismatch Mismatch =>
        new(
            Mod.Name,
            Mod.ModMetaData,
            CheckedMod.Active(IlyvionsLaboratoryMod._mod.Content.ModMetaData),
            new Version(),
            "",
            IsTooNew: false
        )
        {
            LoadsTooEarly = true,
        };
}

/// <summary>
/// A mod that needs the Laboratory, but loads before it.
/// </summary>
internal sealed class LoadedTooEarlyEvent(LoadedTooEarly problem)
    : DiagnosticEvent($"load {problem.Mod.PackageId} after the Laboratory", [])
{
    // Asked each time, since the player can turn the warning on and off while the game runs.
    private bool IsTurnedOff =>
        IlyvionsLaboratoryMod._mod.Settings.IsAcknowledged(problem.Mismatch);

    internal override HealthStatus Status =>
        problem.HasUnloadedAssemblies ? HealthStatus.Broken : HealthStatus.Degraded;

    internal override string ReportText =>
        $"{problem.Mod.Name} loads before {problem.Mismatch.TargetMod.Name}, but should load after it"
        + (problem.HasUnloadedAssemblies ? "; some of its assemblies could not be loaded" : "")
        + (IsTurnedOff ? RunningHealthReport.TurnedOffNote : "");

    internal override string DisplayText
    {
        get
        {
            VerbatimDetails details = new();
            var mod = details.Add(problem.Mod.Name);
            var laboratory = details.Add(problem.Mismatch.TargetMod.Name);
            var text = details.InsertInto(
                problem.HasUnloadedAssemblies
                    ? LanguageData.Health.LoadOrder.CodeNotLoaded(mod, laboratory)
                    : LanguageData.Health.LoadOrder.TooEarly(mod, laboratory)
            );
            return IsTurnedOff ? $"{text}\n{LanguageData.Health.Versions.TurnedOff}" : text;
        }
    }
}
