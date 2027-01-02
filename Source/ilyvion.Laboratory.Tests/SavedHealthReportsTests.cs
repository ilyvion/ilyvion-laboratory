// SavedHealthReportsTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class SavedHealthReportsTests
{
    internal const string GuardName = "Test saving health reports";
    private const string TabKey = HealthKeys + "Tab.EarlierReports";

    internal static readonly DateTime _start = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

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

    internal static void RecordProblem(string method) =>
        DiagnosticsRegistry.Current.Record(new SkippedPatchEvent($"patch {method}", [], []));

    internal static List<EarlierHealthReport> ReportsIn(string folder) =>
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

    private const string ShareKey = HealthKeys + "EarlierReports.Share";

    private static readonly HashSet<string> _tooltips = [];

    private static void RecordTooltip(TipSignal tip)
    {
        if (_drawing && tip.text != null)
        {
            _ = _tooltips.Add(tip.text);
        }
    }

    private static readonly List<bool> _shareButtonStates = [];
    private static int _shareButtonToClick = -1;

    private static void ClickShareButton(string label, bool enabled, ref bool __result)
    {
        if (!_drawing || label != Translated(ShareKey))
        {
            return;
        }
        if (_shareButtonStates.Count == _shareButtonToClick)
        {
            _shareButtonToClick = -1;
            __result = true;
        }
        _shareButtonStates.Add(enabled);
    }

    /// <summary>
    /// Records whether the buttons to share a report are active until it is disposed, and clicks the
    /// one numbered <paramref name="click"/>.
    /// </summary>
    private static ScopedMethodHook HookShareButtons(int click = -1)
    {
        _shareButtonStates.Clear();
        _shareButtonToClick = click;
        return new ScopedMethodHook(
            AccessTools.Method(
                typeof(UI.IlyvionWidgets),
                nameof(UI.IlyvionWidgets.DisableableButtonText)
            ),
            postfix: new HarmonyMethod(typeof(SavedHealthReportsTests), nameof(ClickShareButton))
        );
    }

    private static ScopedMethodHook RecordTooltips()
    {
        _tooltips.Clear();
        return new ScopedMethodHook(
            AccessTools.Method(
                typeof(TooltipHandler),
                nameof(TooltipHandler.TipRegion),
                [typeof(Rect), typeof(TipSignal)]
            ),
            prefix: new HarmonyMethod(typeof(SavedHealthReportsTests), nameof(RecordTooltip))
        );
    }

    [Test]
    public static IEnumerator AnEarlierReportIsInTheLogAsSuchWhenTheLogPublisherOpens()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        new HealthReportArchive(folder, _start).Write("the oldest");
        new HealthReportArchive(folder, _start.AddDays(1)).Write("the one before");
        SavedHealthReports.Current = Session(folder, _start.AddDays(2));
        List<string> loggedBefore = [];
        LogPublisher.Current = new(
            "Some Publisher",
            () => loggedBefore = LogAssertions.LoggedTexts("\n\nthe oldest")
        );
        Log.Clear();
        using var tooltips = RecordTooltips();

        using var buttons = HookShareButtons(click: 1);

        yield return DrawAndClick(new HealthWindow(), button: -1);

        Expect.AreEqual(-1, _shareButtonToClick, "Button left to click");
        Expect.AreEqual(1, loggedBefore.Count, "Reports logged before the window opens");
        var intro = loggedBefore.FirstOrDefault() ?? "";
        Expect.IsTrue(
            intro.Contains("EARLIER session", StringComparison.Ordinal)
                && intro.Contains("started at 2026-01-02 03:04 UTC", StringComparison.Ordinal),
            intro
        );
        Expect.IsTrue(
            _tooltips.Contains(Translated(ShareKey + ".Tip", "Some Publisher")),
            "The tooltip names the mod"
        );
        Expect.AreEqual(0, Messages.liveMessages.Count, "Messages shown");
    }

    [Test]
    public static IEnumerator EarlierReportsCannotBeSharedWhileTheGameWritesNoLogFile()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        new HealthReportArchive(folder, _start).Write("earlier");
        SavedHealthReports.Current = Session(folder, _start.AddDays(1));
        LogPublisher.Current = new("Some Publisher", () => { });
        LogPublisher.IsLogFileWritten = () => false;
        using var tooltips = RecordTooltips();
        using var buttons = HookShareButtons();

        yield return DrawAndClick(new HealthWindow(), button: -1);

        Expect.AreEqual(
            "False",
            string.Join(",", _shareButtonStates.Distinct()),
            "Whether the button is active"
        );
        ExpectDetails(
            StartedAt(_start),
            Translated(HealthKeys + "EarlierReports.Copy"),
            Translated(ShareKey),
            Translated(TabKey)
        );
        Expect.IsTrue(
            _tooltips.Contains(Translated(ShareKey + ".NoLogFile", "Some Publisher")),
            "The tooltip says why"
        );
        Expect.IsFalse(
            _tooltips.Contains(Translated(ShareKey + ".Tip", "Some Publisher")),
            "The usual tooltip is shown too"
        );
    }

    // With that option, the other mod uploads a log without the report.
    [Test]
    public static IEnumerator TheTooltipWarnsAboutTheOptionToUploadThePreviousLog()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        new HealthReportArchive(folder, _start).Write("earlier");
        SavedHealthReports.Current = Session(folder, _start.AddDays(1));
        // Any translated text can stand in for the option's name.
        LogPublisher.Current = new("Some Publisher", () => { }) { PreviousLogOptionKey = TabKey };
        using var tooltips = RecordTooltips();

        yield return DrawAndClick(new HealthWindow(), button: -1);

        Expect.IsTrue(
            _tooltips.Contains(
                Translated(ShareKey + ".Tip", "Some Publisher")
                    + "\n\n"
                    + Translated(ShareKey + ".TipPreviousLog", Translated(TabKey))
            ),
            string.Join("\n---\n", _tooltips)
        );
    }

    private static readonly List<(Rect Rect, string Text)> _drawnLabels = [];

    private static void RecordLabelRect(Rect rect, string label)
    {
        if (_drawing && Event.current.type == EventType.Repaint)
        {
            _drawnLabels.Add((rect, label));
        }
    }

    private static void UseTinyFont() => Text.Font = GameFont.Tiny;

    private static void UseSmallFont() => Text.Font = GameFont.Small;

    /// <summary>The words of <paramref name="text"/> that don't fit on one line.</summary>
    private static string BrokenWords(string text, float width) =>
        string.Join(
            ",",
            text.Split(' ')
                .Where(word => Text.CalcHeight(word, width) > Text.CalcHeight(word, 9999f))
        );

    // Regression guard: in a narrow window, the date was continued on the next line in the middle of
    // the number of the day.
    [Test]
    public static IEnumerator TheDateOfAReportIsNotBrokenInANarrowWindow()
    {
        using var restorer = PinState();
        var folder = UseTempFolder(restorer);
        // Enough reports for a scroll bar, which takes some of the width.
        for (var day = 0; day < HealthReportArchive.MaxReports; day++)
        {
            new HealthReportArchive(folder, _start.AddDays(day)).Write("earlier");
        }
        SavedHealthReports.Current = Session(folder, _start.AddYears(1));
        LogPublisher.Current = new("Some Publisher", () => { });
        var label = StartedAt(_start);
        using var labels = new ScopedMethodHook(
            AccessTools.Method(
                typeof(Widgets),
                nameof(Widgets.Label),
                [typeof(Rect), typeof(string)]
            ),
            prefix: new HarmonyMethod(typeof(SavedHealthReportsTests), nameof(RecordLabelRect))
        );
        // As after a window that leaves its font to the next one.
        using var fonts = new ScopedMethodHook(
            AccessTools.Method(typeof(HealthWindow), nameof(HealthWindow.DoWindowContents)),
            prefix: new HarmonyMethod(typeof(SavedHealthReportsTests), nameof(UseTinyFont)),
            postfix: new HarmonyMethod(typeof(SavedHealthReportsTests), nameof(UseSmallFont))
        );

        // From widths at which the date doesn't fit beside the buttons to widths at which it does.
        for (var width = 640f; width <= 670f; width += 3f)
        {
            _drawnLabels.Clear();
            _drawing = true;
            try
            {
                yield return Draw(new HealthWindow(), size: new Vector2(width, 500f));
            }
            finally
            {
                _drawing = false;
            }

            var drawn = _drawnLabels.Last(drawn => drawn.Text == label).Rect;
            yield return DrawingWindow.RunOnce(() =>
            {
                using var font = UI.GUIScope.Font(GameFont.Small);
                Expect.AreEqual(
                    "",
                    BrokenWords(label, drawn.width),
                    $"Broken words in a window {width} wide"
                );
                Expect.IsTrue(
                    drawn.height >= Text.CalcHeight(label, drawn.width),
                    $"The label is as high as its text in a window {width} wide: {drawn}, text "
                        + $"{Text.CalcHeight(label, drawn.width)}, size {Text.CalcSize(label)}"
                );
            });
        }
    }

    // The first column is the width beyond that of the buttons and the gaps before them, in widths of
    // the date.
    [TestCase(3f, "Copy", "Upload with log", "beside")]
    [TestCase(1.01f, "Copy", "Upload with log", "beside")]
    [TestCase(0.99f, "Copy", "Upload with log", "below")]
    [TestCase(1.01f, "Copy", null, "beside")]
    [TestCase(0.99f, "Copy", null, "below")]
    [TestCase(-0.5f, "In die Zwischenablage kopieren", "Mit dem Protokoll hochladen", "stacked")]
    [TestCase(-3f, "In die Zwischenablage kopieren", "Mit dem Protokoll hochladen", "stacked")]
    public static IEnumerator TheButtonsOfAReportGoBelowADateThatDoesNotFitBesideThem(
        float spareDates,
        string copy,
        string? share,
        string expected
    ) =>
        DrawingWindow.RunOnce(() =>
        {
            const string Label = "Game started 2026-12-30 13:45";
            using var font = UI.GUIScope.Font(GameFont.Small);
            var (_, wideCopy, wideShare) = EarlierReportsHealthTab.Arrange(
                new Rect(0f, 0f, 9999f, 9999f),
                Label,
                copy,
                share
            );
            var buttons =
                wideCopy.width
                + HealthDisplay.Gap
                + (share == null ? 0f : wideShare.width + HealthDisplay.Gap);
            var width = buttons + (spareDates * Text.CalcSize("2026-12-30").x);
            var rect = new Rect(10f, 20f, width, 9999f);

            var (label, copyRect, shareRect) = EarlierReportsHealthTab.Arrange(
                rect,
                Label,
                copy,
                share
            );

            var arrangement =
                copyRect.x >= label.xMax ? "beside"
                : copyRect.y < label.yMax ? "overlapping"
                : share == null || shareRect.x >= copyRect.xMax ? "below"
                : shareRect.y >= copyRect.yMax ? "stacked"
                : "overlapping";
            Expect.AreEqual(expected, arrangement);
            Expect.AreEqual("", BrokenWords(Label, label.width), "Broken words");
            Expect.IsTrue(label.height >= Text.CalcHeight(Label, label.width), "Label's height");
            Rect[] parts = share == null ? [label, copyRect] : [label, copyRect, shareRect];
            Expect.IsTrue(
                parts.All(part => part.xMin >= rect.xMin - 0.01f && part.xMax <= rect.xMax + 0.01f),
                $"Everything is inside {rect}: {string.Join(", ", parts)}"
            );
        });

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
