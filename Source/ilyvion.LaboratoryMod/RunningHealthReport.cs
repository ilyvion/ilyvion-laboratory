// RunningHealthReport.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The <see cref="HealthReport"/> of the running game.
/// </summary>
internal static class RunningHealthReport
{
    /// <summary>Follows a problem whose warning the player has turned off.</summary>
    internal const string TurnedOffNote = " (the player turned off the warning about this)";

    /// <summary>
    /// Whether <paramref name="report"/> lists all of <paramref name="problems"/> under their mods,
    /// no matter which warnings were turned off and which versions the mods had.
    /// </summary>
    internal static bool ListsAll(
        string report,
        IEnumerable<(ModContentPack? Mod, DiagnosticEvent Event)> problems
    ) =>
        HealthReport.ListsAll(
            WithoutTurnedOffNotes(report),
            problems.Select(problem =>
                (
                    problem.Mod == null ? null : Describe(problem.Mod),
                    WithoutTurnedOffNotes(problem.Event.ReportText)
                )
            ),
            CreateAnonymizer().Anonymize
        );

    private static string WithoutTurnedOffNotes(string text) =>
#if v1_6_OR_GREATER
        text.Replace(TurnedOffNote, "", StringComparison.Ordinal);
#else
        text.Replace(TurnedOffNote, "");
#endif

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
            tabs.Select(tab => tab.ReportSection)
                .OfType<HealthReportSection>()
                .Append(RunningHarmonyReferences.Section),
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
