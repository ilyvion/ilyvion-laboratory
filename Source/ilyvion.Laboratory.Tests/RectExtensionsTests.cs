// RectExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class RectExtensionsTests
{
    private static Rect Sample => new(10f, 20f, 100f, 50f);

    [Test]
    public static void TakeTopPartReturnsTheTopAndKeepsTheRest()
    {
        var rect = Sample;
        Expect.AreEqual(new Rect(10f, 20f, 100f, 15f), rect.TakeTopPart(15f));
        Expect.AreEqual(new Rect(10f, 35f, 100f, 35f), rect);
    }

    [Test]
    public static void TakeBottomPartReturnsTheBottomAndKeepsTheRest()
    {
        var rect = Sample;
        Expect.AreEqual(new Rect(10f, 55f, 100f, 15f), rect.TakeBottomPart(15f));
        Expect.AreEqual(new Rect(10f, 20f, 100f, 35f), rect);
    }

    [Test]
    public static void TakeLeftPartReturnsTheLeftAndKeepsTheRest()
    {
        var rect = Sample;
        Expect.AreEqual(new Rect(10f, 20f, 30f, 50f), rect.TakeLeftPart(30f));
        Expect.AreEqual(new Rect(40f, 20f, 70f, 50f), rect);
    }

    [Test]
    public static void TakeRightPartReturnsTheRightAndKeepsTheRest()
    {
        var rect = Sample;
        Expect.AreEqual(new Rect(80f, 20f, 30f, 50f), rect.TakeRightPart(30f));
        Expect.AreEqual(new Rect(10f, 20f, 70f, 50f), rect);
    }

    [Test]
    public static void TakingMoreThanIsLeftTakesEverything()
    {
        var top = Sample;
        Expect.AreEqual(Sample, top.TakeTopPart(500f));
        Expect.AreEqual(new Rect(10f, 70f, 100f, 0f), top);

        var bottom = Sample;
        Expect.AreEqual(Sample, bottom.TakeBottomPart(500f));
        Expect.AreEqual(new Rect(10f, 20f, 100f, 0f), bottom);

        var left = Sample;
        Expect.AreEqual(Sample, left.TakeLeftPart(500f));
        Expect.AreEqual(new Rect(110f, 20f, 0f, 50f), left);

        var right = Sample;
        Expect.AreEqual(Sample, right.TakeRightPart(500f));
        Expect.AreEqual(new Rect(10f, 20f, 0f, 50f), right);
    }

    [Test]
    public static void TakingANegativeAmountTakesNothing()
    {
        var rect = Sample;
        Expect.AreEqual(0f, rect.TakeTopPart(-5f).height);
        Expect.AreEqual(0f, rect.TakeBottomPart(-5f).height);
        Expect.AreEqual(0f, rect.TakeLeftPart(-5f).width);
        Expect.AreEqual(0f, rect.TakeRightPart(-5f).width);
        Expect.AreEqual(Sample, rect);
    }

    [Test]
    public static void AGridWithoutGapsFillsTheRectWithEqualCells()
    {
        var cells = Sample.DivideIntoGrid(columns: 4, rows: 2);

        Expect.AreEqual(2, cells.GetLength(0), "Rows");
        Expect.AreEqual(4, cells.GetLength(1), "Columns");
        Expect.AreEqual(new Rect(10f, 20f, 25f, 25f), cells[0, 0]);
        Expect.AreEqual(new Rect(85f, 20f, 25f, 25f), cells[0, 3]);
        Expect.AreEqual(new Rect(10f, 45f, 25f, 25f), cells[1, 0]);
        Expect.AreEqual(new Rect(85f, 45f, 25f, 25f), cells[1, 3]);
    }

    [Test]
    public static void TheGapsOfADividedRectAreOnlyBetweenTheCells()
    {
        var cells = Sample.DivideIntoGrid(columns: 3, rows: 2, columnGap: 5f, rowGap: 10f);

        Expect.AreEqual(new Rect(10f, 20f, 30f, 20f), cells[0, 0]);
        Expect.AreEqual(new Rect(45f, 20f, 30f, 20f), cells[0, 1]);
        Expect.AreEqual(new Rect(10f, 50f, 30f, 20f), cells[1, 0]);
        Expect.AreEqual(new Rect(80f, 50f, 30f, 20f), cells[1, 2]);
        Expect.AreEqual(Sample.xMax, cells[1, 2].xMax, "Right edge");
        Expect.AreEqual(Sample.yMax, cells[1, 2].yMax, "Bottom edge");
    }

    [Test]
    public static void CellsWithoutRoomBetweenTheGapsAreEmpty()
    {
        var cells = Sample.DivideIntoGrid(columns: 3, rows: 3, columnGap: 80f, rowGap: 40f);

        Expect.AreEqual(0f, cells[0, 0].width);
        Expect.AreEqual(0f, cells[0, 0].height);
    }

    [Test]
    public static void AGridNeedsAtLeastOneColumnAndRow()
    {
        _ = Expect.Throws<ArgumentOutOfRangeException>(() => Sample.DivideIntoGrid(0, 1));
        _ = Expect.Throws<ArgumentOutOfRangeException>(() => Sample.DivideIntoGrid(1, 0));
    }
}
