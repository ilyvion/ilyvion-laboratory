// Verse_UIRoot_Entry_Init.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch(typeof(UIRoot_Entry), nameof(UIRoot_Entry.Init))]
internal static class Verse_UIRoot_Entry_Init
{
    private static void Postfix() => GameLifecycle.Notify_MainMenuReached();
}
