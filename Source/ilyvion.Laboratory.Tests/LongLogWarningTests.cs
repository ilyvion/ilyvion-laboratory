// LongLogWarningTests.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// Tests of the warning before sharing a health report at the end of a log that is so long that the
/// other mod would leave out the report.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class LongLogWarningTests
{
    private const string Report = "## A health report made up by a test";

    // Any translated texts can stand in for the options' names.
    private const string RecommendedKey = "ilyvion.Laboratory.Health.Settings.Open";
    private const string UnlimitedKey = "ilyvion.Laboratory.Health.Settings.Copy";
    private const string OtherServiceKey = "ilyvion.Laboratory.Health.Settings.Share";

    private static List<Dialog_MessageBox> OpenMessageBoxes() =>
        [.. Find.WindowStack.Windows.OfType<Dialog_MessageBox>()];

    private static void CloseMessageBoxes()
    {
        foreach (var window in OpenMessageBoxes())
        {
            _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
        }
    }

    [Test]
    public static void ALongLogIsOnlySharedAfterThePlayerConfirmsTheWarning()
    {
        using var restorer = HealthState.Pin();
        restorer.OnDispose(CloseMessageBoxes);
        var prompts = 0;
        var publisher = new LogPublisher("Some Publisher", () => prompts++)
        {
            RecommendedSettingsOptionKey = RecommendedKey,
            UnlimitedSizeOptionKey = UnlimitedKey,
            OtherServiceOptionKey = OtherServiceKey,
        };
        LogPublisher.OpenLogFile = () =>
            new StringReader(new string('\n', UploadedLogLimit.MaxLines));
        Log.Clear();

        publisher.Share(Report);

        var boxes = OpenMessageBoxes();
        Expect.AreEqual(1, boxes.Count, "Warnings shown");
        string text = boxes[0].text;
        foreach (var key in new[] { RecommendedKey, UnlimitedKey, OtherServiceKey })
        {
            Expect.IsTrue(text.Contains($"'{key.Translate()}'", StringComparison.Ordinal), text);
        }
        Expect.AreEqual(0, prompts, "Windows opened before confirming");
        Expect.AreEqual(0, LogAssertions.LoggedTexts(Report).Count, "Reports logged before");

        boxes[0].buttonAAction();

        Expect.AreEqual(1, prompts, "Windows opened after confirming");
        Expect.AreEqual(1, LogAssertions.LoggedTexts(Report).Count, "Reports logged after");
    }

    [Test]
    public static void AShortLogIsSharedWithoutAWarning()
    {
        using var restorer = HealthState.Pin();
        restorer.OnDispose(CloseMessageBoxes);
        var prompts = 0;
        LogPublisher.OpenLogFile = () => new StringReader("a line\n");

        new LogPublisher("Some Publisher", () => prompts++).Share(Report);

        Expect.AreEqual(0, OpenMessageBoxes().Count, "Warnings shown");
        Expect.AreEqual(1, prompts, "Windows opened");
    }

    [Test]
    public static void OptionsWithUnknownNamesAreLeftOutOfTheWarning()
    {
        var publisher = new LogPublisher("Some Publisher", () => { })
        {
            RecommendedSettingsOptionKey = "No.Such.Key",
            UnlimitedSizeOptionKey = "No.Such.Key",
            OtherServiceOptionKey = "No.Such.Key",
        };

        var warning = publisher.LongLogWarning();

        Expect.IsTrue(warning.Contains("Some Publisher", StringComparison.Ordinal), warning);
        Expect.IsFalse(warning.Contains("No.Such.Key", StringComparison.Ordinal), warning);
    }

    [Test]
    public static void AFileCanBeReadWhileItIsOpenForWriting()
    {
        var path = Path.GetTempFileName();
        try
        {
            using var writer = new StreamWriter(
                new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)
            );
            writer.Write("a line\n");
            writer.Flush();

            using var log = LogPublisher.OpenShared(path);

            Expect.AreEqual("a line", log?.ReadLine());
        }
        finally
        {
            File.Delete(path);
        }
        using var missing = LogPublisher.OpenShared(path);
        Expect.IsTrue(missing == null, "A missing file is opened");
    }
}
