// WidgetRowExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class WidgetRowExtensionsTests
{
    private enum Sample
    {
        First,
        Second,
    }

    private enum Single
    {
        Only,
    }

    private static bool _click;
    private static string? _label;
    private static string? _tooltip;
    private static float? _fixedWidth;

    // Skips the drawing, which only works while the game draws its UI.
    private static bool PretendToDrawButton(
        string label,
        string? tooltip,
        float? fixedWidth,
        ref bool __result
    )
    {
        (_label, _tooltip, _fixedWidth) = (label, tooltip, fixedWidth);
        __result = _click;
        return false;
    }

    private static bool Draw<TEnum>(ref TEnum value, bool click)
        where TEnum : struct, Enum
    {
        _click = click;
        using var button = new ScopedMethodHook(
            AccessTools.Method(typeof(WidgetRow), nameof(WidgetRow.ButtonText)),
            prefix: new HarmonyMethod(typeof(WidgetRowExtensionsTests), nameof(PretendToDrawButton))
        );
        return new WidgetRow(0f, 0f).ButtonCycleEnum(
            ref value,
            v => $"Label of {v}",
            "Tooltip",
            120f
        );
    }

    [Test]
    public static void ClickingTheButtonGoesThroughTheValues()
    {
        var value = Sample.First;

        Expect.IsTrue(Draw(ref value, click: true));
        Expect.AreEqual(Sample.Second, value);

        Expect.IsTrue(Draw(ref value, click: true));
        Expect.AreEqual(Sample.First, value);
    }

    [Test]
    public static void WithoutAClickTheButtonShowsTheValueAndKeepsIt()
    {
        var value = Sample.Second;

        Expect.IsFalse(Draw(ref value, click: false));

        Expect.AreEqual(Sample.Second, value);
        Expect.AreEqual("Label of Second", _label);
        Expect.AreEqual("Tooltip", _tooltip);
        Expect.AreEqual(120f, _fixedWidth);
    }

    [Test]
    public static void ClickingIsNoChangeWhenThereIsOnlyOneValue()
    {
        var value = Single.Only;

        Expect.IsFalse(Draw(ref value, click: true));
        Expect.AreEqual(Single.Only, value);
    }
}
