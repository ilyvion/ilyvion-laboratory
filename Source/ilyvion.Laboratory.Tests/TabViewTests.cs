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
    private static readonly List<(float X, string Text)> _drawnTabs = [];

    /// <summary>The titles of the drawn tabs from left to right, with * after the selected one.</summary>
    private static string DrawnTabs() =>
        string.Join(",", _drawnTabs.OrderBy(tab => tab.X).Select(tab => tab.Text));

    private static void RecordTab(Verse.TabRecord __instance, Rect rect)
    {
        if (_recording)
        {
            _drawnTabs.Add((rect.x, __instance.label + (__instance.Selected ? "*" : "")));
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
    /// Runs <paramref name="draw"/> on a single repaint of a window, recording the tabs it draws and
    /// clicking the tab button number <see cref="_clickButton"/>.
    /// </summary>
    private static IEnumerator DrawOnce(Action<Rect> draw)
    {
        _drawnTabs.Clear();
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
