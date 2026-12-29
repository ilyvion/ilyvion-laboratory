// RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch(
    typeof(VersionUpdateDialogMaker),
    nameof(VersionUpdateDialogMaker.CreateVersionUpdateDialogIfNecessary)
)]
internal static class RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary
{
    /// <summary>
    /// Whether the versions were checked since the game was started. The patched method runs each
    /// time the main menu loads, but mod versions only change between launches.
    /// </summary>
    internal static bool _checkedThisLaunch;

    internal static void Postfix()
    {
        if (_checkedThisLaunch)
        {
            return;
        }
        _checkedThisLaunch = true;

        var settings = IlyvionsLaboratoryMod._mod.Settings;
        var mismatches = VersionCheckResult
            .FindAll(DefDatabase<VersionCheckDef>.AllDefs, Laboratory.Logger.LogWarning)
            .SelectMany(check => check.Mismatches)
            .Concat(RunningLoadOrder.All.Select(problem => problem.Mismatch))
            .Where(m => !settings.IsAcknowledged(m))
            .ToList();
        if (mismatches.Count == 0)
        {
            return;
        }

        Find.WindowStack.Add(
            new VersionMismatchDialog(
                mismatches,
                ModPages.For(mismatches),
                acknowledged =>
                {
                    settings.Acknowledge(acknowledged);
                    // The game only writes mod settings when their settings window closes.
                    settings.Write();
                }
            )
        );
    }
}
