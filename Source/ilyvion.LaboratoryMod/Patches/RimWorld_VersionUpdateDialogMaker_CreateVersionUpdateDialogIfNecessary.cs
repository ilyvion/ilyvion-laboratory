using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch(
    typeof(VersionUpdateDialogMaker),
    nameof(VersionUpdateDialogMaker.CreateVersionUpdateDialogIfNecessary)
)]
internal static class RimWorld_VersionUpdateDialogMaker_CreateVersionUpdateDialogIfNecessary
{
    internal static void Postfix()
    {
        var settings = IlyvionsLaboratoryMod._mod.Settings;
        var mismatches = VersionMismatch
            .FindAll(DefDatabase<VersionCheckDef>.AllDefs)
            .Where(m => !settings.AcknowledgedVersionMismatches.Contains(m.AcknowledgementKey))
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
