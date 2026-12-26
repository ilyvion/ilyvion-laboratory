// DebugSettingsMenuTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using LudeonTK;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class DebugSettingsMenuTests
{
    [Test]
    public static void TheSettingsTabCanToggleTheLaboratorysViewSettings()
    {
        var menu = new DebugTabMenu_Settings(null, null, null);

        var settings = menu.InitActions(new DebugActionNode("Root"));

        var nodes = settings
            .children.Where(n => n.settingsField?.DeclaringType == typeof(IlyvionDebugViewSettings))
            .ToList();
        Expect.AreEqual(1, nodes.Count);
        Expect.AreEqual(
            nameof(IlyvionDebugViewSettings.showUIHelpers),
            nodes[0].settingsField.Name
        );
        Expect.AreEqual("Show UI Helpers", nodes[0].label);
        Expect.AreEqual(IlyvionDebugActionAttribute.IlyvionLaboratoryCategory, nodes[0].category);
        // The game's own settings are still there.
        Expect.IsTrue(
            settings.children.Any(n => n.settingsField?.DeclaringType == typeof(DebugSettings))
        );

        using var restorer = new StateRestorer();
        restorer.Set(
            () => IlyvionDebugViewSettings.showUIHelpers,
            v => IlyvionDebugViewSettings.showUIHelpers = v,
            false
        );
        nodes[0].action();
        Expect.IsTrue(IlyvionDebugViewSettings.ShouldDrawUIHelpers);
        nodes[0].action();
        Expect.IsFalse(IlyvionDebugViewSettings.ShouldDrawUIHelpers);
    }

    [Test]
    public static void TheActionsTabHasTheLaboratorysDebugActions()
    {
        var menu = new DebugTabMenu_Actions(null, null, null);

        var actions = menu.InitActions(new DebugActionNode("Root"));

        // All but the coroutine action are there twice: for the main menu and for a game.
        Expect.AreEqual(
            "Fake patch problems..., Fake patch problems..., Hot reload languages, Hot reload languages, List coroutines, "
                + "Show mod updates, Show mod updates",
            string.Join(
                ", ",
                actions
                    .children.Where(n => n.action?.Method.DeclaringType == typeof(DebugActions))
                    .Select(n => n.label)
                    .OrderBy(label => label, StringComparer.Ordinal)
            )
        );
    }
}
