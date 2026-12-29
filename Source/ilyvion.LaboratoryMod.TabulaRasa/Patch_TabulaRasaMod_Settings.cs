// Patch_TabulaRasaMod_Settings.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.LaboratoryMod.TabulaRasa;

/// <summary>
/// Adds a note to the top of Tabula Rasa's settings saying that our popup shows its updates, and
/// that our settings control them.
/// </summary>
[HarmonyPatch(
    typeof(global::TabulaRasa.TabulaRasaMod),
#if v1_3
    nameof(global::TabulaRasa.TabulaRasaMod.DoSettings_General)
#else
    nameof(global::TabulaRasa.TabulaRasaMod.DoOptionsCategoryContents)
#endif
)]
internal static class Patch_TabulaRasaMod_Settings
{
    private static void Prefix(Listing_Standard __0)
    {
        _ = __0.Label(LanguageData.UpdateNotifications.TabulaRasa.SettingsNote);
        __0.Gap();
    }
}
