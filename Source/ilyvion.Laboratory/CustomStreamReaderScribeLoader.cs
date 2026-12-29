// CustomStreamReaderScribeLoader.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

[SinceVersion(0, 2, 0)]
public static class CustomStreamReaderScribeLoader
{
    internal static Action<ScribeLoader, StreamReader>? initLoadingWithCustomStreamReader;

    /// <summary>
    /// Lets you do the equivalent of Scribe.loader.InitLoading() but with a custom
    /// StreamReader as the source instead of a file path.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The companion mod is not active or has not been loaded yet, or the game's code does not have
    /// the expected form, so it could not be adapted.
    /// </exception>
    [SinceVersion(0, 2, 0)]
    public static void InitLoading(StreamReader loadStreamReader)
    {
        if (initLoadingWithCustomStreamReader == null)
        {
            throw Utils.MissingInitialization(nameof(CustomStreamReaderScribeLoader));
        }
        initLoadingWithCustomStreamReader(Scribe.loader, loadStreamReader);
    }
}
