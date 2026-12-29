// TabulaRasaIntegrationMod.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod.TabulaRasa;

/// <summary>
/// The interop mod class enabling the Tabula Rasa integration for ilyvion's Laboratory. Only ever
/// loads when Tabula Rasa is active, via <c>LoadFolders.xml</c>'s <c>IfModActive</c> gating.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Microsoft.Performance",
    "CA1812:AvoidUninstantiatedInternalClasses",
    Justification = "Class is instantiated via reflection"
)]
internal sealed class TabulaRasaIntegrationMod : IlyvionMod
{
    internal const string TabulaRasaPackageId = "neronix17.toolbox";

    public TabulaRasaIntegrationMod(ModContentPack content)
        : base(content)
    {
        // Without the patches, Tabula Rasa shows its updates in its own popup.
        if (PatchIntegration(TabulaRasaPackageId).Status == ModIntegrationStatus.Active)
        {
            UpdateNotifications.RegisterUpdateSource(TabulaRasaUpdateAdapter.GetEntries);
        }
    }
}
