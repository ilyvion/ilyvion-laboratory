// IlyvionDebugLogCategoriesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class IlyvionDebugLogCategoriesTests
{
    private readonly string category = Guid.NewGuid().ToString();

    [TearDown]
    public void TearDown() => IlyvionDebugLogCategories.Disable(category);

    private bool IsLogged(bool devMode)
    {
        var message = Guid.NewGuid().ToString();
        var evaluated = false;
        string Evaluate()
        {
            evaluated = true;
            return message;
        }
        var logged = LogCapture
            .Run(
                logVerbose: false,
                devMode,
                () => Logger.LogDebug(category, $"Number {1}: {Evaluate()}.")
            )
            .Any(m => m.Contains($"Number 1: {message}.", StringComparison.Ordinal));
        Expect.AreEqual(logged, evaluated, "The message is only built when it is logged");
        return logged;
    }

    [Test]
    public void DebugMessagesAreOnlyLoggedForEnabledCategoriesInDevMode()
    {
        Expect.IsFalse(IsLogged(devMode: true), "With a category that is off");

        IlyvionDebugLogCategories.Enable(category);

        Expect.IsTrue(IsLogged(devMode: true), "With a category that is on");
        Expect.IsFalse(IsLogged(devMode: false), "Outside dev mode");
    }

    // The categories drawn in the last frame, and whether each was on.
    private static readonly List<(string Name, bool Enabled)> _checkboxes = [];
    private static int _checkboxesFrame;
    private static string? _checkboxToClick;

    private static void RecordCheckbox(string label, ref bool checkOn)
    {
        if (Event.current.type != EventType.Repaint)
        {
            return;
        }
        if (_checkboxesFrame != Time.frameCount)
        {
            _checkboxesFrame = Time.frameCount;
            _checkboxes.Clear();
        }
        _checkboxes.Add((label, checkOn));
        if (label == _checkboxToClick)
        {
            _checkboxToClick = null;
            checkOn = !checkOn;
        }
    }

    /// <summary>
    /// Draws <paramref name="window"/> and records its checkboxes. The one labelled
    /// <paramref name="click"/> is clicked in the first frame.
    /// </summary>
    private static IEnumerator DrawWithCheckboxes(HealthWindow window, string? click = null)
    {
        _checkboxes.Clear();
        _checkboxToClick = click;
        using var checkboxes = new ScopedMethodHook(
            AccessTools.Method(typeof(Widgets), nameof(Widgets.CheckboxLabeled)),
            postfix: new HarmonyMethod(
                typeof(IlyvionDebugLogCategoriesTests),
                nameof(RecordCheckbox)
            )
        );
        yield return Draw(window);
        Expect.IsTrue(_checkboxToClick == null, "Checkbox left to click");
    }

    [Test]
    public IEnumerator TheHealthWindowTurnsCategoriesOnAndOff()
    {
        using var restorer = PinState();
        Prefs.data.devMode = true;
        IlyvionDebugLogCategories.Register(category);
        var window = new HealthWindow();

        yield return DrawWithCheckboxes(window, click: category);

        Expect.IsTrue(_tabs.Contains(Translated(HealthKeys + "Tab.DebugLog")), "The tab is shown");
        Expect.AreEqual(
            string.Join(",", IlyvionDebugLogCategories.Known),
            string.Join(",", _checkboxes.Select(checkbox => checkbox.Name))
        );
        Expect.IsTrue(IlyvionDebugLogCategories.IsEnabled(category), "Turned on");
        Expect.IsTrue(_checkboxes.Contains((category, true)), "Shown as on");

        yield return DrawWithCheckboxes(window, click: category);

        Expect.IsFalse(IlyvionDebugLogCategories.IsEnabled(category), "Turned off");
        Expect.IsTrue(_checkboxes.Contains((category, false)), "Shown as off");
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public static IEnumerator CategoriesAreOnlyShownInDevModeWithAllModsSelected(
        bool devMode,
        bool allMods
    )
    {
        using var restorer = PinState();
        Prefs.data.devMode = devMode;
        var window = new HealthWindow();
        window.Select(allMods, allMods ? null : IlyvionsLaboratoryMod._mod.Content);

        yield return DrawWithCheckboxes(window);

        Expect.AreEqual(0, _checkboxes.Count);
        Expect.IsFalse(_tabs.Contains(Translated(HealthKeys + "Tab.DebugLog")), "Tab");
    }
}
