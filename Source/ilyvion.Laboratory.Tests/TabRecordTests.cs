// TabRecordTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;
using TabRecord = ilyvion.Laboratory.UI.TabRecord;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class TabRecordTests
{
    private sealed class PlainTab : Tab
    {
        public override void DoTabContents(Rect inRect) { }
    }

    private sealed class TitledTab(string title) : Tab
    {
        public override string Title => title;

        public override void DoTabContents(Rect inRect) { }
    }

    [Test]
    public static void ATabIsShownUnderItsTypeNameByDefault()
    {
        var tab = new PlainTab();

        Expect.AreEqual(nameof(PlainTab), tab.Title);
        Expect.IsTrue(tab.Show);
    }

    [Test]
    public static void ClickingARecordSelectsItsTab()
    {
        Tab[] current = [new TitledTab("First")];
        var second = new TitledTab("Second");
        var firstRecord = new TabRecord(current[0], () => ref current[0]);
        var secondRecord = new TabRecord(second, () => ref current[0]);

        Expect.AreEqual("First", firstRecord.label);
        Expect.AreEqual("Second", secondRecord.label);
        Expect.IsTrue(firstRecord.Selected);
        Expect.IsFalse(secondRecord.Selected);

        secondRecord.clickedAction();

        Expect.ReferencesAreEqual(second, current[0]);
        Expect.IsFalse(firstRecord.Selected);
        Expect.IsTrue(secondRecord.Selected);
    }

    [Test]
    public static void ARecordNeedsATab()
    {
        Tab[] current = [new PlainTab()];

        _ = Expect.Throws<ArgumentNullException>(
            () => _ = new TabRecord(null!, () => ref current[0]),
            "Null isn't a tab"
        );
    }
}
