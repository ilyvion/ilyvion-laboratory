// SavedHealthReportsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class SavedHealthReportsTests
{
    private const string GuardName = "Test saving health reports";
    private const string TabKey = HealthKeys + "Tab.EarlierReports";

    private static readonly DateTime _start = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    /// <summary>
    /// The path of a folder that doesn't exist yet and is deleted when <paramref name="restorer"/>
    /// is disposed.
    /// </summary>
    internal static string UseTempFolder(StateRestorer restorer)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"ilyvion-reports-{Guid.NewGuid():N}");
        restorer.OnDispose(() =>
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        });
        return folder;
    }

    internal static SavedHealthReports Session(string folder, DateTime start) =>
        new(
            new HealthReportArchive(folder, start),
            new FailureGuard(GuardName, IlyvionsLaboratoryMod._mod.LogError, maxFailures: 1)
        );

    private static void RecordProblem(string method) =>
        DiagnosticsRegistry.Current.Record(new SkippedPatchEvent($"patch {method}", [], []));

    private static List<EarlierHealthReport> ReportsIn(string folder) =>
        [.. Session(folder, _start.AddYears(1)).ReadEarlier()];

    [Test]
    public static void TheReportIsSavedOnceAModHasAProblem()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        var session = Session(folder, _start);

        session.Update(0f);
        session.Update(1000f);
        Expect.AreEqual(0, ReportsIn(folder).Count, "Reports without a problem");

        RecordProblem("Some.Method");
        session.Update(1001f);
        session.Update(1001f + HealthReportSchedule.Delay);

        var saved = ReportsIn(folder).Single();
        Expect.AreEqual(_start, saved.SessionStart);
        var report = RunningHealthReport.Create(RunningModHealth.GetAll());
        Expect.IsTrue(saved.Text.EndsWith(report, StringComparison.Ordinal), "Has the report");
        ExpectSavedNow(saved.Text[..^report.Length]);
        Expect.IsTrue(saved.Text.Contains("patch Some.Method", StringComparison.Ordinal));
    }

    /// <summary>
    /// Expects <paramref name="intro"/>, the text above a saved report, to say that it was saved
    /// just now.
    /// </summary>
    private static void ExpectSavedNow(string intro)
    {
        var time = Regex.Match(intro, @"\d{4}-\d{2}-\d{2} \d{2}:\d{2}(?= UTC)");
        Expect.IsTrue(time.Success, $"Has a time in UTC: '{intro}'");
        if (time.Success)
        {
            var saved = DateTime.ParseExact(
                time.Value,
                "yyyy-MM-dd HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal
            );
            var age = DateTime.UtcNow - saved;
            Expect.IsTrue(
                age >= TimeSpan.Zero && age < TimeSpan.FromMinutes(5),
                $"Saved just now, not {age} ago"
            );
        }
    }

    [Test]
    public static void MadeUpProblemsAreNotSaved()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        var session = Session(folder, _start);
        RecordProblem("Some.Method");
        FakePatchProblems.Shown = [new SkippedPatchEvent("patch Fake.Method", [], [])];

        session.Update(0f);
        session.Update(1000f);
        Expect.AreEqual(0, ReportsIn(folder).Count, "Reports while there are made-up problems");

        FakePatchProblems.Shown = null;
        session.Update(1001f);
        session.Update(1001f + HealthReportSchedule.Delay);

        var saved = ReportsIn(folder).Single().Text;
        Expect.IsTrue(saved.Contains("patch Some.Method", StringComparison.Ordinal));
        Expect.IsFalse(saved.Contains("patch Fake.Method", StringComparison.Ordinal));
    }

    [Test]
    [ErrorsAllowed(GuardName)]
    public static void SavingIsTurnedOffWhenItFails()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        // A file where the folder should be.
        File.WriteAllText(folder, "");
        restorer.OnDispose(() => File.Delete(folder));
        var session = Session(folder, _start);
        RecordProblem("Some.Method");

        session.Update(0f);
        session.Update(HealthReportSchedule.Delay);
        RecordProblem("Other.Method");
        session.Update(1000f);
        session.Update(2000f);

        var failure = DiagnosticsRegistry.Current.GetEvents().OfType<FeatureFailedEvent>().Single();
        Expect.AreEqual(1, failure.Count, "Failures");
    }

    private static void SetVersionMismatch(string installed) =>
        RunningVersionChecks.All = [Check(installed, "1.2")];

    private static string SavedAfterStart(string folder, DateTime start)
    {
        Session(folder, start).Update(0f);
        return string.Join(
            ",",
            ReportsIn(folder).Select(report => (report.SessionStart - _start).Days)
        );
    }

    [TestCase("version")]
    [TestCase("load order")]
    [TestCase("XML patch")]
    public static void AProblemFromTheStartIsSavedRightAway(string kind)
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        switch (kind)
        {
            case "version":
                SetVersionMismatch("1.1");
                break;
            case "load order":
                RunningLoadOrder.All =
                [
                    new LoadedTooEarly(HealthWindowTests.Laboratory, HasUnloadedAssemblies: false),
                ];
                break;
            default:
                RunningXmlPatches.Failures =
                [
                    (
                        HealthWindowTests.Laboratory,
                        new FailedXmlPatchEvent("Some.Operation(/Defs)", "/mod/Patches/A.xml", [])
                    ),
                ];
                break;
        }

        Expect.AreEqual("0", SavedAfterStart(folder, _start), "Saved in the first session");
        var problem = RunningModHealth.GetStartupProblems().Single();
        Expect.IsTrue(RunningHealthReport.ListsAll(ReportsIn(folder).Single().Text, [problem]));

        Expect.AreEqual("0", SavedAfterStart(folder, _start.AddDays(1)), "Saved in the next one");
    }

    [Test]
    public static void AProblemFromTheStartIsSavedAgainWhenItHasChanged()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        SetVersionMismatch("1.1");
        _ = SavedAfterStart(folder, _start);
        SetVersionMismatch("1.0");

        Expect.AreEqual("1,0", SavedAfterStart(folder, _start.AddDays(1)));
    }

    // Without a file, the texts of the two problems are the same.
    [Test]
    public static void TheSameFailedXmlPatchInAnotherModIsSavedToo()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        var harmony = RunningLoadOrderTests.HarmonyMod;
        RunningLoadOrderTests.NameInHarmony(restorer, "ilyvion.laboratory", asDependency: true);
        RunningXmlPatches.Failures = [(HealthWindowTests.Laboratory, FailureWithoutFile())];
        _ = SavedAfterStart(folder, _start);

        RunningXmlPatches.Failures = [(harmony, FailureWithoutFile())];
        Expect.AreEqual("1,0", SavedAfterStart(folder, _start.AddDays(1)), "In the other mod");
        Expect.AreEqual("1,0", SavedAfterStart(folder, _start.AddDays(2)), "Still in that mod");

        static FailedXmlPatchEvent FailureWithoutFile()
        {
            return new("Some.Operation(/Defs)", null, []);
        }
    }

    [Test]
    public static void TurningOffTheWarningDoesNotSaveTheProblemAgain()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        SetVersionMismatch("1.1");
        var mismatches = RunningVersionChecks.All.Single().Mismatches;
        _ = SavedAfterStart(folder, _start);

        IlyvionsLaboratoryMod._mod.Settings.Acknowledge(mismatches);
        Expect.AreEqual("0", SavedAfterStart(folder, _start.AddDays(1)), "Turned off");

        // The other way around: the saved report has the note, and the session doesn't.
        Directory.Delete(folder, recursive: true);
        _ = SavedAfterStart(folder, _start);
        IlyvionsLaboratoryMod._mod.Settings.AcknowledgedVersionMismatches = [];
        Expect.AreEqual("0", SavedAfterStart(folder, _start.AddDays(1)), "Turned on again");
    }

    [Test]
    public static void ARecordedProblemIsStillSavedSoonAfterOneFromTheStart()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        SetVersionMismatch("1.1");
        var session = Session(folder, _start);
        session.Update(0f);

        RecordProblem("Some.Method");
        session.Update(1f);
        session.Update(1f + HealthReportSchedule.Delay);

        var saved = ReportsIn(folder).Single().Text;
        Expect.IsTrue(saved.Contains("patch Some.Method", StringComparison.Ordinal), saved);

        // The report has the problem from the start too, so it isn't saved in the next session.
        DiagnosticsRegistry.Current = new DiagnosticsRegistry();
        Expect.AreEqual("0", SavedAfterStart(folder, _start.AddDays(1)));
    }

    // The game itself has to call it, not only these tests.
    [Test]
    public static IEnumerator TheRunningGameSavesItsReport()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        SavedHealthReports.Current = Session(folder, _start);
        RecordProblem("Some.Method");

        var deadline = Time.realtimeSinceStartup + 30f;
        while (ReportsIn(folder).Count == 0 && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        Expect.AreEqual(1, ReportsIn(folder).Count, "Reports");
    }

    private static bool _drawing;
    private static int _buttonToClick = -1;
    private static int _buttons;

    private static void ClickButton(ref bool __result)
    {
        if (_drawing && _buttons++ == _buttonToClick)
        {
            _buttonToClick = -1;
            __result = true;
        }
    }

    private static IEnumerator DrawAndClick(HealthWindow window, int button)
    {
        _buttonToClick = button;
        _buttons = 0;
        _drawing = true;
        using var hook = new ScopedMethodHook(
            AccessTools.Method(
                typeof(Widgets),
                nameof(Widgets.ButtonText),
                [
                    typeof(Rect),
                    typeof(string),
                    typeof(bool),
                    typeof(bool),
                    typeof(bool),
                    typeof(TextAnchor?),
                ]
            ),
            postfix: new HarmonyMethod(typeof(SavedHealthReportsTests), nameof(ClickButton))
        );
        try
        {
            yield return Draw(window);
        }
        finally
        {
            _drawing = false;
        }
        Expect.AreEqual(-1, _buttonToClick, "Button left to click");
    }

    [Test]
    public static IEnumerator EarlierReportsCanBeCopiedInTheWindow()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        string? copied = null;
        restorer.Set(
            () => HealthSummarySection.CopyToClipboard,
            v => HealthSummarySection.CopyToClipboard = v,
            text => copied = text
        );
        new HealthReportArchive(folder, _start).Write("the oldest");
        new HealthReportArchive(folder, _start.AddDays(1)).Write("the one before");
        new HealthReportArchive(folder, _start.AddDays(2)).Write("the current one");
        SavedHealthReports.Current = Session(folder, _start.AddDays(2));

        yield return DrawAndClick(new HealthWindow(), button: 1);

        Expect.AreEqual("the oldest", copied);
        Expect.AreEqual(Translated(TabKey), string.Join(",", _tabs));
        ExpectDetails(
            Translated(HealthKeys + "EarlierReports.Description"),
            StartedAt(_start.AddDays(1)),
            Translated(HealthKeys + "EarlierReports.Copy"),
            StartedAt(_start),
            Translated(HealthKeys + "EarlierReports.Copy"),
            // The tab's title is drawn after its contents.
            Translated(TabKey)
        );
        Expect.AreEqual(1, Messages.liveMessages.Count, "Messages shown");
        Messages.liveMessages.Clear();
    }

    private static string StartedAt(DateTime start) =>
        Translated(
            HealthKeys + "EarlierReports.SessionStart",
            EarlierReportsHealthTab.Format(start)
        );

    // The reports are about all mods together.
    [Test]
    public static IEnumerator EarlierReportsAreHiddenWhenASingleModIsSelected()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        new HealthReportArchive(folder, _start).Write("earlier");
        SavedHealthReports.Current = Session(folder, _start.AddDays(1));
        var window = new HealthWindow();
        window.Select(all: false, HealthWindowTests.Laboratory);

        yield return Draw(window);

        Expect.AreEqual(0, _tabs.Count, "Tabs");
    }
}
