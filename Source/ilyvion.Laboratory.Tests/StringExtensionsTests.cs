// StringExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.Extensions;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class StringExtensionsTests
{
    // Regression guard: the Fits cache used to be keyed only on (text, width),
    // ignoring Text.Font, so a size measured under one GameFont was served back for every
    // other GameFont as long as the text/width matched.
    [Test]
    public static void FitsDoesNotReuseCachedSizeAcrossDifferentFonts()
    {
        var originalFont = Text.Font;
        try
        {
            // Use a text/width pair unlikely to collide with cache entries from other tests.
            const string text =
                "StringExtensionsTests.FitsDoesNotReuseCachedSizeAcrossDifferentFonts";
            const float width = 12345f;

            Text.Font = GameFont.Tiny;
            _ = text.Fits(width, out var tinySize);

            Text.Font = GameFont.Medium;
            _ = text.Fits(width, out var mediumSize);

            Expect.AreNotEqual(mediumSize.x, tinySize.x);
        }
        finally
        {
            Text.Font = originalFont;
        }
    }

    // Regression guard: the scopes change the size and style of the current font without changing
    // Text.Font, and the Fits cache used to serve a size measured outside them inside them, and
    // the other way around.
    [Test]
    public static void FitsMeasuresAgainInsideAFontSizeScope()
    {
        const string text = "StringExtensionsTests.FitsMeasuresAgainInsideAFontSizeScope";
        const float width = 12345f;

        _ = text.Fits(width, out var normalSize);
        Vector2 scopedSize;
        using (GUIScope.FontSize(40))
        {
            _ = text.Fits(width, out scopedSize);
        }
        _ = text.Fits(width, out var sizeAfterwards);

        Expect.GreaterThan(scopedSize.x, normalSize.x);
        Expect.AreEqual(normalSize.x, sizeAfterwards.x);
    }

    private static readonly List<FontStyle> _measuredWith = [];

    private static void RecordMeasuringStyle() => _measuredWith.Add(Text.CurFontStyle.fontStyle);

    // Bold text is as wide as normal text on RimWorld 1.6, so the style itself is checked.
    [Test]
    public static void SizeMeasuredInsideAFontStyleScopeIsNotUsedOutsideIt()
    {
        // The Fits cache outlives the test, so a fixed text could already be in it.
        var text = Guid.NewGuid().ToString();
        const float width = 12345f;

        _measuredWith.Clear();
        using (
            new ScopedMethodHook(
                AccessTools.Method(typeof(Text), nameof(Text.CalcSize)),
                prefix: new HarmonyMethod(
                    typeof(StringExtensionsTests),
                    nameof(RecordMeasuringStyle)
                )
            )
        )
        {
            using (GUIScope.FontStyle(FontStyle.Bold))
            {
                _ = text.Fits(width, out _);
            }
            using (GUIScope.FontStyle(FontStyle.Normal))
            {
                _ = text.Fits(width, out _);
            }
        }

        Expect.AreEqual("Bold, Normal", string.Join(", ", _measuredWith));
    }
}
