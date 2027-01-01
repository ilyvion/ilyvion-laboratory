// SavedHealthReports.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Saves the health report while the game runs and when it closes, whenever a mod has a new problem,
/// so that there is still one after the game has crashed or was restarted. A known problem that
/// happened again is enough when the game closes, and every few minutes while it runs. Sessions have
/// no report if they have no problems, or only ones that were there from the start and are in the
/// latest earlier report.
/// </summary>
/// <param name="archive">Where the reports are kept.</param>
/// <param name="guard">Turns the saving off if it keeps failing.</param>
internal sealed class SavedHealthReports(HealthReportArchive archive, FailureGuard guard)
{
    private readonly HealthReportSchedule _schedule = new();
    private bool _checkedStartupProblems;

    /// <summary>
    /// The reports of the running game. Tests substitute their own, or <see langword="null"/> for
    /// none.
    /// </summary>
    internal static SavedHealthReports? Current { get; set; }

    /// <summary>
    /// Starts saving reports. Does nothing if that has been done since the game was started.
    /// </summary>
    internal static void Start(Action<string> logError) =>
        Current ??= new SavedHealthReports(
            new HealthReportArchive(
                Path.Combine(
                    GenFilePaths.SaveDataFolderPath,
                    "ilyvion.Laboratory",
                    "HealthReports"
                ),
                DateTime.UtcNow
            ),
            new FailureGuard("Saving health reports", logError)
        );

    /// <summary>
    /// Whether the game has loaded its defs and isn't loading anything, so that a report can be made.
    /// </summary>
    internal static bool CanSave => PlayDataLoader.Loaded && !LongEventHandler.AnyEventNowOrWaiting;

    /// <summary>
    /// Saves the report if it is time to. Must be called on the main thread, and only if
    /// <see cref="CanSave"/>.
    /// </summary>
    /// <param name="now">The current time in seconds.</param>
    internal void Update(float now) => SaveIf(() => IsDue(now));

    /// <summary>
    /// Saves the report if there is a problem that isn't saved yet or a known one happened again,
    /// without waiting for more. Must be called on the main thread when the game is closing, and only
    /// if <see cref="CanSave"/>. Doesn't throw.
    /// </summary>
    internal void SaveWhenQuitting() =>
        SaveIf(() =>
            _schedule.IsDueWhenQuitting(
                DiagnosticsRegistry.Current.ProblemVersion,
                DiagnosticsRegistry.Current.LastRecordingNumber
            )
        );

    private void SaveIf(Func<bool> isDue)
    {
        // A report made while there are made-up problems would have those.
        if (!guard.ShouldRun || FakePatchProblems.Shown != null)
        {
            return;
        }

        try
        {
            if (isDue())
            {
                archive.Write(
                    SavedAt(DateTime.UtcNow) + RunningHealthReport.Create(RunningModHealth.GetAll())
                );
            }
        }
#pragma warning disable CA1031 // Do not catch general exception types - this must not stop the game's update or keep it from closing
        catch (Exception e)
#pragma warning restore CA1031
        {
            guard.Fail(e);
        }
    }

    private bool IsDue(float now)
    {
        var problemVersion = DiagnosticsRegistry.Current.ProblemVersion;
        if (_schedule.IsDue(problemVersion, DiagnosticsRegistry.Current.LastRecordingNumber, now))
        {
            return true;
        }
        if (_checkedStartupProblems)
        {
            return false;
        }
        _checkedStartupProblems = true;
        // The report that is saved soon for a recorded problem has the others too.
        return problemVersion == 0 && HasNewStartupProblems();
    }

    /// <summary>
    /// Whether there are problems from the start of the game that the latest report of an earlier
    /// session doesn't have. They come back in every session, so saving them each time would push
    /// out the reports with other problems.
    /// </summary>
    private bool HasNewStartupProblems()
    {
        var problems = RunningModHealth.GetStartupProblems();
        if (problems.Count == 0)
        {
            return false;
        }
        var earlier = ReadEarlier();
        return earlier.Count == 0 || !RunningHealthReport.ListsAll(earlier[0].Text, problems);
    }

    /// <summary>The text above a saved report, which says when it was saved.</summary>
    private static string SavedAt(DateTime utcNow)
    {
        var time = utcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        return $"Saved automatically while the game was running, at {time} UTC.\n\n";
    }

    /// <summary>
    /// The reports of the earlier sessions, the latest first, or none if they can't be read.
    /// </summary>
    internal IReadOnlyList<EarlierHealthReport> ReadEarlier()
    {
        try
        {
            return archive.ReadEarlier();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            IlyvionsLaboratoryMod._mod.LogWarning(
                $"Could not read the health reports of earlier sessions: {e}"
            );
            return [];
        }
    }
}
