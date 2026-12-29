// HealthSummarySectionTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

/// <summary>Opening the health window from the settings, with and without a game behind them.</summary>
internal static class HealthSummarySectionTests
{
    /// <summary>
    /// Opens the health window from the settings, and expects the windows that pause the game to be
    /// open afterwards only if <paramref name="settingsStayOpen"/>.
    /// </summary>
    private static void OpenHealthWindowFromSettings(bool settingsStayOpen)
    {
        var options = new Dialog_Options();
#if v1_3
        var settings = new Dialog_ModSettings();
#else
        var settings = new Dialog_ModSettings(LoadedModManager.GetMod<IlyvionsLaboratoryMod>());
#endif
        Find.WindowStack.Add(options);
        Find.WindowStack.Add(settings);
        try
        {
            HealthSummarySection.OpenHealthWindow();

            Expect.IsTrue(Find.WindowStack.IsOpen<HealthWindow>(), "The health window is open");
            Expect.AreEqual(settingsStayOpen, Find.WindowStack.IsOpen(settings), "Mod settings");
            Expect.AreEqual(settingsStayOpen, Find.WindowStack.IsOpen(options), "Options");
        }
        finally
        {
            _ = Find.WindowStack.TryRemove(typeof(HealthWindow), doCloseSound: false);
            _ = Find.WindowStack.TryRemove(settings, doCloseSound: false);
            _ = Find.WindowStack.TryRemove(options, doCloseSound: false);
        }
    }

    [TestFixture(TestType.Playing)]
    internal sealed class HealthWindowInGameTests
    {
        [Test]
        public static void OpeningTheHealthWindowClosesTheSettingsThatPauseTheGame() =>
            OpenHealthWindowFromSettings(settingsStayOpen: false);
    }

    [TestFixture(TestType.MainMenu)]
    internal sealed class HealthWindowInMainMenuTests
    {
        [Test]
        public static void OpeningTheHealthWindowKeepsTheSettingsOpen() =>
            OpenHealthWindowFromSettings(settingsStayOpen: true);
    }
}
