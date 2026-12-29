// ScribeFileUtility.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text;
using System.Xml;

namespace ilyvion.Laboratory;

/// <summary>
/// Helpers for saving data to, and loading it from, an arbitrary file or a string with Scribe,
/// outside of the game's own save and load flow.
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

        Save(path, rootNodeName, look, withMetaHeader: true);
    }

    /// <summary>
    /// Like <see cref="Save(string, string, Action)"/>, but the meta header can be left out. Only
    /// <see cref="LoadFromString"/> can load a file without one.
    /// </summary>
    internal static void Save(string path, string rootNodeName, Action look, bool withMetaHeader)
    {
        var tempPath = path + TempExtension;
        try
        {
            WriteFile(tempPath, rootNodeName, look, withMetaHeader);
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

    private static void WriteFile(
        string path,
        string rootNodeName,
        Action look,
        bool withMetaHeader
    )
    {
        Scribe.saver.InitSaving(path, rootNodeName);
        WriteAndFinalize(look, withMetaHeader);
    }

    private static void WriteAndFinalize(Action look, bool withMetaHeader)
    {
        try
        {
            if (withMetaHeader)
            {
                ScribeMetaHeaderUtility.WriteMetaHeader();
            }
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
        ReadAndFinalize(look, hasMetaHeader: true);
    }

    private static void ReadAndFinalize(Action look, bool hasMetaHeader)
    {
        try
        {
            if (hasMetaHeader)
            {
                ScribeMetaHeaderUtility.LoadGameDataHeader(
                    ScribeMetaHeaderUtility.ScribeHeaderMode.None,
                    logVersionConflictWarning: true
                );
            }
            look();
            Scribe.loader.FinalizeLoading();
        }
        catch
        {
            Scribe.ForceStop();
            throw;
        }
    }

    /// <summary>
    /// Returns XML text with a root node named <paramref name="rootNodeName"/>, a meta header and
    /// whatever <paramref name="look"/> saves, such as for copying it to the clipboard. When saving
    /// fails, Scribe is stopped and the exception propagates.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The companion mod is not active or has not been loaded yet, or the game's code does not have
    /// the expected form, so it could not be adapted.
    /// </exception>
    [SinceVersion(0, 37, 0)]
    public static string SaveToString(string rootNodeName, Action look, bool useIndentation = true)
    {
        ArgumentNullException.ThrowIfNull(rootNodeName);
        ArgumentNullException.ThrowIfNull(look);

        return SaveToString(rootNodeName, look, useIndentation, withMetaHeader: true);
    }

    /// <summary>
    /// Like <see cref="SaveToString(string, Action, bool)"/>, but the meta header, which lists the
    /// player's active mods, can be left out.
    /// </summary>
    internal static string SaveToString(
        string rootNodeName,
        Action look,
        bool useIndentation,
        bool withMetaHeader
    )
    {
        using var stream = new MemoryStream();
        CustomStreamScribeSaver.InitSaving(stream, rootNodeName, useIndentation);
        WriteAndFinalize(look, withMetaHeader);
        return Encoding.UTF8.GetString(stream.ToArray()).TrimStart(IgnoredLeadingCharacters);
    }

    /// <summary>
    /// Reads XML text such as <see cref="SaveToString(string, Action, bool)"/> returns, skipping the meta header's
    /// checks, and runs whatever <paramref name="look"/> loads. The text doesn't need to have a
    /// meta header. When reading fails, Scribe is stopped with <see cref="Scribe.ForceStop"/> and
    /// the exception propagates. Text that isn't valid XML also logs an error, which checking it
    /// with <see cref="HasRootNode"/> first avoids for text that is something else entirely.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The companion mod is not active or has not been loaded yet, or the game's code does not have
    /// the expected form, so it could not be adapted.
    /// </exception>
    [SinceVersion(0, 37, 0)]
    public static void LoadFromString(string text, Action look)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(look);

        var bytes = Encoding.UTF8.GetBytes(text.TrimStart(IgnoredLeadingCharacters));
        using var stream = new MemoryStream(bytes);
        using var reader = new StreamReader(stream);
        CustomStreamReaderScribeLoader.InitLoading(reader);
        // Without a meta header, LoadGameDataHeader warns that the data is from an unknown version.
        var hasMetaHeader =
            Scribe.loader.curXmlParent[ScribeMetaHeaderUtility.MetaNodeName] != null;
        ReadAndFinalize(look, hasMetaHeader);
    }

    /// <summary>
    /// Whether <paramref name="text"/> is XML whose root node is named
    /// <paramref name="rootNodeName"/>, such as to check that the clipboard holds the expected kind
    /// of data. Only the text up to the root node is read, so the rest can still be invalid. Never
    /// logs anything.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public static bool HasRootNode(string? text, string rootNodeName)
    {
        ArgumentNullException.ThrowIfNull(rootNodeName);

        var trimmed = text?.TrimStart(IgnoredLeadingCharacters);
        // Avoids an exception for most text that isn't XML.
        if (trimmed is not ['<', ..])
        {
            return false;
        }

        try
        {
            using var stringReader = new StringReader(trimmed);
            using var xmlReader = XmlReader.Create(stringReader);
            return xmlReader.MoveToContent() == XmlNodeType.Element
                && xmlReader.Name == rootNodeName;
        }
        catch (XmlException)
        {
            return false;
        }
    }

    // A byte order mark, or whitespace picked up when copying the text. An XML declaration must be
    // the very first thing in a document.
    private static readonly char[] IgnoredLeadingCharacters = ['\uFEFF', ' ', '\t', '\r', '\n'];
}
