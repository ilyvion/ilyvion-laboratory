// CustomFontPatchesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class CustomFontPatchesTests
{
    private const string HarmonyId = "ilyvion.laboratory.tests.customfontpatches";

    private static readonly string[] PatchedProperties =
    [
        nameof(Text.CurFontStyle),
        nameof(Text.CurTextFieldStyle),
        nameof(Text.CurTextAreaStyle),
        nameof(Text.CurTextAreaReadOnlyStyle),
        nameof(Text.LineHeight),
        nameof(Text.SpaceBetweenLines),
    ];

    private bool originalFeatureEnabled;
    private TextAnchor originalAnchor;
    private bool originalWordWrap;

    [SetUp]
    public void SetUp()
    {
        originalFeatureEnabled = CustomFontManager.featureEnabled;
        originalAnchor = Text.Anchor;
        originalWordWrap = Text.WordWrap;
    }

    [TearDown]
    public void TearDown()
    {
        new Harmony(HarmonyId).UnpatchAll(HarmonyId);
        CustomFontManager.featureEnabled = true;
        CustomFontManager.Instance.ClearFont();
        CustomFontManager.featureEnabled = originalFeatureEnabled;
        Text.Anchor = originalAnchor;
        Text.WordWrap = originalWordWrap;
    }

    private static CustomFontManager EnableAndApply()
    {
        CustomFontManager.EnableFeature();
        CustomFontPatches.ApplyIfEnabled(new Harmony(HarmonyId));
        var manager = CustomFontManager.Instance;
        manager.ClearFont();
        return manager;
    }

    private static bool IsPatched(string propertyName) =>
        Harmony
            .GetPatchInfo(AccessTools.PropertyGetter(typeof(Text), propertyName))
            ?.Prefixes.Any(p => p.owner == HarmonyId)
        ?? false;

    [Test]
    public static void NothingIsPatchedWhenTheFeatureIsNotEnabled()
    {
        CustomFontManager.featureEnabled = false;

        CustomFontPatches.ApplyIfEnabled(new Harmony(HarmonyId));

        Expect.None(PatchedProperties, IsPatched);
    }

    [Test]
    public static void EveryFontPropertyIsPatchedWhenTheFeatureIsEnabled()
    {
        _ = EnableAndApply();

        Expect.All(PatchedProperties, IsPatched);
    }

    // PatchAll runs before dependent mods have had a chance to enable the feature.
    [Test]
    public static void PatchAllDoesNotPatchTheFontProperties()
    {
        var patchedTypes = AccessTools
            .GetTypesFromAssembly(typeof(CustomFontPatches).Assembly)
            .SelectMany(HarmonyMethodExtensions.GetFromType)
            .Select(m => m.declaringType);

        Expect.None(patchedTypes, t => t == typeof(Text));
    }

    [Test]
    public static void EachPropertyReturnsItsOwnCustomValue()
    {
        var manager = EnableAndApply();
        var fontStyle = new GUIStyle();
        var textFieldStyle = new GUIStyle();
        var textAreaStyle = new GUIStyle();
        var textAreaReadOnlyStyle = new GUIStyle();
        manager.CurrentFontStyle = fontStyle;
        manager.CurrentTextFieldStyle = textFieldStyle;
        manager.CurrentTextAreaStyle = textAreaStyle;
        manager.CurrentTextAreaReadOnlyStyle = textAreaReadOnlyStyle;
        manager.CurrentLineHeight = 123f;
        manager.CurrentSpaceBetweenLines = 45f;

        Expect.IsTrue(ReferenceEquals(fontStyle, Text.CurFontStyle));
        Expect.IsTrue(ReferenceEquals(textFieldStyle, Text.CurTextFieldStyle));
        Expect.IsTrue(ReferenceEquals(textAreaStyle, Text.CurTextAreaStyle));
        Expect.IsTrue(ReferenceEquals(textAreaReadOnlyStyle, Text.CurTextAreaReadOnlyStyle));
        Expect.AreEqual(123f, Text.LineHeight);
        Expect.AreEqual(45f, Text.SpaceBetweenLines);
    }

    [Test]
    public static void CustomFontStyleFollowsTheCurrentAnchorAndWordWrap()
    {
        var manager = EnableAndApply();
        manager.CurrentFontStyle = new GUIStyle();
        Text.Anchor = TextAnchor.LowerRight;
        Text.WordWrap = false;

        Expect.AreEqual(TextAnchor.LowerRight, Text.CurFontStyle.alignment);
        Expect.IsFalse(Text.CurFontStyle.wordWrap);

        Text.WordWrap = true;

        Expect.IsTrue(Text.CurFontStyle.wordWrap);
    }

    [Test]
    public static void VanillaValuesAreUsedWhenNoCustomFontIsInUse()
    {
        _ = EnableAndApply();
        var font = (int)Text.Font;

        Expect.IsTrue(ReferenceEquals(Text.fontStyles[font], Text.CurFontStyle));
        Expect.IsTrue(ReferenceEquals(Text.textFieldStyles[font], Text.CurTextFieldStyle));
        Expect.IsTrue(ReferenceEquals(Text.textAreaStyles[font], Text.CurTextAreaStyle));
        Expect.IsTrue(
            ReferenceEquals(Text.textAreaReadOnlyStyles[font], Text.CurTextAreaReadOnlyStyle)
        );
        Expect.AreEqual(Text.LineHeightOf(Text.Font), Text.LineHeight);
    }
}
