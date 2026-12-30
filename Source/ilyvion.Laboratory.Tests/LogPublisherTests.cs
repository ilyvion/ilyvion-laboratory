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
        ExpectLoggedWithPrompt(Report, publisher => publisher.Share(Report));
    }

    [Test]
    public static void SharingAnEarlierReportLogsItAndOpensTheOtherModsWindow()
    {
        const string Report = "## An earlier health report made up by a test";
        var start = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        ExpectLoggedWithPrompt(
            Report,
            publisher => publisher.Share(new EarlierHealthReport(start, Report))
        );
    }

    private static void ExpectLoggedWithPrompt(string report, Action<LogPublisher> share)
    {
        Expect.AreEqual(0, OpenPrompts().Count, "Windows open before");
        try
        {
            var publisher = LogPublisher.Current;
            Expect.IsTrue(publisher != null, "The mod was found");
            share(publisher!);

            Expect.AreEqual(1, LogAssertions.LoggedTexts(report).Count, "Reports logged");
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

    [Test]
    public static void TheOptionToUploadThePreviousLogIsKnownByName()
    {
        var hasOption = Utils.FindActiveMod(LogPublisher.StandalonePackageId) != null;
        var key = LogPublisher.Current?.PreviousLogOptionKey;

        Expect.AreEqual(hasOption, key != null, "Has the option");
        Expect.IsTrue(key == null || key.CanTranslate(), $"{key} is translated");
    }
}
