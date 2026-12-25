// ColorExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class ColorExtensionsTests
{
    [Test]
    public static void MutedHalvesSaturationAndValueByDefault() =>
        ExpectRgb(0.5f, 0.25f, 0.25f, Color.red.Muted());

    [Test]
    public static void MutedDividesSaturationAndValueByTheFactor() =>
        ExpectRgb(0.1875f, 0.25f, 0.1875f, Color.green.Muted(4f));

    [Test]
    public static void MutedWithAFactorOfOneKeepsTheColor() =>
        ExpectRgb(0.2f, 0.4f, 0.8f, new Color(0.2f, 0.4f, 0.8f).Muted(1f));

    [Test]
    public static void MutedKeepsTheAlpha()
    {
        var muted = new Color(1f, 0f, 0f, 0.4f).Muted();

        ExpectRgb(0.5f, 0.25f, 0.25f, muted);
        Expect.AreApproximatelyEqual(0.4f, muted.a);
    }

    private static void ExpectRgb(float r, float g, float b, Color actual)
    {
        Expect.AreApproximatelyEqual(r, actual.r);
        Expect.AreApproximatelyEqual(g, actual.g);
        Expect.AreApproximatelyEqual(b, actual.b);
    }
}
