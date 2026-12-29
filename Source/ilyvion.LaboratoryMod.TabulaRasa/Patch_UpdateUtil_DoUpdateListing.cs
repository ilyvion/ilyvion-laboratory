// Patch_UpdateUtil_DoUpdateListing.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.LaboratoryMod.TabulaRasa;

/// <summary>
/// Disables Tabula Rasa's own update-notifications popup outright - our own popup (see
/// <see cref="TabulaRasaIntegrationMod"/>/<see cref="TabulaRasaUpdateAdapter"/>) absorbs its
/// <c>UpdateDef</c>s instead, so both mods don't show competing UI. It stays disabled while our
/// popup is turned off: that setting covers Tabula Rasa's updates too, which
/// <see cref="Patch_TabulaRasaMod_Settings"/> tells the player in Tabula Rasa's settings.
/// </summary>
[HarmonyPatch(
    typeof(global::TabulaRasa.UpdateUtil),
    nameof(global::TabulaRasa.UpdateUtil.DoUpdateListing)
)]
internal static class Patch_UpdateUtil_DoUpdateListing
{
    private static bool Prefix() => false;
}
