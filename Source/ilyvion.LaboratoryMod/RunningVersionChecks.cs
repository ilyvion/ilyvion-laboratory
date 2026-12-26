// RunningVersionChecks.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The version checks of the running mods, for the <see cref="HealthWindow"/> and the copied health
/// report.
/// </summary>
internal static class RunningVersionChecks
{
    /// <summary>
    /// The results of all version checks. Mod versions only change between launches, so they are
    /// found once. The check at the main menu logs the warnings about them. Tests substitute their
    /// own.
    /// </summary>
    internal static IReadOnlyList<VersionCheckResult> All
    {
        get => field ??= VersionCheckResult.FindAll(DefDatabase<VersionCheckDef>.AllDefs, _ => { });
        set;
    }

    /// <summary>Has the results found again, because the game loads all mods again.</summary>
    internal static void Forget() => All = null!;

    /// <summary>The mismatches as events, each with the mod that has the version check.</summary>
    internal static IEnumerable<(ModContentPack? Mod, DiagnosticEvent Event)> GetEvents() =>
        All.SelectMany(check =>
            check.Mismatches.Select(mismatch =>
                (check.RequiringMod, (DiagnosticEvent)new VersionMismatchEvent(check, mismatch))
            )
        );

    /// <summary>
    /// The version checks of <paramref name="mod"/> that found no mismatch: the installed version is
    /// accepted, or it couldn't be compared.
    /// </summary>
    internal static IEnumerable<VersionCheckResult> WithoutMismatchOf(ModContentPack? mod) =>
        All.Where(check => check.RequiringMod == mod && !check.Mismatches.Any());
}

/// <summary>
/// A mod that isn't active, or is installed in a version that another mod doesn't accept.
/// </summary>
/// <param name="check">The version check that found it.</param>
/// <param name="mismatch">What is wrong with the mod.</param>
internal sealed class VersionMismatchEvent(VersionCheckResult check, VersionMismatch mismatch)
    : DiagnosticEvent($"check the version of {mismatch.TargetMod.PackageId}", [])
{
    // Asked each time, since the player can turn the warning on and off while the game runs.
    private bool IsTurnedOff => IlyvionsLaboratoryMod._mod.Settings.IsAcknowledged(mismatch);

    internal override HealthStatus Status => HealthStatus.Degraded;

    internal override string ReportText =>
        check.ReportTextOf(mismatch)
        + (IsTurnedOff ? " (the player turned off the warning about this)" : "");

    internal override string DisplayText =>
        IsTurnedOff
            ? $"{check.DisplayTextOf(mismatch)}\n{LanguageData.Health.Versions.TurnedOff}"
            : check.DisplayTextOf(mismatch);
}
