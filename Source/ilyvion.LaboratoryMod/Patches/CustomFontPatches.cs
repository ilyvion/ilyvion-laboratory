// CustomFontPatches.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Overrides the font properties of <see cref="Text"/> with those of the custom font dictated by
/// the <see cref="CustomFontManager"/>.
/// </summary>
/// <remarks>
/// Has no <see cref="HarmonyPatch"/> attributes, so that <c>PatchAll</c> skips it: dependent mods
/// call <see cref="CustomFontManager.EnableFeature"/> in their constructors, which run after this
/// mod's.
/// </remarks>
internal static class CustomFontPatches
{
    internal static void ApplyIfEnabled(Harmony harmony)
    {
        if (!CustomFontManager.featureEnabled)
        {
            return;
        }

        PatchGetter(harmony, nameof(Text.CurFontStyle), nameof(CurFontStylePrefix));
        PatchGetter(harmony, nameof(Text.CurTextFieldStyle), nameof(CurTextFieldStylePrefix));
        PatchGetter(harmony, nameof(Text.CurTextAreaStyle), nameof(CurTextAreaStylePrefix));
        PatchGetter(
            harmony,
            nameof(Text.CurTextAreaReadOnlyStyle),
            nameof(CurTextAreaReadOnlyStylePrefix)
        );
        PatchGetter(harmony, nameof(Text.LineHeight), nameof(LineHeightPrefix));
        PatchGetter(harmony, nameof(Text.SpaceBetweenLines), nameof(SpaceBetweenLinesPrefix));
    }

    private static void PatchGetter(Harmony harmony, string propertyName, string prefixName) =>
        _ = harmony.Patch(
            AccessTools.PropertyGetter(typeof(Text), propertyName)
                ?? throw new MissingMethodException(nameof(Text), propertyName),
            prefix: new HarmonyMethod(typeof(CustomFontPatches), prefixName)
        );

    private static bool CurFontStylePrefix(ref GUIStyle __result)
    {
        var style = CustomFontManager.Instance.CurrentFontStyle;
        if (style != null)
        {
            style.alignment = Text.Anchor;
            style.wordWrap = Text.WordWrap;
        }
        return UseOriginalUnlessSet(style, ref __result);
    }

    private static bool CurTextFieldStylePrefix(ref GUIStyle __result) =>
        UseOriginalUnlessSet(CustomFontManager.Instance.CurrentTextFieldStyle, ref __result);

    private static bool CurTextAreaStylePrefix(ref GUIStyle __result) =>
        UseOriginalUnlessSet(CustomFontManager.Instance.CurrentTextAreaStyle, ref __result);

    private static bool CurTextAreaReadOnlyStylePrefix(ref GUIStyle __result) =>
        UseOriginalUnlessSet(CustomFontManager.Instance.CurrentTextAreaReadOnlyStyle, ref __result);

    private static bool LineHeightPrefix(ref float __result) =>
        UseOriginalUnlessSet(CustomFontManager.Instance.CurrentLineHeight, ref __result);

    private static bool SpaceBetweenLinesPrefix(ref float __result) =>
        UseOriginalUnlessSet(CustomFontManager.Instance.CurrentSpaceBetweenLines, ref __result);

    private static bool UseOriginalUnlessSet(GUIStyle? customStyle, ref GUIStyle result)
    {
        if (customStyle == null)
        {
            return true;
        }

        result = customStyle;
        return false;
    }

    private static bool UseOriginalUnlessSet(float? customValue, ref float result)
    {
        if (!customValue.HasValue)
        {
            return true;
        }

        result = customValue.Value;
        return false;
    }
}
