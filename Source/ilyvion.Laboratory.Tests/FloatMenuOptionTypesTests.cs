// FloatMenuOptionTypesTests.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;
using ilyvion.LaboratoryMod;
using Verse.Sound;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// Tests <see cref="FloatMenuToggleOption"/>, <see cref="AlignedFloatMenuOption"/> and
/// <see cref="FloatMenuDivider"/> in the game's own menu and in submenus.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class FloatMenuOptionTypesTests
{
    private static readonly Rect OptionRect = new(100f, 50f, 200f, 31f);

    private static string? _clickedLabel;
    private static string? _drawnLabel;
    private static readonly List<Texture> _checks = [];
    private static readonly List<SoundDef> _sounds = [];
    private static readonly List<Rect> _borders = [];

    private readonly List<IDisposable> hooks = [];

    [SetUp]
    public void SetUp()
    {
        _clickedLabel = null;
        _drawnLabel = null;
        _checks.Clear();
        _sounds.Clear();
        foreach (var type in new[] { typeof(FloatMenuOption), typeof(AlignedFloatMenuOption) })
        {
            Hook(
                AccessTools.DeclaredMethod(type, nameof(FloatMenuOption.DoGUI))!,
                prefix: nameof(RecordOption),
                postfix: nameof(ForgetOption)
            );
        }
        Hook(
            AccessTools.Method(typeof(Widgets), nameof(Widgets.ButtonInvisible))!,
            postfix: nameof(ClickOption)
        );
        Hook(
            AccessTools.Method(
                typeof(GUI),
                nameof(GUI.DrawTexture),
                [typeof(Rect), typeof(Texture)]
            )!,
            prefix: nameof(RecordCheck)
        );
        Hook(
            AccessTools.Method(typeof(SoundStarter), nameof(SoundStarter.PlayOneShotOnCamera))!,
            prefix: nameof(RecordSound)
        );
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var menu in OpenMenus())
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
    public static IEnumerator ClickingAToggleSwitchesItAndKeepsTheMenuOpen()
    {
        var on = false;
        var menu = Open(new FloatMenuToggleOption("Toggle", () => on, () => on = !on));
        menu.givesColonistOrders = true;
        yield return WaitForRepaint();
        Expect.IsTrue(_checks.Last() == Widgets.CheckboxOffTex, "Shown as off");
        _sounds.Clear();

        _clickedLabel = "Toggle";
        yield return WaitForRepaint();
        Expect.IsTrue(on, "Turned on");
        Expect.IsTrue(menu.IsOpen, "Open after turning it on");
        Expect.IsTrue(_checks.Last() == Widgets.CheckboxOnTex, "Shown as on");

        _clickedLabel = "Toggle";
        yield return WaitForRepaint();
        Expect.IsFalse(on, "Turned off");
        Expect.IsTrue(menu.IsOpen, "Open after turning it off");
        Expect.IsTrue(
            _sounds.SequenceEqual([SoundDefOf.Checkbox_TurnedOn, SoundDefOf.Checkbox_TurnedOff]),
            $"Only the sounds of a checkbox, got {string.Join(", ", _sounds)}"
        );
    }

    [Test]
    public static IEnumerator AToggleShowsChangesMadeElsewhere()
    {
        var on = false;
        _ = Open(new FloatMenuToggleOption("Toggle", () => on, () => { }));
        yield return WaitForRepaint();
        Expect.IsTrue(_checks.Last() == Widgets.CheckboxOffTex);

        on = true;
        yield return WaitForRepaint();
        Expect.IsTrue(_checks.Last() == Widgets.CheckboxOnTex);
    }

    [Test]
    public static IEnumerator ClickingAToggleInASubmenuKeepsAllMenusOpen()
    {
        var on = false;
        var subMenu = new FloatSubMenu(
            "Sub",
            [new FloatMenuToggleOption("Toggle", () => on, () => on = !on)]
        );
        var menu = Open(subMenu);
        subMenu.OpenWhenDrawn();
        yield return WaitForRepaint();
        Expect.AreEqual(2, OpenMenus().Count);

        _clickedLabel = "Toggle";
        yield return WaitForRepaint();

        Expect.IsTrue(on);
        Expect.IsTrue(menu.IsOpen);
        Expect.IsTrue(subMenu.IsSubMenuOpen);
    }

    [Test]
    public static IEnumerator ClickingADisabledToggleClosesTheMenuLikeOtherDisabledOptions()
    {
        var option = new FloatMenuToggleOption("Toggle", () => true, toggle: null);
        var menu = Open(option);
        Expect.IsTrue(option.Disabled);
        yield return WaitForRepaint();

        _clickedLabel = "Toggle";
        yield return WaitForRepaint();

        Expect.IsFalse(menu.IsOpen);
    }

    [Test]
    public static IEnumerator ChoosingAnAlignedOptionRunsItAndClosesTheMenu()
    {
        var chosen = 0;
        var menu = Open(new AlignedFloatMenuOption("Aligned", () => chosen++, 30f, _ => false));
        yield return WaitForRepaint();
        Expect.IsTrue(menu.IsOpen);

        _clickedLabel = "Aligned";
        yield return WaitForRepaint();

        Expect.AreEqual(1, chosen);
        Expect.IsFalse(menu.IsOpen);
    }

    [Test]
    public static IEnumerator TheExtraPartOfAnAlignedOptionClosesTheMenuWithoutChoosingIt()
    {
        var chosen = 0;
        var isDone = false;
        var menu = Open(new AlignedFloatMenuOption("Aligned", () => chosen++, 30f, _ => isDone));
        yield return WaitForRepaint();
        Expect.IsTrue(menu.IsOpen);

        isDone = true;
        yield return WaitForRepaint();

        Expect.IsFalse(menu.IsOpen);
        Expect.AreEqual(0, chosen);
    }

    [Test]
    public static void TheExtraPartIsAtTheEdgeWhateverTheLengthOfTheText()
    {
        foreach (var label in new[] { "A", "A much longer text" })
        {
            var left = Aligned(label, ExtraPartSide.Left);
            Expect.AreEqual(new Rect(106f, 50f, 30f, 31f), left.GetExtraPartRect(OptionRect));
            Expect.AreEqual(136f, left.GetLabelRect(OptionRect, isOver: false).x);

            var right = Aligned(label, ExtraPartSide.Right);
            Expect.AreEqual(new Rect(264f, 50f, 30f, 31f), right.GetExtraPartRect(OptionRect));
            Expect.AreEqual(106f, right.GetLabelRect(OptionRect, isOver: false).x);
        }
    }

    [Test]
    public static void TheTextOfAnAlignedOptionStaysClearOfTheExtraPartUnderTheMouse()
    {
        // The text moves to the right while the mouse is over the option.
        var right = Aligned("A", ExtraPartSide.Right);
        var label = right.GetLabelRect(OptionRect, isOver: true);
        Expect.AreEqual(110f, label.x);
        Expect.AreEqual(right.GetExtraPartRect(OptionRect).x, label.xMax);

        var left = Aligned("A", ExtraPartSide.Left);
        label = left.GetLabelRect(OptionRect, isOver: true);
        Expect.AreEqual(140f, label.x);
        Expect.AreEqual(OptionRect.xMax - 6f, label.xMax);
    }

    [Test]
    public static IEnumerator ADividerStaysBetweenItsOptionsAndIsLowerThanThem()
    {
        var divider = new FloatMenuDivider();
        var menu = Open(Option("First"), divider, Option("Second"));
        yield return WaitForRepaint();

        Expect.IsTrue(menu.options[1] == divider, "Its place");
        Expect.LessThan(divider.RequiredHeight, menu.options[0].RequiredHeight);
        Expect.AreEqual(
            Mathf.Round(menu.options.Sum(option => option.RequiredHeight - 1f) + 1f),
            Mathf.Round(menu.windowRect.height)
        );
    }

    // Regression guard: the corners of the border were squeezed into the low divider, which left no
    // border at its sides.
    [Test]
    public IEnumerator TheBorderOfADividerIsDrawnAtItsFullSize()
    {
        Hook(
            AccessTools.Method(
                typeof(Widgets),
                nameof(Widgets.DrawAtlas),
                [typeof(Rect), typeof(Texture2D), typeof(bool)]
            )!,
            prefix: nameof(RecordBorder)
        );
        var menu = Open(new FloatMenuDivider(), new FloatMenuDivider("Title"));
        _borders.Clear();
        yield return WaitForRepaint();

        Expect.IsTrue(menu.IsOpen);
        Expect.GreaterThan(_borders.Count, 0);
        foreach (var border in _borders)
        {
            Expect.IsTrue(
                border.height >= TexUI.FloatMenuOptionBG.width / 2f,
                $"Room for the corners above each other in {border}"
            );
        }
    }

    [Test]
    public static IEnumerator ADividerHasRoomForItsTitle()
    {
        var plain = new FloatMenuDivider();
        var titled = new FloatMenuDivider("A title that is rather long");
        _ = Open(Option("A"), plain, titled, Option("B"));
        yield return WaitForRepaint();

        Expect.GreaterThan(titled.RequiredHeight, plain.RequiredHeight);
        var width = 0f;
        yield return DrawingWindow.RunOnce(() =>
        {
            using var font = GUIScope.Font(GameFont.Tiny);
            width = Text.CalcSize(titled.Label).x;
        });
        Expect.GreaterThan(titled.RequiredWidth, width);
    }

    [Test]
    public static IEnumerator ClickingADividerKeepsTheMenuOpen()
    {
        var first = Option("First");
        var menu = Open(first, new FloatMenuDivider(), Option("Second"));
        yield return WaitForRepaint();

        var divider = menu.options[1];
        var y = first.RequiredHeight - 1f + (divider.RequiredHeight / 2f);
        yield return MenuClick.Send(menu, new Vector2(20f, y));

        Expect.IsTrue(menu.IsOpen);
    }

    [Test]
    [ErrorsAllowed("Size of dividers in menus failed", "Size of dividers in menus is turned off")]
    public static IEnumerator DividersWorkWhenThePatchForTheirSizeCannotBeApplied()
    {
        using var restorer = HealthState.Pin();
        var guard = new FailureGuard(
            "Size of dividers in menus",
            IlyvionsLaboratoryMod._mod.LogError,
            maxFailures: 1
        );
        restorer.Set(
            () => Verse_FloatMenuOption_SetSizeMode._guard,
            v => Verse_FloatMenuOption_SetSizeMode._guard = v,
            guard
        );

        Verse_FloatMenuOption_SetSizeMode.Apply(
            IlyvionsLaboratoryMod._mod.Harmony,
            guard,
            "NoSuchMethod"
        );

        Expect.IsFalse(guard.ShouldRun);
        var divider = new FloatMenuDivider("Title");
        var menu = Open(Option("First"), divider, Option("Second"));
        yield return WaitForRepaint();
        Expect.IsTrue(menu.IsOpen);
        Expect.AreEqual(menu.options[0].RequiredHeight, divider.RequiredHeight);
    }

    private void Hook(MethodInfo method, string? prefix = null, string? postfix = null) =>
        hooks.Add(
            new ScopedMethodHook(
                method,
                prefix: prefix == null ? null : new(typeof(FloatMenuOptionTypesTests), prefix),
                postfix: postfix == null ? null : new(typeof(FloatMenuOptionTypesTests), postfix)
            )
        );

    private static FloatMenuOption Option(string label) => new(label, () => { });

    /// <summary>An option with the margins that it has in a menu with few options.</summary>
    private static AlignedFloatMenuOption Aligned(string label, ExtraPartSide side)
    {
        var option = new AlignedFloatMenuOption(label, () => { }, 30f, _ => false, side);
        option.SetSizeMode(FloatMenuSizeMode.Normal);
        return option;
    }

    /// <summary>Opens a menu that doesn't close when the mouse is far away.</summary>
    private static FloatMenu Open(params FloatMenuOption[] options)
    {
        var menu = new FloatMenu([.. options]) { vanishIfMouseDistant = false };
        Find.WindowStack.Add(menu);
        menu.windowRect.position = new Vector2(200f, 200f);
        return menu;
    }

    private static List<FloatMenu> OpenMenus() => [.. Find.WindowStack.Windows.OfType<FloatMenu>()];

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

    private static void RecordBorder(Rect rect, Texture2D atlas)
    {
        if (atlas == TexUI.FloatMenuOptionBG)
        {
            _borders.Add(rect);
        }
    }

    private static void RecordCheck(Texture image)
    {
        if (image == Widgets.CheckboxOnTex || image == Widgets.CheckboxOffTex)
        {
            _checks.Add(image);
        }
    }

    private static void RecordSound(SoundDef soundDef)
    {
        // Made by the windows that the tests draw in.
        if (soundDef != SoundDefOf.DialogBoxAppear)
        {
            _sounds.Add(soundDef);
        }
    }
}
