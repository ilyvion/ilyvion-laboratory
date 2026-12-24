// ScribeFileUtility.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Helpers for saving data to, and loading it from, an arbitrary file with Scribe, outside of
/// the game's own save and load flow.
/// </summary>
[SinceVersion(0, 27, 0)]
public static class ScribeFileUtility
{
    /// <summary>
    /// Writes the file at <paramref name="path"/> with a root node named
    /// <paramref name="rootNodeName"/>, a meta header and whatever <paramref name="look"/> saves.
    /// The data is written to a temporary file next to it, which takes its place once it is
    /// complete. When saving fails, an existing file is left as it was, Scribe is stopped and the
    /// exception propagates.
    /// </summary>
    [SinceVersion(0, 27, 0)]
    public static void Save(string path, string rootNodeName, Action look)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(rootNodeName);
        ArgumentNullException.ThrowIfNull(look);

        var tempPath = path + TempExtension;
        try
        {
            WriteFile(tempPath, rootNodeName, look);
            if (File.Exists(path))
            {
                File.Replace(tempPath, path, destinationBackupFileName: null);
            }
            else
            {
                File.Move(tempPath, path);
            }
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
    }

    private const string TempExtension = ".tmp";

    private static void WriteFile(string path, string rootNodeName, Action look)
    {
        Scribe.saver.InitSaving(path, rootNodeName);
        try
        {
            ScribeMetaHeaderUtility.WriteMetaHeader();
            look();
            Scribe.saver.FinalizeSaving();
        }
        catch
        {
            Scribe.saver.ForceStop();
            throw;
        }
    }

    private static void TryDelete(string path)
    {
        // File.Delete throws when the file's folder doesn't exist.
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.LogWarning($"Could not delete the temporary file '{path}': {ex}");
        }
    }

    /// <summary>
    /// Reads the file at <paramref name="path"/>, skipping the meta header's checks, and runs
    /// whatever <paramref name="look"/> loads. When reading fails, Scribe is stopped with
    /// <see cref="Scribe.ForceStop"/> and the exception propagates.
    /// </summary>
    [SinceVersion(0, 27, 0)]
    public static void Load(string path, Action look)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(look);

        Scribe.loader.InitLoading(path);
        try
        {
            ScribeMetaHeaderUtility.LoadGameDataHeader(
                ScribeMetaHeaderUtility.ScribeHeaderMode.None,
                logVersionConflictWarning: true
            );
            look();
            Scribe.loader.FinalizeLoading();
        }
        catch
        {
            Scribe.ForceStop();
            throw;
        }
    }
}
