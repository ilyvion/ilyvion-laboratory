// Verse_UIRoot_UIRootOnGUI.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The overrides for the main menu and for a game both start with this method, once per GUI event. It
/// isn't called during loading screens or by a destroyed <see cref="Root"/>.
/// </summary>
[HarmonyPatch(typeof(UIRoot), nameof(UIRoot.UIRootOnGUI))]
internal static class Verse_UIRoot_UIRootOnGUI
{
    // After the game has reset the font and text settings for this event.
    private static void Postfix() => MainThreadDispatcher.DrainOnGUI();
}
