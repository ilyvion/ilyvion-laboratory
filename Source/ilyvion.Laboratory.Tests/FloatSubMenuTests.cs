// FloatSubMenuTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class FloatSubMenuTests
{
    private static readonly Vector2 FarAway = new(5000f, 5000f);

    private static Vector2 _mouse;
    private static string? _clickedLabel;
    private static string? _drawnLabel;

    private readonly List<string> chosen = [];
    private readonly List<IDisposable> hooks = [];

    [SetUp]
    public void SetUp()
    {
        _mouse = FarAway;
        _clickedLabel = null;
        _drawnLabel = null;
        chosen.Clear();
        Hook(
            AccessTools.PropertyGetter(
                typeof(Verse.UI),
                nameof(Verse.UI.MousePositionOnUIInverted)
            )!,
            postfix: nameof(MoveMouse)
        );
        Hook(
            AccessTools.Method(typeof(FloatMenuOption), nameof(FloatMenuOption.DoGUI))!,
            prefix: nameof(RecordOption),
            postfix: nameof(ForgetOption)
        );
        Hook(
            AccessTools.Method(typeof(Widgets), nameof(Widgets.ButtonInvisible))!,
            postfix: nameof(ClickOption)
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
    public IEnumerator OpensBesideTheOptionWhenTheMouseIsMovedOverIt()
    {
        var subMenu = new FloatSubMenu("Sub", [Option("A"), Option("B")]);
        var root = OpenRoot(Option("Plain"), subMenu);
        yield return WaitForRepaint();
        Expect.AreEqual(1, OpenMenus().Count);

        MoveOver(root, subMenu);
        yield return WaitForRepaint();

        Expect.IsTrue(subMenu.IsSubMenuOpen);
        Expect.IsTrue(root.IsOpen);
        var window = OpenMenus()[1];
        var optionRect = ScreenRectOf(root, subMenu);
        Expect.AreEqual(Mathf.Round(optionRect.xMax - 1f), window.windowRect.x);
        Expect.AreEqual(Mathf.Round(optionRect.y), window.windowRect.y);
    }

    [Test]
    public IEnumerator StaysOpenWhileTheMouseIsInTheSubmenu()
    {
        var subMenu = new FloatSubMenu("Sub", [Option("A")]);
        var root = OpenRoot(Option("Plain"), subMenu);
        MoveOver(root, subMenu);
        yield return WaitForRepaint();

        _mouse = OpenMenus()[1].windowRect.center;
        yield return WaitForRepaint();
        yield return WaitForRepaint();

        Expect.IsTrue(subMenu.IsSubMenuOpen);
        Expect.IsTrue(root.IsOpen);
    }

    [Test]
    public IEnumerator ClosesWhenTheMouseIsMovedToAnotherOption()
    {
        var plain = Option("Plain");
        var subMenu = new FloatSubMenu("Sub", [Option("A")]);
        var root = OpenRoot(plain, subMenu);
        MoveOver(root, subMenu);
        yield return WaitForRepaint();
        Expect.IsTrue(subMenu.IsSubMenuOpen);

        MoveOver(root, plain);
        yield return WaitForRepaint();

        Expect.IsFalse(subMenu.IsSubMenuOpen);
        Expect.IsTrue(root.IsOpen);
    }

    [Test]
    public IEnumerator MovingBetweenSubmenusKeepsOneOpenAndRestoresVanishing()
    {
        var plain = Option("Plain");
        var first = new FloatSubMenu("First", [Option("A")]);
        var second = new FloatSubMenu("Second", [Option("B")]);
        var root = OpenRoot(plain, first, second);
        root.vanishIfMouseDistant = true;

        // Both directions, since the options are drawn in order.
        foreach (var (open, closed) in new[] { (first, second), (second, first), (first, second) })
        {
            MoveOver(root, open);
            yield return WaitForRepaint();
            Expect.IsTrue(open.IsSubMenuOpen);
            Expect.IsFalse(closed.IsSubMenuOpen);
            Expect.IsFalse(root.vanishIfMouseDistant);
        }

        MoveOver(root, plain);
        yield return WaitForRepaint();
        Expect.AreEqual(1, OpenMenus().Count);
        Expect.IsTrue(root.vanishIfMouseDistant);
    }

    [Test]
    public IEnumerator ChoosingANestedOptionRunsItAndClosesEveryMenu()
    {
        var inner = new FloatSubMenu("Inner", [Option("Deep")]);
        var outer = new FloatSubMenu("Outer", [inner]);
        var root = OpenRoot(outer);
        MoveOver(root, outer);
        yield return WaitForRepaint();
        MoveOver(OpenMenus()[1], inner);
        yield return WaitForRepaint();
        Expect.AreEqual(3, OpenMenus().Count);

        _clickedLabel = "Deep";
        yield return WaitForRepaint();

        Expect.AreEqual("Deep", string.Join(",", chosen));
        Expect.AreEqual(0, OpenMenus().Count);
    }

    [Test]
    public IEnumerator ClickingTheOptionOpensTheSubmenuAndKeepsTheMenuOpen()
    {
        var subMenu = new FloatSubMenu("Sub", [Option("A")]);
        var root = OpenRoot(subMenu);

        _clickedLabel = "Sub";
        yield return WaitForRepaint();

        Expect.IsTrue(subMenu.IsSubMenuOpen);
        Expect.IsTrue(root.IsOpen);
    }

    [Test]
    public IEnumerator SubmenuClosedWithEscStaysClosedUntilTheMouseReturns()
    {
        var plain = Option("Plain");
        var subMenu = new FloatSubMenu("Sub", [Option("A")]);
        var root = OpenRoot(plain, subMenu);
        MoveOver(root, subMenu);
        yield return WaitForRepaint();

        // Pressing Esc closes the window on top in this way.
        OpenMenus()[1].Close();
        yield return WaitForRepaint();
        Expect.IsFalse(subMenu.IsSubMenuOpen);
        Expect.IsTrue(root.IsOpen);

        MoveOver(root, plain);
        yield return WaitForRepaint();
        MoveOver(root, subMenu);
        yield return WaitForRepaint();
        Expect.IsTrue(subMenu.IsSubMenuOpen);
    }

    [Test]
    public IEnumerator ClosingTheMenuClosesItsSubmenusAndRunsItsCallback()
    {
        var closed = 0;
        var inner = new FloatSubMenu("Inner", [Option("Deep")]);
        var outer = new FloatSubMenu("Outer", [inner]);
        var root = OpenRoot(outer);
        root.onCloseCallback = () => closed++;
        MoveOver(root, outer);
        yield return WaitForRepaint();
        MoveOver(OpenMenus()[1], inner);
        yield return WaitForRepaint();
        Expect.AreEqual(3, OpenMenus().Count);

        root.Close(doCloseSound: false);

        Expect.AreEqual(0, OpenMenus().Count);
        Expect.AreEqual(1, closed);
    }

    [Test]
    public IEnumerator MenusVanishTogetherOnlyWhenTheMouseIsFarFromAllOfThem()
    {
        var subMenu = new FloatSubMenu("Sub", [Option("A")]);
        var root = OpenRoot(subMenu);
        root.vanishIfMouseDistant = true;
        MoveOver(root, subMenu);
        yield return WaitForRepaint();
        Expect.IsTrue(subMenu.IsSubMenuOpen);

        var window = OpenMenus()[1];
        _mouse = new Vector2(window.windowRect.xMax + 90f, window.windowRect.center.y);
        yield return WaitForRepaint();
        Expect.AreEqual(2, OpenMenus().Count);

        _mouse = new Vector2(root.windowRect.x - 90f, root.windowRect.center.y);
        yield return WaitForRepaint();
        Expect.AreEqual(2, OpenMenus().Count);

        _mouse = FarAway;
        yield return WaitForRepaint();
        Expect.AreEqual(0, OpenMenus().Count);
    }

    [Test]
    public IEnumerator MenusFadeTogetherAsTheMouseMovesAwayFromAllOfThem()
    {
        var inner = new FloatSubMenu("Inner", [Option("Deep")]);
        var outer = new FloatSubMenu("Outer", [inner]);
        var root = OpenRoot(outer);
        root.vanishIfMouseDistant = true;
        MoveOver(root, outer);
        yield return WaitForRepaint();
        MoveOver(OpenMenus()[1], inner);
        yield return WaitForRepaint();
        Expect.AreEqual("1.00,1.00,1.00", Opacities());

        // Far from the first menu, but in the last one.
        _mouse = OpenMenus()[2].windowRect.center;
        yield return WaitForRepaint();
        Expect.AreEqual("1.00,1.00,1.00", Opacities());

        MoveHalfwayToVanishing(OpenMenus()[2]);
        yield return WaitForRepaint();
        Expect.AreEqual("0.50,0.50,0.50", Opacities());

        _mouse = OpenMenus()[2].windowRect.center;
        yield return WaitForRepaint();
        Expect.AreEqual("1.00,1.00,1.00", Opacities());
    }

    [Test]
    public IEnumerator MenusThatDoNotVanishDoNotFade()
    {
        var subMenu = new FloatSubMenu("Sub", [Option("A")]);
        var root = OpenRoot(subMenu);
        MoveOver(root, subMenu);
        yield return WaitForRepaint();

        MoveHalfwayToVanishing(OpenMenus()[1]);
        yield return WaitForRepaint();

        Expect.AreEqual("1.00,1.00", Opacities());
    }

    [Test]
    [ErrorsAllowed("Fading of submenus failed", "Fading of submenus is turned off")]
    public IEnumerator MenusWorkWithoutFadingWhenThePatchCannotBeApplied()
    {
        using var restorer = HealthState.Pin();
        var guard = PinFadingGuard(restorer);

        Verse_FloatMenu_UpdateBaseColor.Apply(
            IlyvionsLaboratoryMod._mod.Harmony,
            guard,
            "NoSuchMethod"
        );

        Expect.IsFalse(guard.ShouldRun);
        yield return ExpectToVanishWithoutFading();
    }

    [Test]
    [ErrorsAllowed("Fading of submenus failed", "Fading of submenus is turned off")]
    public IEnumerator MenusWorkWithoutFadingWhenThePatchThrows()
    {
        using var restorer = HealthState.Pin();
        var guard = PinFadingGuard(restorer);
        Hook(
            AccessTools.Method(typeof(FloatSubMenu), nameof(FloatSubMenu.GetOpacity))!,
            prefix: nameof(ThrowException)
        );

        yield return ExpectToVanishWithoutFading();

        Expect.IsFalse(guard.ShouldRun);
    }

    [Test]
    public IEnumerator MenuThatDoesNotVanishKeepsItsSubmenuOpen()
    {
        var subMenu = new FloatSubMenu("Sub", [Option("A")]);
        var root = OpenRoot(subMenu);
        MoveOver(root, subMenu);
        yield return WaitForRepaint();

        _mouse = FarAway;
        yield return WaitForRepaint();

        Expect.IsTrue(subMenu.IsSubMenuOpen);
        Expect.IsTrue(root.IsOpen);
    }

    [Test]
    public static IEnumerator SubmenuWithoutOptionsIsDisabled()
    {
        FloatSubMenu? subMenu = null;
        yield return DrawingWindow.RunOnce(() => subMenu = new FloatSubMenu("Sub", []));
        Expect.IsTrue(subMenu!.Disabled);

        var root = OpenRoot(subMenu);
        MoveOver(root, subMenu);
        yield return WaitForRepaint();

        Expect.IsFalse(subMenu.IsSubMenuOpen);
        Expect.IsTrue(root.IsOpen);
    }

    [Test]
    public IEnumerator OptionThatIsNoLongerValidDoesNotRun()
    {
        var subMenu = new FloatSubMenu("Sub", [Option("A")]);
        var root = new RevalidatingMenu([subMenu]) { vanishIfMouseDistant = false };
        Find.WindowStack.Add(root);
        MoveOver(root, subMenu);
        yield return WaitForRepaint();
        Expect.IsTrue(subMenu.IsSubMenuOpen);

        _clickedLabel = "A";
        yield return WaitForRepaint();

        Expect.AreEqual(0, chosen.Count);
        Expect.AreEqual(0, OpenMenus().Count);
    }

    [Test]
    public void ActionOutsideAFloatMenuOpensTheOptionsAsAMenu()
    {
        var subMenu = new FloatSubMenu("Sub", [Option("A")]);

        subMenu.action();

        Expect.AreEqual(1, OpenMenus().Count);
        Expect.IsTrue(OpenMenus()[0].GetType() == typeof(FloatMenu));
    }

    private void Hook(MethodInfo method, string? prefix = null, string? postfix = null) =>
        hooks.Add(
            new ScopedMethodHook(
                method,
                prefix: prefix == null ? null : new(typeof(FloatSubMenuTests), prefix),
                postfix: postfix == null ? null : new(typeof(FloatSubMenuTests), postfix)
            )
        );

    private FloatMenuOption Option(string label) => new(label, () => chosen.Add(label));

    /// <summary>Opens a menu that doesn't close when the mouse is far away.</summary>
    private static FloatMenu OpenRoot(params FloatMenuOption[] options)
    {
        var menu = new FloatMenu([.. options]) { vanishIfMouseDistant = false };
        Find.WindowStack.Add(menu);
        menu.windowRect.position = new Vector2(200f, 200f);
        return menu;
    }

    private static FailureGuard PinFadingGuard(StateRestorer restorer)
    {
        var guard = new FailureGuard(
            "Fading of submenus",
            IlyvionsLaboratoryMod._mod.LogError,
            maxFailures: 1
        );
        restorer.Set(
            () => Verse_FloatMenu_UpdateBaseColor._guard,
            v => Verse_FloatMenu_UpdateBaseColor._guard = v,
            guard
        );
        return guard;
    }

    private IEnumerator ExpectToVanishWithoutFading()
    {
        var subMenu = new FloatSubMenu("Sub", [Option("A")]);
        var root = OpenRoot(subMenu);
        root.vanishIfMouseDistant = true;
        MoveOver(root, subMenu);
        yield return WaitForRepaint();

        MoveHalfwayToVanishing(OpenMenus()[1]);
        yield return WaitForRepaint();
        Expect.AreEqual("1.00,1.00", Opacities());

        _mouse = FarAway;
        yield return WaitForRepaint();
        Expect.AreEqual(0, OpenMenus().Count);
    }

    /// <summary>The game fades a menu from 5 to 100 pixels away from it.</summary>
    private static void MoveHalfwayToVanishing(FloatMenu menu) =>
        _mouse = new Vector2(menu.windowRect.xMax + 52.5f, menu.windowRect.center.y);

    private static string Opacities() =>
        string.Join(
            ",",
            OpenMenus()
                .Select(menu => menu.baseColor.a.ToString("F2", CultureInfo.InvariantCulture))
        );

    private static List<FloatMenu> OpenMenus() =>
        [.. Find.WindowStack.Windows.OfType<FloatMenu>().OrderBy(menu => menu.ID)];

    private static Rect ScreenRectOf(FloatMenu menu, FloatMenuOption option)
    {
        var y = menu.windowRect.y;
        foreach (var other in menu.options)
        {
            if (other == option)
            {
                break;
            }
            y += other.RequiredHeight - 1f;
        }
        return new Rect(menu.windowRect.x, y, menu.windowRect.width, option.RequiredHeight);
    }

    private static void MoveOver(FloatMenu menu, FloatMenuOption option) =>
        _mouse = ScreenRectOf(menu, option).center;

    /// <summary>Waits until every open window has been drawn with the current mouse position.</summary>
    private static IEnumerator WaitForRepaint()
    {
        for (var i = 0; i < 2; i++)
        {
            yield return DrawingWindow.RunOnce(() => { });
            yield return null;
        }
        yield return null;
    }

    private static bool DoNotVanishByItself(FloatMenu __instance) =>
        !__instance.vanishIfMouseDistant;

    private static void ThrowException() => throw new InvalidOperationException("No opacity");

    private static void MoveMouse(ref Vector2 __result) => __result = _mouse;

    private static void RecordOption(FloatMenuOption __instance) => _drawnLabel = __instance.Label;

    private static void ForgetOption() => _drawnLabel = null;

    private static void ClickOption(ref bool __result)
    {
        if (_clickedLabel != null && _drawnLabel == _clickedLabel)
        {
            _clickedLabel = null;
            __result = true;
        }
    }

    /// <summary>Finds each option to be no longer valid, as a menu for orders can.</summary>
    private sealed class RevalidatingMenu(List<FloatMenuOption> options) : FloatMenu(options)
    {
        protected override void SetInitialSizeAndPosition()
        {
            base.SetInitialSizeAndPosition();
            windowRect.position = new Vector2(200f, 200f);
        }

        public override void PreOptionChosen(FloatMenuOption opt) => opt.Disabled = true;
    }
}
