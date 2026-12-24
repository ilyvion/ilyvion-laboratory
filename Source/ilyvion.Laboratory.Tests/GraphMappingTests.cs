// GraphMappingTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class GraphMappingTests
{
    [Test]
    public static void MappingPutsTheScaleInsideThePlot()
    {
        var mapping = new GraphMapping(100f, WidthUnit: 10f, HeightUnit: 5f, Bottom: -10f);

        Expect.AreEqual(100f, mapping.Y(-10f));
        Expect.AreEqual(50f, mapping.Y(0f));
        Expect.AreEqual(0f, mapping.Y(10f));
        Expect.AreEqual(new Vector2(3f, -10f), mapping.ToUnits(new(30f, 100f)));
    }
}
