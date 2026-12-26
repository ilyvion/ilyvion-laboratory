// TextCacheTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class TextCacheTests
{
    private const float Width = 120f;

    private static int _measured;

    private static void CountMeasurement() => _measured++;

    // The cache outlives the test, so a fixed text could already be in it.
    private static string NewText() => $"Some words that need several lines {Guid.NewGuid()}";

    /// <summary>
    /// Counts how often the game measures text with <paramref name="method"/> during
    /// <paramref name="action"/>.
    /// </summary>
    private static int CountMeasurements(string method, Action action)
    {
        _measured = 0;
        using (
            new ScopedMethodHook(
                AccessTools.Method(typeof(Text), method),
                prefix: new HarmonyMethod(typeof(TextCacheTests), nameof(CountMeasurement))
            )
        )
        {
            action();
        }
        return _measured;
    }

    [Test]
    public static IEnumerator SizeIsTheGamesSizeAndIsMeasuredOnce() =>
        DrawingWindow.RunOnce(() =>
        {
            var text = NewText();
            var expected = Text.CalcSize(text);

            var count = CountMeasurements(
                nameof(Text.CalcSize),
                () =>
                {
                    Expect.AreEqual(expected, TextCache.Size(text));
                    Expect.AreEqual(expected, TextCache.Size(text));
                }
            );

            Expect.AreEqual(1, count);
        });

    [Test]
    public static IEnumerator HeightIsTheGamesHeightAndIsMeasuredOnce() =>
        DrawingWindow.RunOnce(() =>
        {
            var text = NewText();
            var expected = Text.CalcHeight(text, Width);

            var count = CountMeasurements(
                nameof(Text.CalcHeight),
                () =>
                {
                    Expect.AreEqual(expected, TextCache.Height(text, Width));
                    Expect.AreEqual(expected, TextCache.Height(text, Width));
                }
            );

            Expect.AreEqual(1, count);
        });

    [Test]
    public static IEnumerator HeightIsMeasuredForEachWidth() =>
        DrawingWindow.RunOnce(() =>
        {
            var text = NewText();

            var narrow = TextCache.Height(text, Width);
            var wide = TextCache.Height(text, 9999f);

            Expect.GreaterThan(narrow, wide);
        });

    [Test]
    public static IEnumerator HeightIsMeasuredWithAndWithoutWordWrap() =>
        DrawingWindow.RunOnce(() =>
        {
            var text = NewText();
            float wrapped;
            float unwrapped;

            using (GUIScope.WordWrap(true))
            {
                wrapped = TextCache.Height(text, Width);
            }
            using (GUIScope.WordWrap(false))
            {
                unwrapped = TextCache.Height(text, Width);
            }

            Expect.GreaterThan(wrapped, unwrapped);
        });

    [Test]
    public static IEnumerator TextIsMeasuredForEachFontSizeAndStyle() =>
        DrawingWindow.RunOnce(() =>
        {
            var text = NewText();
            static void MeasureInEachFont(Action measure)
            {
                using (GUIScope.Font(GameFont.Small))
                {
                    measure();
                    using (GUIScope.FontSize(40))
                    {
                        measure();
                    }
                    using (GUIScope.FontStyle(FontStyle.Italic))
                    {
                        measure();
                    }
                }
                using (GUIScope.Font(GameFont.Medium))
                {
                    measure();
                }
            }

            var sizes = CountMeasurements(
                nameof(Text.CalcSize),
                () => MeasureInEachFont(() => _ = TextCache.Size(text))
            );
            var heights = CountMeasurements(
                nameof(Text.CalcHeight),
                () => MeasureInEachFont(() => _ = TextCache.Height(text, Width))
            );

            Expect.AreEqual(4, sizes);
            Expect.AreEqual(4, heights);
        });

    [Test]
    public static IEnumerator TextIsMeasuredForEachUIScale() =>
        DrawingWindow.RunOnce(() =>
        {
            var text = NewText();
            var original = Prefs.UIScale;
            try
            {
                Prefs.UIScale = 1f;
                _ = TextCache.Size(text);
                _ = TextCache.Height(text, Width);

                Prefs.UIScale = 1.5f;
                Expect.AreEqual(
                    1,
                    CountMeasurements(nameof(Text.CalcSize), () => _ = TextCache.Size(text))
                );
                Expect.AreEqual(
                    1,
                    CountMeasurements(
                        nameof(Text.CalcHeight),
                        () => _ = TextCache.Height(text, Width)
                    )
                );
            }
            finally
            {
                Prefs.UIScale = original;
            }
        });

    [Test]
    public static IEnumerator TextIsMeasuredAgainAfterClearing() =>
        DrawingWindow.RunOnce(() =>
        {
            var text = NewText();
            _ = TextCache.Size(text);
            _ = TextCache.Height(text, Width);

            TextCache.Clear();

            Expect.AreEqual(
                1,
                CountMeasurements(nameof(Text.CalcSize), () => _ = TextCache.Size(text))
            );
            Expect.AreEqual(
                1,
                CountMeasurements(nameof(Text.CalcHeight), () => _ = TextCache.Height(text, Width))
            );
        });
}
