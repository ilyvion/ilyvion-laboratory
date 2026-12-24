// TabViewTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class TabViewTests
{
    [Test]
    public static IEnumerator DrawsVisibleTabsAndOnlyTheSelectedContents()
    {
        var first = new TestTab("First");
        var hidden = new TestTab("Hidden") { Visible = false };
        var last = new TestTab("Last");
        Tab? current = last;

        yield return DrawOnce(rect => TabView.Draw(rect, [first, hidden, last], ref current));

        Expect.AreEqual("First,Last*", DrawnTabs());
        Expect.ReferencesAreEqual(last, current);
        Expect.AreEqual(0, first.Draws);
        Expect.AreEqual(0, hidden.Draws);
        Expect.AreEqual(1, last.Draws);
    }

    [Test]
    public static IEnumerator ContentsGetTheRectBelowTheTabRowStartingAtZero()
    {
        var tab = new TestTab("Only");
        Tab? current = null;

        yield return DrawOnce(_ =>
            TabView.Draw(new Rect(10f, 20f, 300f, 200f), [tab], ref current)
        );

        Expect.AreEqual(new Rect(0f, 0f, 300f, 200f - TabView.TabRowHeight), tab.LastRect);
    }

    [Test]
    public static IEnumerator SelectedTabThatBecomesHiddenFallsBackToTheFirstVisibleTab()
    {
        var hidden = new TestTab("Hidden") { Visible = false };
        var visible = new TestTab("Visible");
        var selected = new TestTab("Selected") { Visible = false };
        Tab? current = selected;

        yield return DrawOnce(rect => TabView.Draw(rect, [hidden, visible, selected], ref current));

        Expect.ReferencesAreEqual(visible, current);
        Expect.AreEqual("Visible*", DrawnTabs());
        Expect.AreEqual(1, visible.Draws);
        Expect.AreEqual(0, selected.Draws);
    }

    [Test]
    public static IEnumerator NothingIsDrawnWhenEveryTabIsHidden()
    {
        var tab = new TestTab("Hidden") { Visible = false };
        Tab? current = tab;

        yield return DrawOnce(rect => TabView.Draw(rect, [tab], ref current));

        Expect.IsNull(current);
        Expect.AreEqual("", DrawnTabs());
        Expect.AreEqual(0, tab.Draws);
    }

    [Test]
    public static IEnumerator ClickingATabSelectsItPastHiddenTabs()
    {
        var first = new TestTab("First");
        var hidden = new TestTab("Hidden") { Visible = false };
        var last = new TestTab("Last");
        Tab? current = first;

        // The unselected tab is the last one whose button is drawn.
        _clickButton = 1;
        yield return DrawOnce(rect => TabView.Draw(rect, [first, hidden, last], ref current));

        Expect.ReferencesAreEqual(last, current);
    }

    [Test]
    public static IEnumerator SelectionMadeByTheContentsIsKept()
    {
        var first = new TestTab("First");
        var last = new TestTab("Last");
        Tab? current = first;
        first.OnDraw = () => current = last;

        yield return DrawOnce(rect => TabView.Draw(rect, [first, last], ref current));

        Expect.ReferencesAreEqual(last, current);
        Expect.AreEqual("First,Last*", DrawnTabs());
    }

    [Test]
    public static IEnumerator TabsAreDrawnWhenTheContentsThrow()
    {
        var broken = new TestTab("Broken")
        {
            OnDraw = () => throw new InvalidOperationException("Broken tab"),
        };
        var working = new TestTab("Working");
        Tab? current = broken;
        InvalidOperationException? thrown = null;

        yield return DrawOnce(rect =>
        {
            try
            {
                TabView.Draw(rect, [broken, working], ref current);
            }
            catch (InvalidOperationException ex)
            {
                thrown = ex;
            }
        });

        Expect.IsNotNull(thrown);
        Expect.AreEqual("Broken*,Working", DrawnTabs());
    }

    [Test]
    public static IEnumerator VisibleTabsAreSpreadOverRowsWithTheContentsBelowTheLast()
    {
        var tabs = CreateTabs("A", "B", "C", "D", "E");
        Tab? current = tabs[2];

        yield return DrawOnce(_ =>
            TabView.Draw(new Rect(10f, 20f, 300f, 200f), tabs, ref current, maxTabsPerRow: 2)
        );

        Expect.AreEqual("A,B/C*,D/E", DrawnTabs());
        Expect.AreEqual(
            new Rect(0f, 0f, 300f, 200f - (3 * TabView.TabRowHeight)),
            tabs[2].LastRect
        );
    }

    [Test]
    public static IEnumerator HiddenTabsDoNotCountTowardsTheRows()
    {
        var tabs = CreateTabs("A", "B", "C", "D");
        tabs[0].Visible = false;
        tabs[2].Visible = false;
        Tab? current = tabs[1];

        yield return DrawOnce(_ =>
            TabView.Draw(new Rect(10f, 20f, 300f, 200f), tabs, ref current, maxTabsPerRow: 2)
        );

        Expect.AreEqual("B*,D", DrawnTabs());
        Expect.AreEqual(new Rect(0f, 0f, 300f, 200f - TabView.TabRowHeight), tabs[1].LastRect);
    }

    [Test]
    public static IEnumerator ClickingATabInAnyRowSelectsIt()
    {
        var tabs = CreateTabs("A", "B", "C", "D", "E");

        // Each row's buttons are drawn from right to left, except that the selected tab's is first.
        foreach (var (button, expected) in new[] { (1, 1), (2, 3), (3, 2), (4, 4) })
        {
            Tab? current = tabs[0];
            _clickButton = button;
            yield return DrawOnce(rect => TabView.Draw(rect, tabs, ref current, maxTabsPerRow: 2));

            Expect.ReferencesAreEqual(tabs[expected], current);
        }
    }

    [Test]
    public static IEnumerator SelectedTabHasItsOwnLabelColorInEveryRow()
    {
        var tabs = CreateTabs("A", "B", "C", "D", "E");

        foreach (var tab in tabs)
        {
            Tab? current = tab;
            yield return DrawOnce(rect => TabView.Draw(rect, tabs, ref current, maxTabsPerRow: 2));

            Expect.AreEqual(tabs.Count, _drawnTabs.Count);
            var selected = _drawnTabs.Single(drawn => drawn.Text == tab.Title + "*");
            Expect.AreEqual(
                1,
                _drawnTabs.Count(drawn => drawn.LabelColor == selected.LabelColor),
                $"Tabs with the label color of the selected tab {tab.Title}"
            );
        }
    }

    [Test]
    public static IEnumerator SingleRowKeepsTheDefaultLabelColor()
    {
        var tabs = CreateTabs("A", "B", "C");
        Tab? current = tabs[1];

        yield return DrawOnce(rect => TabView.Draw(rect, tabs, ref current, maxTabsPerRow: 3));

        Expect.AreEqual("A,B*,C", DrawnTabs());
        Expect.IsTrue(_drawnTabs.All(drawn => drawn.LabelColor == Color.white));
    }

    [Test]
    public static IEnumerator BackgroundIsOnlyDrawnBehindTheContentsWhenAskedFor()
    {
        var tabs = CreateTabs("A", "B");
        Tab? current = null;
        var inRect = new Rect(10f, 20f, 300f, 200f);

        yield return DrawOnce(_ => TabView.Draw(inRect, tabs, ref current));

        Expect.AreEqual(0, _menuSections.Count);

        yield return DrawOnce(_ => TabView.Draw(inRect, tabs, ref current, drawBackground: true));

        Expect.AreEqual(1, _menuSections.Count);
        Expect.AreEqual(
            new Rect(10f, 20f + TabView.TabRowHeight, 300f, 200f - TabView.TabRowHeight),
            _menuSections[0]
        );
    }

    [Test]
    public static void RowsAreEvenAndNeverHoldMoreThanTheMostAllowed()
    {
        Expect.AreEqual("", RowSizes(0, 5));
        Expect.AreEqual("5", RowSizes(5, 5));
        Expect.AreEqual("3,3", RowSizes(6, 5));
        Expect.AreEqual("5,5", RowSizes(10, 5));
        Expect.AreEqual("4,4,3", RowSizes(11, 5));
        Expect.AreEqual("4,4,3", RowSizes(11, 4));
        Expect.AreEqual("1,1", RowSizes(2, 1));
        Expect.AreEqual("11", RowSizes(11, int.MaxValue));

        static string RowSizes(int tabCount, int maxTabsPerRow)
        {
            return string.Join(",", TabView.GetRowSizes(tabCount, maxTabsPerRow));
        }
    }

    [Test]
    public static void FewerThanOneTabPerRowIsRejected()
    {
        Tab? current = null;
        ArgumentOutOfRangeException? thrown = null;
        try
        {
            TabView.Draw(default, [], ref current, maxTabsPerRow: 0);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            thrown = ex;
        }

        Expect.IsNotNull(thrown);
    }

    [Test]
    public static void SelectVisibleTabHandlesMissingAndUnknownTabs()
    {
        var first = new TestTab("First");
        var last = new TestTab("Last");

        Expect.ReferencesAreEqual<Tab>(first, TabView.SelectVisibleTab([first, last], null)!);
        Expect.ReferencesAreEqual<Tab>(
            first,
            TabView.SelectVisibleTab([first, last], new TestTab("Unknown"))!
        );
        Expect.ReferencesAreEqual<Tab>(last, TabView.SelectVisibleTab([first, last], last)!);
        Expect.IsNull(TabView.SelectVisibleTab([], last));
    }

    private static bool _recording;
    private static int _clickButton = -1;
    private static int _buttons;
    private static readonly List<(Vector2 Position, string Text, Color LabelColor)> _drawnTabs = [];
    private static readonly List<Rect> _menuSections = [];

    private static List<TestTab> CreateTabs(params string[] titles) =>
        [.. titles.Select(title => new TestTab(title))];

    /// <summary>
    /// The titles of the drawn tabs from left to right, with * after the selected one and / between
    /// rows.
    /// </summary>
    private static string DrawnTabs() =>
        string.Join(
            "/",
            _drawnTabs
                .GroupBy(tab => Mathf.RoundToInt(tab.Position.y))
                .OrderBy(row => row.Key)
                .Select(row =>
                    string.Join(",", row.OrderBy(tab => tab.Position.x).Select(tab => tab.Text))
                )
        );

    private static void RecordTab(Verse.TabRecord __instance, Rect rect)
    {
        if (_recording)
        {
            _drawnTabs.Add(
                (
                    GUIUtility.GUIToScreenPoint(rect.position),
                    __instance.label + (__instance.Selected ? "*" : ""),
                    __instance.labelColor ?? Color.white
                )
            );
        }
    }

    private static void RecordMenuSection(Rect rect)
    {
        if (_recording)
        {
            _menuSections.Add(rect);
        }
    }

    private static void ClickButton(ref bool __result)
    {
        if (_recording)
        {
            __result = _buttons++ == _clickButton;
        }
    }

    /// <summary>
    /// Runs <paramref name="draw"/> on a single repaint of a window, recording the tabs and menu
    /// sections it draws and clicking the tab button number <see cref="_clickButton"/>.
    /// </summary>
    private static IEnumerator DrawOnce(Action<Rect> draw)
    {
        _drawnTabs.Clear();
        _menuSections.Clear();
        _buttons = 0;
        var drawn = false;
        var window = new TabWindow(rect =>
        {
            if (drawn || Event.current.type != EventType.Repaint)
            {
                return;
            }

            drawn = true;
            _recording = true;
            try
            {
                draw(rect);
            }
            finally
            {
                _recording = false;
            }
        });
        using (
            new ScopedMethodHook(
                AccessTools.Method(typeof(Verse.TabRecord), nameof(Verse.TabRecord.Draw)),
                prefix: new HarmonyMethod(typeof(TabViewTests), nameof(RecordTab))
            )
        )
        using (
            new ScopedMethodHook(
                AccessTools.Method(typeof(Widgets), nameof(Widgets.ButtonInvisible)),
                postfix: new HarmonyMethod(typeof(TabViewTests), nameof(ClickButton))
            )
        )
        using (
            new ScopedMethodHook(
                AccessTools.Method(typeof(Widgets), nameof(Widgets.DrawMenuSection)),
                prefix: new HarmonyMethod(typeof(TabViewTests), nameof(RecordMenuSection))
            )
        )
        {
            Find.WindowStack.Add(window);
            try
            {
                for (var frame = 0; frame < 300 && !drawn; frame++)
                {
                    yield return null;
                }
            }
            finally
            {
                _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
                _clickButton = -1;
            }
        }

        Expect.IsTrue(drawn, "The tabs were drawn on repaint");
    }

    private sealed class TestTab(string title) : Tab
    {
        public bool Visible { get; set; } = true;
        public Action? OnDraw { get; set; }
        public int Draws { get; private set; }
        public Rect LastRect { get; private set; }

        public override string Title => title;
        public override bool Show => Visible;

        public override void DoTabContents(Rect inRect)
        {
            Draws++;
            LastRect = inRect;
            OnDraw?.Invoke();
        }
    }

    private sealed class TabWindow(Action<Rect> draw) : Window
    {
        public override void DoWindowContents(Rect inRect) => draw(inRect);
    }
}
