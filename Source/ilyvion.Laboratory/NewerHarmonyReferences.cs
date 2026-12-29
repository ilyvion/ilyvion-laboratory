// NewerHarmonyReferences.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Finds the mods that were built against a newer Harmony than the one that is running. The game runs
/// them all the same, but anything they use that the running version lacks fails.
/// </summary>
internal static class NewerHarmonyReferences
{
    private const string HarmonyName = "0Harmony";

    /// <param name="running">The version of the Harmony that is running.</param>
    /// <param name="mods">The mods, with everything that their assemblies reference.</param>
    /// <returns>A section with one item for each mod that was built against a newer version.</returns>
    internal static HealthReportSection CreateSection(
        Version running,
        IEnumerable<(ReportedMod Mod, IEnumerable<AssemblyName> References)> mods
    ) =>
        new(
            $"Built against a newer Harmony than {running} (only a problem if they use what it lacks)",
            [
                .. mods.Select(mod => (mod.Mod, Newest: NewestHarmonyIn(mod.References)))
                    .Where(mod => mod.Newest != null && mod.Newest > running)
                    .Select(mod => $"{mod.Mod.Name} [{mod.Mod.PackageId}]: Harmony {mod.Newest}"),
            ]
        );

    private static Version? NewestHarmonyIn(IEnumerable<AssemblyName> references) =>
        references
            .Where(reference => reference.Name == HarmonyName)
            .Max(reference => reference.Version);
}
