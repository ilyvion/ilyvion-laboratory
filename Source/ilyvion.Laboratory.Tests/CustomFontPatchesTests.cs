// CustomFontPatchesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.Extensions;
using ilyvion.Laboratory.UI;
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
            .GetPatchInfo(AccessTools.PropertyGetter(typeof(Text), propertyName)!)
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

    // Regression guard: the measurements of the first game font read used to be kept for the key,
    // and returned for the other game fonts too.
    [Test]
    public static void KeyWithoutAFontUsesTheMeasurementsOfTheCurrentGameFont()
    {
        var manager = EnableAndApply();
        manager.SetCurrentFontKey(Guid.NewGuid().ToString());

        using (GUIScope.Font(GameFont.Small))
        {
            Expect.AreEqual(Text.LineHeightOf(GameFont.Small), Text.LineHeight);
        }
        using (GUIScope.Font(GameFont.Medium))
        {
            Expect.AreEqual(Text.LineHeightOf(GameFont.Medium), Text.LineHeight);
        }
    }

    // Regression guard: a font first measured inside a scope used to keep the measurements of the
    // scope's size and style.
    [Test]
    public static IEnumerator FontFirstMeasuredInsideAScopeKeepsItsOwnMeasurements()
    {
        var manager = EnableAndApply();
        var expectedKey = Guid.NewGuid().ToString();
        var key = Guid.NewGuid().ToString();
        var font = Font.GetOSInstalledFontNames()[0];
        manager.AddFont(expectedKey, 20, font);
        manager.AddFont(key, 20, font);

        return DrawingWindow.RunOnce(() =>
        {
            manager.UseFont(expectedKey);
            var expectedLineHeight = Text.LineHeight;
            var expectedSpace = Text.SpaceBetweenLines;

            manager.UseFont(key);
            using (GUIScope.FontSize(60))
            using (GUIScope.FontStyle(FontStyle.Bold))
            {
                Expect.AreEqual(expectedLineHeight, Text.LineHeight, "Line height in the scope");
                Expect.AreEqual(expectedSpace, Text.SpaceBetweenLines, "Space in the scope");
                Expect.AreEqual(60, Text.CurFontStyle.fontSize, "Size of the scope");
                Expect.AreEqual(FontStyle.Bold, Text.CurFontStyle.fontStyle, "Style of the scope");
            }

            // Reads the values kept for the key.
            manager.UseFont(key);
            Expect.AreEqual(expectedLineHeight, Text.LineHeight, "Line height after the scope");
            Expect.AreEqual(expectedSpace, Text.SpaceBetweenLines, "Space after the scope");
        });
    }

    private static readonly List<(int Size, FontStyle Style)> _measuredWith = [];

    private static void RecordMeasuringStyle() =>
        _measuredWith.Add((Text.CurFontStyle.fontSize, Text.CurFontStyle.fontStyle));

    // Bold text is as high as normal text in many fonts, so the style itself is checked.
    [Test]
    public static IEnumerator FontIsMeasuredWithItsOwnSizeAndStyleInsideAScope()
    {
        var manager = EnableAndApply();
        var key = Guid.NewGuid().ToString();
        manager.AddFont(key, 20, Font.GetOSInstalledFontNames()[0]);

        return DrawingWindow.RunOnce(() =>
        {
            manager.UseFont(key);
            _measuredWith.Clear();
            using (
                new ScopedMethodHook(
                    AccessTools.Method(typeof(Text), nameof(Text.CalcHeight)),
                    prefix: new HarmonyMethod(
                        typeof(CustomFontPatchesTests),
                        nameof(RecordMeasuringStyle)
                    )
                )
            )
            using (GUIScope.FontSize(60))
            using (GUIScope.FontStyle(FontStyle.Bold))
            {
                _ = Text.LineHeight;
                _ = Text.SpaceBetweenLines;
            }

            Expect.IsTrue(_measuredWith.Count > 0, "The font was measured");
            foreach (var (size, style) in _measuredWith)
            {
                Expect.AreEqual(20, size, "Size measured with");
                Expect.AreEqual(FontStyle.Normal, style, "Style measured with");
            }
        });
    }

    // Regression guard: the Fits cache is keyed on the name of the custom font, and used to serve
    // sizes measured with the font the name stood for earlier.
    [Test]
    [WarningsAllowed("is already registered; overwriting it")]
    public static IEnumerator FitsMeasuresAgainWhenTheFontOfAKeyIsReplaced()
    {
        var manager = EnableAndApply();
        var key = Guid.NewGuid().ToString();
        var fonts = Font.GetOSInstalledFontNames();
        const string text = "Will this fit? iiiiWWWW";
        const float width = 12345f;

        return DrawingWindow.RunOnce(() =>
        {
            manager.AddFont(key, 20, fonts[0]);
            manager.UseFont(key);
            _ = text.Fits(width, out var oldSize);

            // Both fonts have the same size, so that only the font itself differs.
            foreach (var font in fonts)
            {
                var otherKey = Guid.NewGuid().ToString();
                manager.AddFont(otherKey, 20, font);
                manager.UseFont(otherKey);
                var expected = Text.CalcSize(text);
                if (expected != oldSize)
                {
                    manager.AddFont(key, 20, font);
                    manager.UseFont(key);
                    _ = text.Fits(width, out var newSize);
                    Expect.AreEqual(expected, newSize);
                    return;
                }
            }

            Test.Skip("No installed font measures differently from the first one");
        });
    }
}
