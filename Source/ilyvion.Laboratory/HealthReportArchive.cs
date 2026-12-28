// HealthReportArchive.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// A health report from an earlier session of the game.
/// </summary>
/// <param name="SessionStart">When the game was started, in UTC.</param>
/// <param name="Text">The report.</param>
internal sealed record EarlierHealthReport(DateTime SessionStart, string Text);

/// <summary>
/// Keeps the latest <see cref="HealthReport"/> of each of the last few sessions of the game in a
/// folder, one file per session. Files with other names in the folder are left alone.
/// </summary>
/// <param name="folder">The folder, which is created when it is needed.</param>
/// <param name="sessionStart">When the current session started, in UTC.</param>
internal sealed class HealthReportArchive(string folder, DateTime sessionStart)
{
    /// <summary>How many sessions have a report, including the current one.</summary>
    internal const int MaxReports = 5;

    private const string Extension = ".md";
    private const string NameFormat = "yyyy-MM-dd'T'HH-mm-ss'Z'";

    // Always the same name, so that a crash while writing leaves at most one such file behind.
    private const string TempName = "unfinished.tmp";

    private readonly string _currentName = sessionStart.ToString(
        NameFormat,
        CultureInfo.InvariantCulture
    );

    /// <summary>
    /// Writes the report of the current session, in place of its previous one, and deletes those of
    /// the oldest sessions.
    /// </summary>
    internal void Write(string report)
    {
        _ = Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, _currentName + Extension);
        var tempPath = Path.Combine(folder, TempName);
        File.WriteAllText(tempPath, report);
        if (File.Exists(path))
        {
            File.Replace(tempPath, path, destinationBackupFileName: null);
        }
        else
        {
            File.Move(tempPath, path);
        }

        foreach (var (outdated, _) in FindEarlier().Skip(MaxReports - 1))
        {
            File.Delete(outdated);
        }
    }

    /// <summary>The reports of the earlier sessions, the latest first.</summary>
    internal List<EarlierHealthReport> ReadEarlier() =>
        [
            .. FindEarlier()
                .Select(file => new EarlierHealthReport(
                    file.SessionStart,
                    File.ReadAllText(file.Path)
                )),
        ];

    private List<(string Path, DateTime SessionStart)> FindEarlier()
    {
        List<(string Path, DateTime SessionStart)> found = [];
        if (!Directory.Exists(folder))
        {
            return found;
        }
        foreach (var path in Directory.GetFiles(folder, "*" + Extension))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            if (
                name != _currentName
                && DateTime.TryParseExact(
                    name,
                    NameFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var start
                )
            )
            {
                found.Add((path, start));
            }
        }
        return [.. found.OrderByDescending(file => file.SessionStart)];
    }
}
