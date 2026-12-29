// LogPublisherTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// Tests with the real mods that upload the log. They only open the window that asks for
/// confirmation, and upload nothing.
/// </summary>
[TestFixture(TestType.MainMenu)]
[LoadIfAnyModsActive(LogPublisher.StandalonePackageId, LogPublisher.HugsLibPackageId)]
internal sealed class LogPublisherTests
{
    private static List<Window> OpenPrompts() =>
        [
            .. Find.WindowStack.Windows.Where(window =>
                window.GetType().Name == "Dialog_PublishLogsOptions"
            ),
        ];

    [Test]
    public static void SharingAReportLogsItAndOpensTheOtherModsWindow()
    {
        const string Report = "## A health report made up by a test";
        Expect.AreEqual(0, OpenPrompts().Count, "Windows open before");
        try
        {
            var publisher = LogPublisher.Current;
            Expect.IsTrue(publisher != null, "The mod was found");
            publisher!.Share(Report);

            Expect.AreEqual(1, LogAssertions.LoggedTexts(Report).Count, "Reports logged");
            Expect.AreEqual(1, OpenPrompts().Count, "Windows open after");
        }
        finally
        {
            foreach (var window in OpenPrompts())
            {
                _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
            }
        }
    }

    [Test]
    public static void TheStandaloneModIsPreferredToHugsLib()
    {
        var expected =
            Utils.FindActiveMod(LogPublisher.StandalonePackageId)
            ?? Utils.FindActiveMod(LogPublisher.HugsLibPackageId);

        Expect.AreEqual(expected?.Name, LogPublisher.Current?.ModName);
    }
}
