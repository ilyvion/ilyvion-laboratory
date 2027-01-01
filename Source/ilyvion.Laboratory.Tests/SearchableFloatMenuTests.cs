// SearchableFloatMenuTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class SearchableFloatMenuTests
{
    private static string? _typedText;
    private static Vector2 _mouse;
    private static bool _isEnterUsed;
    private static float? _fieldOpacity;
    private static bool _isFieldDrawnFocused;

    private readonly List<IDisposable> hooks = [];

    [SetUp]
    public void SetUp()
    {
        _typedText = null;
        _mouse = new Vector2(5000f, 5000f);
        _isEnterUsed = false;
        _fieldOpacity = null;
        Hook(
            AccessTools
                .GetDeclaredMethods(typeof(Widgets))
                .Single(method =>
                    method.Name == nameof(Widgets.TextField)
                    && method.GetParameters().Any(p => p.ParameterType == typeof(int))
                ),
            postfix: nameof(TypeText)
        );
        Hook(
            AccessTools.PropertyGetter(
                typeof(Verse.UI),
                nameof(Verse.UI.MousePositionOnUIInverted)
            )!,
            postfix: nameof(MoveMouse)
        );
        // Closes a menu when the real mouse is far away from it.
        Hook(
            AccessTools.Method(typeof(FloatMenu), "UpdateBaseColor")!,
            prefix: nameof(DoNotVanishByItself)
        );
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var menu in Find.WindowStack.Windows.OfType<FloatMenu>().ToList())
        {
            _ = Find.WindowStack.TryRemove(menu, doCloseSound: false);
        }
        foreach (var hook in hooks)
        {
            hook.Dispose();
        }
        hooks.Clear();
    }

    [Test]
    public static IEnumerator TypingLeavesTheMatchingOptionsAndClearingRestoresThem()
    {
        var menu = Open(Option("Apple"), Option("Banana"), Option("Pineapple"));
        yield return WaitForRepaint();
        Expect.AreEqual("Apple,Banana,Pineapple", Shown(menu));

        yield return Type("APPLE");
        Expect.AreEqual("Apple,Pineapple", Shown(menu));
        Expect.IsFalse(menu.Search.noResultsMatched);

        yield return Type("");
        Expect.AreEqual("Apple,Banana,Pineapple", Shown(menu));
    }

    [Test]
    public static IEnumerator OptionsKeepTheOrderOfTheirPriorities()
    {
        var menu = Open(
            new FloatMenuOption("Last one", () => { }, MenuOptionPriority.Low),
            new FloatMenuOption("First one", () => { }, MenuOptionPriority.High)
        );
        yield return WaitForRepaint();
        Expect.AreEqual("First one,Last one", Shown(menu));

        yield return Type("one");
        Expect.AreEqual("First one,Last one", Shown(menu));
    }

    [Test]
    public static IEnumerator SearchWithoutResultsKeepsTheMenuOpen()
    {
        var menu = Open(Option("Apple"));

        yield return Type("nothing");

        Expect.IsTrue(menu.IsOpen);
        Expect.AreEqual("", Shown(menu));
        Expect.IsTrue(menu.Search.noResultsMatched);
    }

    [Test]
    public static IEnumerator MenuShrinksToTheMatchesWithoutMovingItsSearchField()
    {
        var menu = Open([
            .. Enumerable.Range(1, 50).Select(i => Option($"Option {i}")),
            Option("Lonely"),
        ]);
        yield return WaitForRepaint();
        var full = menu.windowRect;
        var fieldWidth = menu.options[0].RequiredWidth;

        yield return Type("Lonely");
        Expect.AreEqual(full.position, menu.windowRect.position);
        Expect.AreEqual(fieldWidth, menu.windowRect.width);
        Expect.AreEqual(
            Mathf.Round(menu.options.Sum(option => option.RequiredHeight - 1f) + 1f),
            menu.windowRect.height
        );
        Expect.IsTrue(menu.windowRect.height < full.height);

        yield return Type("");
        Expect.AreEqual(full, menu.windowRect);
    }

    [Test]
    public static IEnumerator TinyTextGrowsWhenTheSearchLeavesFewOptions()
    {
        var menu = Open([
            .. Enumerable.Range(1, 60).Select(i => Option($"Option {i}")),
            Option("Lonely option with a long text"),
        ]);
        yield return WaitForRepaint();
        var full = menu.windowRect;
        var fullFieldWidth = menu.options[0].RequiredWidth;
        ExpectSizeMode(FloatMenuSizeMode.Tiny, menu);

        yield return Type("Lonely");
        ExpectSizeMode(FloatMenuSizeMode.Normal, menu);
        // The search field is as wide as the options below it.
        Expect.AreEqual(menu.windowRect.width, menu.options[0].RequiredWidth);
        Expect.IsTrue(menu.options[0].RequiredWidth >= Mathf.Floor(menu.options[1].RequiredWidth));
        Expect.AreEqual(
            Mathf.Round(menu.options.Sum(option => option.RequiredHeight - 1f) + 1f),
            menu.windowRect.height
        );

        yield return Type("");
        ExpectSizeMode(FloatMenuSizeMode.Tiny, menu);
        Expect.AreEqual(fullFieldWidth, menu.options[0].RequiredWidth);
        Expect.AreEqual(full, menu.windowRect);
    }

    [Test]
    public static IEnumerator SearchFieldDoesNotCountAsAnOptionForTheTextSize()
    {
        // The most options that the game shows with text of the normal size.
        var menu = Open([.. Enumerable.Range(1, 60).Select(i => Option($"Option {i}"))]);
        yield return WaitForRepaint();
        ExpectSizeMode(FloatMenuSizeMode.Normal, menu);

        yield return Type("Option");
        Expect.AreEqual(61, menu.options.Count);
        ExpectSizeMode(FloatMenuSizeMode.Normal, menu);

        yield return Type("");
        ExpectSizeMode(FloatMenuSizeMode.Normal, menu);
    }

    [Test]
    public static IEnumerator MenuThatGrowsWithItsTextStaysOnTheScreenAndMovesBackAfterwards()
    {
        var menu = Open([
            .. Enumerable.Range(1, 60).Select(i => Option($"Option number {i}")),
            Option("Lonely"),
        ]);
        menu.windowRect.x = Verse.UI.screenWidth - menu.windowRect.width;
        yield return WaitForRepaint();
        var full = menu.windowRect;

        yield return Type("Option");
        Expect.IsTrue(menu.windowRect.width > full.width, "The menu got wider");
        Expect.IsTrue(menu.windowRect.xMax <= Verse.UI.screenWidth, "The menu is on the screen");

        yield return Type("");
        Expect.AreEqual(full, menu.windowRect);
    }

    [Test]
    public static IEnumerator SubmenuStaysWhenAnOptionInsideItMatches()
    {
        var inner = new FloatSubMenu("Inner", [Option("Treasure")]);
        var outer = new FloatSubMenu("Outer", [inner]);
        var menu = Open(outer, new FloatSubMenu("Other", [Option("Stone")]), Option("Plain"));

        yield return Type("treasure");
        Expect.AreEqual("Outer", Shown(menu));

        yield return Type("other");
        Expect.AreEqual("Other", Shown(menu));
    }

    [Test]
    public static IEnumerator TypingClosesAnOpenSubmenu()
    {
        var subMenu = new FloatSubMenu("Sub", [Option("Treasure")]);
        var menu = Open(subMenu, Option("Plain"));
        menu.vanishIfMouseDistant = true;
        _mouse =
            menu.windowRect.position
            + new Vector2(20f, menu.options[0].RequiredHeight + (subMenu.RequiredHeight / 2f));
        yield return WaitForRepaint();
        Expect.IsTrue(subMenu.IsSubMenuOpen);

        // The mouse stays near, since an open submenu closes all of the menus when it is far away.
        yield return Type("Plain");
        Expect.IsFalse(subMenu.IsSubMenuOpen);
        Expect.IsTrue(menu.IsOpen);

        _mouse = new Vector2(5000f, 5000f);
        yield return Type("");
        Expect.IsTrue(menu.vanishIfMouseDistant);
    }

    [Test]
    public static IEnumerator MenuDoesNotVanishWhileSearching()
    {
        var menu = Open(Option("Apple"), Option("Banana"));
        menu.vanishIfMouseDistant = true;

        yield return Type("a");
        Expect.IsFalse(menu.vanishIfMouseDistant);
        yield return Type("ap");
        Expect.IsFalse(menu.vanishIfMouseDistant);

        yield return Type("");
        Expect.IsTrue(menu.vanishIfMouseDistant);
    }

    [Test]
    public static IEnumerator SearchFieldHasTheFocusWhenTheMenuOpens()
    {
        var menu = Open(focusSearch: true, Option("Apple"));
        Expect.IsFalse(menu.preventCameraMotion);

        yield return WaitForRepaint();

        // On only while the field has the focus.
        Expect.IsTrue(menu.preventCameraMotion);
    }

    [Test]
    public static IEnumerator SearchFieldCanOpenWithoutTheFocus()
    {
        var menu = Open(focusSearch: false, Option("Apple"));

        yield return WaitForRepaint();

        Expect.IsFalse(menu.preventCameraMotion);
    }

    [Test]
    public static IEnumerator ClickOnTheSearchFieldKeepsTheMenuOpen()
    {
        var menu = Open(Option("Apple"));
        yield return WaitForRepaint();

        // The corner is outside of the text field and its icon.
        yield return SendMouseDown(menu, new Vector2(1f, 1f));
        Expect.IsTrue(menu.IsOpen);
    }

    [Test]
    public static IEnumerator EnterWithoutASearchKeepsTheMenuOpenAndIsNotPassedOn()
    {
        var chosen = 0;
        var menu = Open(new FloatMenuOption("Apple", () => chosen++));
        yield return WaitForRepaint();

        yield return PressEnter();

        Expect.IsTrue(menu.IsOpen);
        Expect.IsTrue(_isEnterUsed);
        Expect.AreEqual(0, chosen);
    }

    [Test]
    public static IEnumerator EnterChoosesTheOnlyMatch()
    {
        var chosen = new List<string>();
        var menu = Open(
            new FloatMenuOption("Apple", () => chosen.Add("Apple")),
            new FloatMenuOption("Banana", () => chosen.Add("Banana"))
        );
        yield return Type("ban");

        yield return PressEnter();

        Expect.AreEqual("Banana", string.Join(",", chosen));
        Expect.IsFalse(menu.IsOpen);
        Expect.IsTrue(_isEnterUsed);
    }

    [Test]
    public static IEnumerator EnterChoosesNothingWhileSeveralOptionsMatch()
    {
        var chosen = 0;
        var menu = Open(
            new FloatMenuOption("Apple", () => chosen++),
            new FloatMenuOption("Pineapple", () => chosen++)
        );
        yield return Type("apple");

        yield return PressEnter();

        Expect.AreEqual(0, chosen);
        Expect.IsTrue(menu.IsOpen);
        Expect.IsTrue(_isEnterUsed);
    }

    [Test]
    public static IEnumerator EnterChoosesNothingWithoutMatches()
    {
        var menu = Open(Option("Apple"));
        yield return Type("nothing");

        yield return PressEnter();

        Expect.IsTrue(menu.IsOpen);
        Expect.IsTrue(_isEnterUsed);
    }

    [Test]
    public static IEnumerator EnterDoesNotChooseADisabledOption()
    {
        var menu = Open(new FloatMenuOption("Apple", null), Option("Banana"));
        yield return Type("apple");

        yield return PressEnter();

        Expect.IsTrue(menu.IsOpen);
        Expect.IsTrue(_isEnterUsed);
    }

    [Test]
    public static IEnumerator EnterOpensTheOnlyMatchingSubmenuAndItStaysOpen()
    {
        var subMenu = new FloatSubMenu("Sub", [Option("Treasure")]);
        var menu = Open(subMenu, Option("Plain"));
        // Over the search field, which is where the mouse is when a menu opens at it.
        _mouse = menu.windowRect.position + new Vector2(20f, 10f);
        yield return Type("treasure");

        yield return PressEnter();
        yield return WaitForRepaint();
        yield return WaitForRepaint();
        Expect.IsTrue(subMenu.IsSubMenuOpen);
        Expect.IsTrue(menu.IsOpen);
        Expect.IsTrue(_isEnterUsed);

        // Once the mouse has been over the option, moving it away closes the submenu as usual.
        _mouse =
            menu.windowRect.position
            + new Vector2(20f, menu.options[0].RequiredHeight + (subMenu.RequiredHeight / 2f));
        yield return WaitForRepaint();
        Expect.IsTrue(subMenu.IsSubMenuOpen);
        _mouse = menu.windowRect.position + new Vector2(20f, 10f);
        yield return WaitForRepaint();
        Expect.IsFalse(subMenu.IsSubMenuOpen);
    }

    [Test]
    public static IEnumerator EnterChoosesTheOnlyMatchInsideNestedSubmenus()
    {
        var chosen = new List<string>();
        var inner = new FloatSubMenu(
            "Inner",
            [Option("Stone"), new FloatMenuOption("Treasure", () => chosen.Add("Treasure"))]
        );
        var outer = new FloatSubMenu("Outer", [Option("Wood"), inner]);
        var menu = Open(outer, Option("Plain"));
        yield return Type("treasure");

        yield return PressEnter();
        yield return WaitForRepaint();
        Expect.AreEqual("Inner", ShownInLastSubmenu());

        _isEnterUsed = false;
        yield return PressEnter();
        yield return WaitForRepaint();
        Expect.IsTrue(_isEnterUsed);
        Expect.IsTrue(outer.IsSubMenuOpen);
        Expect.AreEqual("Treasure", ShownInLastSubmenu());
        Expect.AreEqual(0, chosen.Count);

        _isEnterUsed = false;
        yield return PressEnter();
        Expect.IsTrue(_isEnterUsed);
        Expect.AreEqual("Treasure", string.Join(",", chosen));
        Expect.IsFalse(menu.IsOpen);
        Expect.IsFalse(outer.IsSubMenuOpen);
        Expect.IsFalse(inner.IsSubMenuOpen);
    }

    [Test]
    public static IEnumerator SubmenuOpenedWithTheMouseShowsOnlyTheMatchesUntilTheSearchIsCleared()
    {
        var subMenu = new FloatSubMenu("Sub", [Option("Treasure"), Option("Stone")]);
        var menu = Open(subMenu, Option("Plain"));
        yield return Type("treasure");

        MoveOverFirstOption(menu);
        yield return WaitForRepaint();
        Expect.AreEqual("Treasure", ShownInLastSubmenu());

        MoveOverSearchField(menu);
        yield return Type("");
        MoveOverFirstOption(menu);
        yield return WaitForRepaint();
        Expect.AreEqual("Treasure,Stone", ShownInLastSubmenu());
    }

    // Before 1.7, only the focused window gets the keys, so the search field would lose them.
    [Test]
    public static IEnumerator OpeningASubmenuLeavesTheFocusToTheMenuWithTheSearchField()
    {
        var inner = new FloatSubMenu("Inner", [Option("Treasure")]);
        var outer = new FloatSubMenu("Outer", [inner]);
        var menu = Open(focusSearch: true, outer, Option("Plain"));
        yield return Type("treasure");
        Expect.AreEqual(menu, Find.WindowStack.focusedWindow);

        yield return PressEnter();
        yield return WaitForRepaint();
        Expect.IsTrue(outer.IsSubMenuOpen);
        Expect.AreEqual(menu, Find.WindowStack.focusedWindow, "After Enter opened a submenu");

        MoveOverFirstOption(LastSubmenu());
        yield return WaitForRepaint();
        Expect.IsTrue(inner.IsSubMenuOpen);
        Expect.AreEqual(menu, Find.WindowStack.focusedWindow, "After the mouse opened a submenu");
    }

    [Test]
    public static IEnumerator SubmenuWhoseLabelMatchesShowsAllOfItsOptions()
    {
        var inner = new FloatSubMenu("Inner", [Option("Gold"), Option("Silver")]);
        var outer = new FloatSubMenu("Treasure", [inner, Option("Treasure map")]);
        var menu = Open(outer, Option("Plain"));
        yield return Type("treasure");

        yield return PressEnter();
        yield return WaitForRepaint();
        Expect.AreEqual("Inner,Treasure map", ShownInLastSubmenu());

        MoveOverFirstOption(LastSubmenu());
        yield return WaitForRepaint();
        Expect.AreEqual("Gold,Silver", ShownInLastSubmenu());
        Expect.IsTrue(menu.IsOpen);
    }

    [Test]
    public static IEnumerator EnterKeepsASubmenuWithSeveralMatchesOpen()
    {
        var chosen = 0;
        var subMenu = new FloatSubMenu(
            "Sub",
            [
                new FloatMenuOption("Treasure", () => chosen++),
                new FloatMenuOption("Treasure map", () => chosen++),
                Option("Stone"),
            ]
        );
        var menu = Open(subMenu, Option("Plain"));
        yield return Type("treasure");
        yield return PressEnter();
        yield return WaitForRepaint();
        Expect.IsTrue(subMenu.IsSubMenuOpen);

        _isEnterUsed = false;
        yield return PressEnter();

        Expect.IsTrue(_isEnterUsed);
        Expect.IsTrue(subMenu.IsSubMenuOpen);
        Expect.IsTrue(menu.IsOpen);
        Expect.AreEqual(0, chosen);
    }

    [Test]
    public static IEnumerator EnterDoesNotChooseInASubmenuWhileOptionsOutsideItMatch()
    {
        var chosen = 0;
        var subMenu = new FloatSubMenu(
            "Sub",
            [new FloatMenuOption("Treasure", () => chosen++), Option("Stone")]
        );
        var menu = Open(subMenu, Option("Treasure map"));
        yield return Type("treasure");
        // Options move under the mouse while the player types, which can open a submenu unasked.
        MoveOverFirstOption(menu);
        yield return WaitForRepaint();
        Expect.IsTrue(subMenu.IsSubMenuOpen);

        yield return PressEnter();

        Expect.IsTrue(_isEnterUsed);
        Expect.AreEqual(0, chosen);
        Expect.IsTrue(subMenu.IsSubMenuOpen);
        Expect.IsTrue(menu.IsOpen);
    }

    [Test]
    public static IEnumerator EnterDoesNotChooseADisabledOptionInASubmenu()
    {
        var subMenu = new FloatSubMenu(
            "Sub",
            [new FloatMenuOption("Treasure", null), Option("Stone")]
        );
        var menu = Open(subMenu, Option("Plain"));
        yield return Type("treasure");
        yield return PressEnter();
        yield return WaitForRepaint();

        yield return PressEnter();

        Expect.IsTrue(subMenu.IsSubMenuOpen);
        Expect.IsTrue(menu.IsOpen);
    }

    [Test]
    public static IEnumerator EnterSwitchesAToggleAndKeepsTheMenuOpen()
    {
        var on = false;
        var menu = Open(
            new FloatMenuToggleOption("Apple", () => on, () => on = !on),
            Option("Banana")
        );
        yield return Type("apple");

        yield return PressEnter();
        Expect.IsTrue(on);
        Expect.IsTrue(menu.IsOpen);
        Expect.IsTrue(_isEnterUsed);

        yield return PressEnter();
        Expect.IsFalse(on);
        Expect.IsTrue(menu.IsOpen);
    }

    [Test]
    public static IEnumerator EnterSwitchesAToggleInASubmenuAndKeepsAllMenusOpen()
    {
        var on = false;
        var subMenu = new FloatSubMenu(
            "Sub",
            [new FloatMenuToggleOption("Treasure", () => on, () => on = !on), Option("Stone")]
        );
        var menu = Open(subMenu, Option("Plain"));
        yield return Type("treasure");
        yield return PressEnter();
        yield return WaitForRepaint();

        yield return PressEnter();

        Expect.IsTrue(on);
        Expect.IsTrue(menu.IsOpen);
        Expect.IsTrue(subMenu.IsSubMenuOpen);
    }

    [Test]
    public static IEnumerator DividersDisappearWhileSearching()
    {
        var subMenu = new FloatSubMenu(
            "Sub",
            [Option("Treasure"), new FloatMenuDivider("Treasure too"), Option("Stone")]
        );
        var menu = Open(subMenu, new FloatMenuDivider("Treasure title"), Option("Plain"));
        yield return WaitForRepaint();
        Expect.AreEqual("Sub,Treasure title,Plain", Shown(menu));

        yield return Type("treasure");
        Expect.AreEqual("Sub", Shown(menu));
        yield return PressEnter();
        yield return WaitForRepaint();
        Expect.AreEqual("Treasure", ShownInLastSubmenu());

        yield return Type("");
        Expect.AreEqual("Sub,Treasure title,Plain", Shown(menu));
    }

    [Test]
    public static IEnumerator EnterChoosesTheOnlyOptionBesideADividerInASubmenuThatMatchesItself()
    {
        var chosen = 0;
        var subMenu = new FloatSubMenu(
            "Treasure",
            [new FloatMenuDivider("Title"), new FloatMenuOption("Gold", () => chosen++)]
        );
        var menu = Open(subMenu, Option("Plain"));
        yield return Type("treasure");
        yield return PressEnter();
        yield return WaitForRepaint();
        Expect.AreEqual("Title,Gold", ShownInLastSubmenu());

        yield return PressEnter();

        Expect.AreEqual(1, chosen);
        Expect.IsFalse(menu.IsOpen);
    }

    [Test]
    public IEnumerator SearchFieldFadesWithTheMenu()
    {
        Hook(
            AccessTools.Method(
                typeof(Widgets),
                nameof(Widgets.TextField),
                [typeof(Rect), typeof(string)]
            )!,
            prefix: nameof(RecordOpacity)
        );
        var menu = Open(Option("Apple"));
        yield return WaitForRepaint();
        Expect.AreEqual(1f, _fieldOpacity);

        // Keeps the game from calculating the color, going by the real mouse.
        menu.vanishIfMouseDistant = true;
        menu.baseColor = new Color(1f, 1f, 1f, 0.5f);
        yield return WaitForRepaint();
        Expect.AreEqual(0.5f, _fieldOpacity);
    }

    [Test]
    public IEnumerator TheTextCursorIsHiddenWhileTheMenuFades()
    {
        Hook(
            AccessTools.Method(
                typeof(Widgets),
                nameof(Widgets.TextField),
                [typeof(Rect), typeof(string)]
            )!,
            prefix: nameof(RecordOpacity)
        );
        var menu = Open(focusSearch: true, Option("Apple"));
        yield return WaitForRepaint();
        Expect.IsTrue(_isFieldDrawnFocused, "Drawn with the focus before");

        // Keeps the game from calculating the color, going by the real mouse.
        menu.vanishIfMouseDistant = true;
        menu.baseColor = new Color(1f, 1f, 1f, 0.5f);
        yield return WaitForRepaint();
        Expect.IsFalse(_isFieldDrawnFocused, "Drawn with the focus while fading");
        // On only while the field has the focus, which can't be read outside of the window on 1.6.
        Expect.IsTrue(menu.preventCameraMotion, "Still has the focus");
    }

    private void Hook(MethodInfo method, string? prefix = null, string? postfix = null) =>
        hooks.Add(
            new ScopedMethodHook(
                method,
                prefix: prefix == null ? null : new(typeof(SearchableFloatMenuTests), prefix),
                postfix: postfix == null ? null : new(typeof(SearchableFloatMenuTests), postfix)
            )
        );

    private static FloatMenuOption Option(string label) => new(label, () => { });

    private static SearchableFloatMenu Open(params FloatMenuOption[] options) =>
        Open(focusSearch: false, options);

    private static SearchableFloatMenu Open(bool focusSearch, params FloatMenuOption[] options)
    {
        var menu = new SearchableFloatMenu([.. options])
        {
            FocusSearchOnOpen = focusSearch,
            vanishIfMouseDistant = false,
        };
        Find.WindowStack.Add(menu);
        menu.windowRect.position = new Vector2(100f, 10f);
        return menu;
    }

    /// <summary>The labels of the options below the search field.</summary>
    private static string Shown(SearchableFloatMenu menu) =>
        string.Join(",", menu.options.Skip(1).Select(option => option.Label));

    private static void ExpectSizeMode(FloatMenuSizeMode expected, SearchableFloatMenu menu)
    {
        foreach (var option in menu.options.Skip(1))
        {
            Expect.AreEqual(expected, option.sizeMode, option.Label);
        }
    }

    /// <summary>The submenu that was opened last.</summary>
    private static FloatSubMenu.SubMenuWindow LastSubmenu() =>
        Find
            .WindowStack.Windows.OfType<FloatSubMenu.SubMenuWindow>()
            .OrderByDescending(window => window.ID)
            .First();

    private static string ShownInLastSubmenu() =>
        string.Join(",", LastSubmenu().options.Select(option => option.Label));

    private static void MoveOverSearchField(SearchableFloatMenu menu) =>
        _mouse = menu.windowRect.position + new Vector2(20f, 10f);

    /// <summary>Moves the mouse over the first option, below the search field if there is one.</summary>
    private static void MoveOverFirstOption(FloatMenu menu)
    {
        var fieldHeight = menu is SearchableFloatMenu ? menu.options[0].RequiredHeight : 0f;
        _mouse = menu.windowRect.position + new Vector2(20f, fieldHeight + 10f);
    }

    private static IEnumerator Type(string text)
    {
        _typedText = text;
        yield return WaitForRepaint();
        _typedText = null;
    }

    private static IEnumerator PressEnter() =>
        DrawingWindow.RunOnce(() =>
            WithEvent(
                new Event { type = EventType.KeyDown, keyCode = KeyCode.Return },
                () =>
                {
                    Find.WindowStack.Notify_PressedAccept();
                    _isEnterUsed = Event.current.type == EventType.Used;
                }
            )
        );

    private static IEnumerator SendMouseDown(SearchableFloatMenu menu, Vector2 position) =>
        DrawingWindow.RunOnce(() =>
        {
            // Without one, 1.7 ignores clicks while the real mouse is outside of the window.
            var hotControl = GUIUtility.hotControl;
            GUIUtility.hotControl = int.MaxValue;
            try
            {
                WithEvent(
                    new Event { type = EventType.MouseDown, mousePosition = position },
                    () =>
                    {
                        menu.DoWindowContents(menu.windowRect.AtZero());
                        Expect.IsTrue(Event.current.type == EventType.Used, "The click is used");
                    }
                );
            }
            finally
            {
                GUIUtility.hotControl = hotControl;
            }
        });

    private static void WithEvent(Event e, Action action)
    {
        var current = Event.current;
        Event.current = e;
        try
        {
            action();
        }
        finally
        {
            Event.current = current;
        }
    }

    /// <summary>Waits until every open window has been drawn with the current state.</summary>
    private static IEnumerator WaitForRepaint()
    {
        for (var i = 0; i < 2; i++)
        {
            yield return DrawingWindow.RunOnce(() => { });
            yield return null;
        }
        yield return null;
    }

    private static void TypeText(ref string __result) => __result = _typedText ?? __result;

    private static void RecordOpacity()
    {
        if (Event.current.type == EventType.Repaint)
        {
            _fieldOpacity = GUI.color.a;
            _isFieldDrawnFocused = GUIUtility.keyboardControl != 0;
        }
    }

    private static void MoveMouse(ref Vector2 __result) => __result = _mouse;

    private static bool DoNotVanishByItself(FloatMenu __instance) =>
        !__instance.vanishIfMouseDistant;
}
