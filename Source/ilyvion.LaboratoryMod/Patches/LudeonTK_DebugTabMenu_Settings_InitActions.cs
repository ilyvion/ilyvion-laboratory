// LudeonTK_DebugTabMenu_Settings_InitActions.cs
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

#if !v1_3
#if !v1_4
using LudeonTK;
#endif
using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch(typeof(DebugTabMenu_Settings), nameof(DebugTabMenu_Settings.InitActions))]
internal static class LudeonTK_DebugTabMenu_Settings_InitActions
{
    private static void Postfix(DebugTabMenu_Settings __instance)
    {
        // The game makes each setting's label from its field's name.
        foreach (var fi in typeof(IlyvionDebugViewSettings).GetFields(AccessTools.all))
        {
            __instance.AddNode(fi, IlyvionDebugActionAttribute.IlyvionLaboratoryCategory);
        }
    }
}
#endif
