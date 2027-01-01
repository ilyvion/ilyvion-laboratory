// Verse_FloatMenuOption_SetSizeMode.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.UI;

namespace ilyvion.LaboratoryMod;

/// <summary>Gives a <see cref="FloatMenuDivider"/> its own size.</summary>
/// <remarks>
/// Has no <see cref="HarmonyPatch"/> attributes, so that <c>PatchAll</c> skips it and a failure to
/// apply it affects nothing else. Without it, dividers are as high as other options.
/// </remarks>
internal static class Verse_FloatMenuOption_SetSizeMode
{
    /// <summary>Turns the size of dividers off when it fails.</summary>
    internal static FailureGuard? _guard;

    internal static void Apply(
        Harmony harmony,
        FailureGuard guard,
        string methodName = nameof(FloatMenuOption.SetSizeMode)
    )
    {
        _guard = guard;
        try
        {
            var original =
                AccessTools.DeclaredMethod(typeof(FloatMenuOption), methodName)
                ?? throw new MissingMethodException(nameof(FloatMenuOption), methodName);
            _ = harmony.Patch(
                original,
                postfix: new HarmonyMethod(
                    typeof(Verse_FloatMenuOption_SetSizeMode),
                    nameof(Postfix)
                )
            );
        }
#pragma warning disable CA1031 // Do not catch general exception types - dividers work at any size
        catch (Exception e)
        {
            guard.Fail(e);
        }
#pragma warning restore CA1031
    }

    private static void Postfix(FloatMenuOption __instance)
    {
        if (__instance is not FloatMenuDivider divider || _guard is not { ShouldRun: true } guard)
        {
            return;
        }

        try
        {
            divider.UpdateSize();
        }
#pragma warning disable CA1031 // Do not catch general exception types - dividers work at any size
        catch (Exception e)
        {
            guard.Fail(e);
        }
#pragma warning restore CA1031
    }
}
