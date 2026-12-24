namespace ilyvion.Laboratory;

public static class CustomStreamScribeSaver
{
    internal static Action<ScribeSaver, Stream, string, bool>? initSavingWithCustomStream;

    /// <summary>
    /// Lets you do the equivalent of Scribe.saver.InitSaving() but with a custom
    /// Stream as the target instead of a file path.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The companion mod is not active or has not been loaded yet, or the game's code does not have
    /// the expected form, so it could not be adapted.
    /// </exception>
    public static void InitSaving(
        Stream saveStream,
        string documentElementName,
        bool useIndentation = true
    )
    {
        if (initSavingWithCustomStream == null)
        {
            throw Utils.MissingInitialization(nameof(CustomStreamScribeSaver));
        }
        initSavingWithCustomStream(Scribe.saver, saveStream, documentElementName, useIndentation);
    }
}
