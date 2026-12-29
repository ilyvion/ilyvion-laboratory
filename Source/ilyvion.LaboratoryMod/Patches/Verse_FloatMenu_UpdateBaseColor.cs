// Verse_FloatMenu_UpdateBaseColor.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.UI;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Fades a menu and its <see cref="FloatSubMenu"/>s together as the mouse moves away from them.
/// </summary>
/// <remarks>
/// Has no <see cref="HarmonyPatch"/> attributes, so that <c>PatchAll</c> skips it and a failure to
/// apply it affects nothing else. Without it, the menus stay opaque until they close.
/// </remarks>
internal static class Verse_FloatMenu_UpdateBaseColor
{
    /// <summary>Turns the fading off when it fails.</summary>
    internal static FailureGuard? _guard;

    internal static void Apply(
        Harmony harmony,
        FailureGuard guard,
        string methodName = nameof(FloatMenu.UpdateBaseColor)
    )
    {
        _guard = guard;
        try
        {
            var original =
                AccessTools.DeclaredMethod(typeof(FloatMenu), methodName)
                ?? throw new MissingMethodException(nameof(FloatMenu), methodName);
            _ = harmony.Patch(
                original,
                postfix: new HarmonyMethod(typeof(Verse_FloatMenu_UpdateBaseColor), nameof(Postfix))
            );
        }
#pragma warning disable CA1031 // Do not catch general exception types - submenus work without fading
        catch (Exception e)
        {
            guard.Fail(e);
        }
#pragma warning restore CA1031
    }

    // The original makes the menu opaque, since it doesn't vanish by itself while a submenu is open.
    private static void Postfix(FloatMenu __instance, ref Color ___baseColor)
    {
        if (_guard is not { ShouldRun: true } guard)
        {
            return;
        }

        try
        {
            if (FloatSubMenu.GetOpacity(__instance) is { } opacity)
            {
                ___baseColor = new Color(1f, 1f, 1f, opacity);
            }
        }
#pragma warning disable CA1031 // Do not catch general exception types - submenus work without fading
        catch (Exception e)
        {
            guard.Fail(e);
        }
#pragma warning restore CA1031
    }
}
