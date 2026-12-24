// DebugSettingsMenuTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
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
            nameof(IlyvionDebugViewSettings._shouldDrawUIHelpers),
            nodes[0].settingsField.Name
        );
        Expect.AreEqual(IlyvionDebugActionAttribute.IlyvionLaboratoryCategory, nodes[0].category);
        // The game's own settings are still there.
        Expect.IsTrue(
            settings.children.Any(n => n.settingsField?.DeclaringType == typeof(DebugSettings))
        );

        using var restorer = new StateRestorer();
        restorer.Set(
            () => IlyvionDebugViewSettings._shouldDrawUIHelpers,
            v => IlyvionDebugViewSettings._shouldDrawUIHelpers = v,
            false
        );
        nodes[0].action();
        Expect.IsTrue(IlyvionDebugViewSettings.ShouldDrawUIHelpers);
        nodes[0].action();
        Expect.IsFalse(IlyvionDebugViewSettings.ShouldDrawUIHelpers);
    }
}
