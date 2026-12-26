// RunningHealthReport.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The <see cref="HealthReport"/> of the running game.
/// </summary>
internal static class RunningHealthReport
{
    internal static string Create(IReadOnlyList<ModHealth<ModContentPack>> mods) =>
        Create(mods, HealthTab.CreateAll());

    /// <param name="mods">The mods with their events.</param>
    /// <param name="tabs">The subsystems that can add a section.</param>
    internal static string Create(
        IReadOnlyList<ModHealth<ModContentPack>> mods,
        IReadOnlyList<HealthTab> tabs
    )
    {
        foreach (var tab in tabs)
        {
            tab.SetMods(mods, showsAllMods: true);
        }
        return HealthReport.Format(
            VersionControl.CurrentVersionStringWithRev,
            mods,
            Describe,
            tabs.Select(tab => tab.ReportSection).OfType<HealthReportSection>(),
            [.. LoadedModManager.RunningMods.Select(Describe)],
            CreateAnonymizer().Anonymize
        );
    }

    internal static ReportedMod Describe(ModContentPack mod)
    {
        string? version = null;
        if (mod.IsOfficialMod)
        {
            // The game and its expansions have no version of their own.
            version = VersionControl.CurrentVersionString;
        }
        else if (mod.ModMetaData is { } metaData)
        {
            _ = VersionCheck.TryGetVersionOf(metaData, out _, out version);
        }
        return new ReportedMod(mod.Name, mod.PackageIdPlayerFacing, version);
    }

    // Mod authors know the first two names from the logs that HugsLib's log publisher shares.
    private static ReportAnonymizer CreateAnonymizer() =>
        new(
            Environment.UserName,
            [
                (Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "[Home_dir]"),
                (Path.GetDirectoryName(GenFilePaths.ModsFolderPath), "[Rimworld_dir]"),
                (GenFilePaths.SaveDataFolderPath, "[Save_dir]"),
            ]
        );
}
