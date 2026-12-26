// GUIScopeTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class GUIScopeTests
{
    // Regression guard for commit 551ad5e: FontSizeScope used to be constructed before
    // FontScope switched Text.Font, so it captured and later restored the font size on the
    // wrong GameFont's shared style, permanently corrupting it.
    [Test]
    public static void MultipleDoesNotCorruptFontStyleWhenCombiningFontSizeAndGameFontChange()
    {
        var originalFont = Text.Font;
        try
        {
            Text.Font = GameFont.Small;
            var originalSmallSize = Text.CurFontStyle.fontSize;

            Text.Font = GameFont.Medium;
            var originalMediumSize = Text.CurFontStyle.fontSize;

            Text.Font = GameFont.Small;

            using (GUIScope.Multiple(fontSize: originalMediumSize + 7, gameFont: GameFont.Medium))
            {
                Expect.AreEqual(GameFont.Medium, Text.Font);
                Expect.AreEqual(originalMediumSize + 7, Text.CurFontStyle.fontSize);
            }

            Expect.AreEqual(GameFont.Small, Text.Font);
            Expect.AreEqual(originalSmallSize, Text.CurFontStyle.fontSize);

            Text.Font = GameFont.Medium;
            Expect.AreEqual(originalMediumSize, Text.CurFontStyle.fontSize);
        }
        finally
        {
            Text.Font = originalFont;
        }
    }

    [Test]
    public static void DisposingAMultipleScopeAgainLeavesTheCurrentStateAlone()
    {
        var originalColor = GUI.color;
        try
        {
            var scope = GUIScope.Multiple(color: Color.red);
            scope.Dispose();
            GUI.color = Color.green;

            scope.Dispose();

            Expect.AreEqual(Color.green, GUI.color);
        }
        finally
        {
            GUI.color = originalColor;
        }
    }

    [Test]
    public static void MultipleSetsTheFontStyleOfTheNewFontAndRestoresIt()
    {
        var originalFont = Text.Font;
        try
        {
            Text.Font = GameFont.Medium;
            var originalMediumStyle = Text.CurFontStyle.fontStyle;
            Text.Font = GameFont.Small;
            var originalSmallStyle = Text.CurFontStyle.fontStyle;

            using (GUIScope.Multiple(gameFont: GameFont.Medium, fontStyle: FontStyle.BoldAndItalic))
            {
                Expect.AreEqual(GameFont.Medium, Text.Font);
                Expect.AreEqual(FontStyle.BoldAndItalic, Text.CurFontStyle.fontStyle);
            }

            Expect.AreEqual(GameFont.Small, Text.Font);
            Expect.AreEqual(originalSmallStyle, Text.CurFontStyle.fontStyle);

            Text.Font = GameFont.Medium;
            Expect.AreEqual(originalMediumStyle, Text.CurFontStyle.fontStyle);
        }
        finally
        {
            Text.Font = originalFont;
        }
    }

    private static Type ReturnTypeOf<T>(Func<T> _) => typeof(T);

    // A using boxes the scope if the call it has is compiled to a factory that returns IDisposable.
    [Test]
    public static void OrdinaryCallsUseTheFactoriesThatReturnStructs()
    {
        Expect.AreEqual(
            typeof(GUIScope.WidgetGroupScope),
            ReturnTypeOf(() => GUIScope.WidgetGroup(new Rect(0f, 0f, 1f, 1f)))
        );
        Expect.AreEqual(
            typeof(GUIScope.TextAnchorScope),
            ReturnTypeOf(() => GUIScope.TextAnchor(TextAnchor.MiddleCenter))
        );
        Expect.AreEqual(
            typeof(GUIScope.WordWrapScope),
            ReturnTypeOf(() => GUIScope.WordWrap(true))
        );
        Expect.AreEqual(typeof(GUIScope.ColorScope), ReturnTypeOf(() => GUIScope.Color(Color.red)));
        Expect.AreEqual(
            typeof(GUIScope.FontScope),
            ReturnTypeOf(() => GUIScope.Font(GameFont.Tiny))
        );
        Expect.AreEqual(typeof(GUIScope.FontSizeScope), ReturnTypeOf(() => GUIScope.FontSize(9)));
        Expect.AreEqual(
            typeof(GUIScope.FontStyleScope),
            ReturnTypeOf(() => GUIScope.FontStyle(FontStyle.Bold))
        );
        Expect.AreEqual(
            typeof(GUIScope.CustomFontScope),
            ReturnTypeOf(() => GUIScope.CustomFont("key"))
        );
        Expect.AreEqual(
            typeof(GUIScope.MultiScope),
            ReturnTypeOf(() => GUIScope.Multiple(color: Color.red))
        );
        Expect.AreEqual(
            typeof(GUIScope.MultiScope),
            ReturnTypeOf(() => GUIScope.Multiple(null, null, null, null, null))
        );
    }

    // Mods compiled against earlier versions call these signatures.
    [Test]
    public static void FactoriesThatReturnIDisposableStillExist()
    {
        var expected = new Dictionary<string, Type[]>
        {
            [nameof(GUIScope.WidgetGroup)] = [typeof(Rect).MakeByRefType()],
            [nameof(GUIScope.TextAnchor)] = [typeof(TextAnchor)],
            [nameof(GUIScope.WordWrap)] = [typeof(bool)],
            [nameof(GUIScope.Color)] = [typeof(Color)],
            [nameof(GUIScope.Font)] = [typeof(GameFont)],
            [nameof(GUIScope.FontSize)] = [typeof(int)],
            [nameof(GUIScope.FontStyle)] = [typeof(FontStyle)],
            [nameof(GUIScope.CustomFont)] = [typeof(string)],
            [nameof(GUIScope.Multiple)] =
            [
                typeof(int?),
                typeof(GameFont?),
                typeof(Color?),
                typeof(bool?),
                typeof(TextAnchor?),
            ],
        };

        foreach (var (name, parameterTypes) in expected)
        {
            var method = typeof(GUIScope).GetMethod(name, parameterTypes);
            Expect.AreEqual(typeof(IDisposable), method?.ReturnType, name);
        }
    }

    [Test]
    public static void FactoryThatReturnsIDisposableStillSetsAndRestoresTheColor()
    {
        var originalColor = GUI.color;
        try
        {
            GUI.color = Color.green;
            var method = typeof(GUIScope).GetMethod(nameof(GUIScope.Color), [typeof(Color)]);

            using (method?.Invoke(null, [Color.red]) as IDisposable)
            {
                Expect.AreEqual(Color.red, GUI.color);
            }

            Expect.AreEqual(Color.green, GUI.color);
        }
        finally
        {
            GUI.color = originalColor;
        }
    }

    [Test]
    public static void DisposingADefaultScopeDoesNothing()
    {
        var originalColor = GUI.color;
        try
        {
            GUI.color = Color.green;

            default(GUIScope.ColorScope).Dispose();
            default(GUIScope.MultiScope).Dispose();

            Expect.AreEqual(Color.green, GUI.color);
        }
        finally
        {
            GUI.color = originalColor;
        }
    }

    [Test]
    public static IEnumerator EnabledSetsAndRestoresWhetherControlsAreEnabled() =>
        DrawingWindow.RunOnce(() =>
        {
            var original = GUI.enabled;
            try
            {
                GUI.enabled = true;
                using (GUIScope.Enabled(false))
                {
                    Expect.IsFalse(GUI.enabled);
                    using (GUIScope.Enabled(true))
                    {
                        Expect.IsTrue(GUI.enabled);
                    }
                    Expect.IsFalse(GUI.enabled);
                }
                Expect.IsTrue(GUI.enabled);
            }
            finally
            {
                GUI.enabled = original;
            }
        });

    [Test]
    public static IEnumerator EnabledIsRestoredAfterAnException() =>
        DrawingWindow.RunOnce(() =>
        {
            var original = GUI.enabled;
            _ = Expect.Throws<InvalidOperationException>(() =>
            {
                using var _ = GUIScope.Enabled(!original);
                throw new InvalidOperationException();
            });
            Expect.AreEqual(original, GUI.enabled);
        });

    [Test]
    public static IEnumerator MatrixSetsAndRestoresTheMatrix() =>
        DrawingWindow.RunOnce(() =>
        {
            var original = GUI.matrix;
            var changed = original * Matrix4x4.Scale(new Vector3(2f, 2f, 1f));

            using (GUIScope.Matrix(changed))
            {
                Expect.AreEqual(changed, GUI.matrix);
            }

            Expect.AreEqual(original, GUI.matrix);
        });

    // Regression guard for commit 551ad5e: ScrollViewScope.Dispose() used to call
    // Widgets.EndScrollView() unconditionally, so disposing the same scope more than once
    // ended the scroll view group multiple times. TryMarkDisposed is the extracted guard that
    // decides whether a given Dispose() call is the one that should end the scroll view.
    [Test]
    public static void TryMarkDisposedOnlyReportsTrueOnce()
    {
        var status = new ScrollViewStatus();

        Expect.IsTrue(ScrollViewScope.TryMarkDisposed(status));
        Expect.IsTrue(status.Disposed);

        Expect.IsFalse(ScrollViewScope.TryMarkDisposed(status));
        Expect.IsTrue(status.Disposed);
    }

    // Regression guard for commit 551ad5e: without resetting ScrollViewStatus.Disposed for a
    // new scope, reusing the same status object across scroll view calls (the normal usage
    // pattern for a persistent scroll view) left Disposed permanently true once the first scope
    // was disposed, so a later scope's own Dispose() would skip EndScrollView() entirely.
    [Test]
    public static void ResetForNewScopeAllowsDisposalToReportTrueAgain()
    {
        var status = new ScrollViewStatus();
        _ = ScrollViewScope.TryMarkDisposed(status);
        Expect.IsTrue(status.Disposed);

        ScrollViewScope.ResetForNewScope(status);
        Expect.IsFalse(status.Disposed);

        Expect.IsTrue(ScrollViewScope.TryMarkDisposed(status));
        Expect.IsTrue(status.Disposed);
    }

    // ScrollViewScope.IsOutsideViewport (behind CanCull): a 100-pixel viewport scrolled to
    // y = 100 shows y in [100, 200].

    private static bool Culled(float entryY, float entryHeight) =>
        ScrollViewScope.IsOutsideViewport(100f, 100f, entryHeight, entryY);

    [Test]
    public static void EntryInsideTheViewportIsNotCulled() => Expect.IsFalse(Culled(120f, 20f));

    [Test]
    public static void EntryWhoseBottomTouchesTheTopEdgeIsNotCulled()
    {
        Expect.IsFalse(Culled(80f, 20f));
        Expect.IsTrue(Culled(79f, 20f));
    }

    [Test]
    public static void EntryStartingAtTheBottomEdgeIsNotCulled()
    {
        Expect.IsFalse(Culled(200f, 20f));
        Expect.IsTrue(Culled(201f, 20f));
    }

    [Test]
    public static void ZeroHeightEntryFollowsTheSameEdges()
    {
        Expect.IsFalse(Culled(100f, 0f));
        Expect.IsFalse(Culled(200f, 0f));
        Expect.IsTrue(Culled(99f, 0f));
        Expect.IsTrue(Culled(201f, 0f));
    }

    [Test]
    public static void EntryTallerThanTheViewportIsNotCulled() => Expect.IsFalse(Culled(50f, 300f));

    [Test]
    public static void VisibleRowsAreThoseThatAreNotCulled()
    {
        const int Count = 20;
        foreach (var rowHeight in new[] { 7f, 20f, 25f, 300f })
        {
            foreach (var scrollY in new[] { -500f, -30f, 0f, 1f, 50f, 100f, 110f, 350f, 9000f })
            {
                var (first, end) = ScrollViewScope.RowsInViewport(scrollY, 100f, Count, rowHeight);

                var message = $"Rows of {rowHeight} scrolled to {scrollY}";
                Expect.IsTrue(first >= 0 && first <= end && end <= Count, message);
                for (var i = 0; i < Count; i++)
                {
                    Expect.AreEqual(
                        !ScrollViewScope.IsOutsideViewport(scrollY, 100f, rowHeight, i * rowHeight),
                        i >= first && i < end,
                        $"{message}, row {i}"
                    );
                }
            }
        }
    }

    [Test]
    public static void AnEmptyListHasNoVisibleRows() =>
        Expect.AreEqual((0, 0), ScrollViewScope.RowsInViewport(0f, 100f, 0, 20f));

    [Test]
    public static void VisibleRowsNeedAPositiveRowHeight() =>
        Expect.Throws<ArgumentOutOfRangeException>(() =>
            ScrollViewScope.RowsInViewport(0f, 100f, 5, 0f)
        );

    [Test]
    public static IEnumerator VisibleRangeUsesTheScrollPositionAndTheStartOfTheList() =>
        DrawingWindow.RunOnce(() =>
        {
            var status = new ScrollViewStatus { Height = 10000f };
            status.Position.y = 1010f;
            using var scrollView = GUIScope.ScrollView(new Rect(0f, 0f, 100f, 95f), status);

            scrollView.VisibleRange(400, 20f, out var first, out var end);
            Expect.AreEqual((50, 56), (first, end));

            scrollView.VisibleRange(400, 20f, out first, out end, listY: 200f);
            Expect.AreEqual((40, 46), (first, end));

            scrollView.Height = 10000f;
        });
}
