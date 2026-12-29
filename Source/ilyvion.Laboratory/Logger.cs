// Logger.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

using System.Text;

namespace ilyvion.Laboratory;

/// <summary>
/// Runtime on/off switch for categories of debug log messages, which are all off when the game
/// starts. In dev mode, the player can switch them in the mod health window. The library's own
/// category is "Coroutines", whose messages are only logged in dev mode. Mods can use any other
/// name for their own messages: <see cref="Register"/> it to have it listed in the window, and
/// check <see cref="IsEnabled"/> before logging. Only use this class from the main thread.
/// </summary>
[SinceVersion(0, 23, 0)]
public static class IlyvionDebugLogCategories
{
    /// <summary>What the coroutine scheduler does in each tick.</summary>
    internal const string Coroutines = "Coroutines";

    private static readonly HashSet<string> enabledCategories = [];
    private static readonly SortedSet<string> knownCategories = new(StringComparer.Ordinal)
    {
        Coroutines,
    };

    /// <summary>The categories that were registered or have been enabled, sorted by name.</summary>
    internal static IReadOnlyList<string> Known => [.. knownCategories];

    /// <summary>
    /// Lists <paramref name="category"/> in the mod health window, without enabling it.
    /// </summary>
    [SinceVersion(0, 36, 0)]
    public static void Register(string category)
    {
        ArgumentNullException.ThrowIfNull(category);
        _ = knownCategories.Add(category);
    }

    /// <summary>
    /// Enables <paramref name="category"/> until the game is closed, and lists it in the mod health
    /// window.
    /// </summary>
    [SinceVersion(0, 23, 0)]
    public static void Enable(string category)
    {
        _ = enabledCategories.Add(category);
        if (category != null)
        {
            Register(category);
        }
    }

    [SinceVersion(0, 23, 0)]
    public static void Disable(string category) => enabledCategories.Remove(category);

    // The scheduler asks several times per coroutine and tick, so this avoids hashing the name while
    // everything is off.
    [SinceVersion(0, 23, 0)]
    public static bool IsEnabled(string category) =>
        enabledCategories.Count > 0 && enabledCategories.Contains(category);
}

/// <summary>
/// The message of <see cref="Logger.LogDebug"/>. While the category is off, the compiler skips
/// building the message and evaluating the values in it.
/// </summary>
[InterpolatedStringHandler]
internal readonly ref struct DebugLogInterpolatedStringHandler
{
    private readonly StringBuilder? _message;

    public DebugLogInterpolatedStringHandler(
        int literalLength,
        int formattedCount,
        string category,
        out bool isEnabled
    )
    {
        isEnabled = IlyvionDebugLogCategories.IsEnabled(category) && Logger.IsInDevMode();
        _message = isEnabled ? new StringBuilder(literalLength + (formattedCount * 16)) : null;
    }

    public void AppendLiteral(string value) => _message!.Append(value);

    public void AppendFormatted<T>(T value) => _message!.Append(value);

    /// <summary>The message, or <see langword="null"/> while the category is off.</summary>
    public string? GetMessage() => _message?.ToString();
}

internal static class Logger
{
    public static void LogMessage(string msg) => Log.Message($"[ilyvion's Laboratory] {msg}");

    public static void LogDevMessage(string msg)
    {
        if (Prefs.DevMode)
        {
            Log.Message($"[ilyvion's Laboratory][DEV] {msg}");
        }
    }

    public static void LogVerbose(string msg)
    {
        if (Prefs.LogVerbose)
        {
            Log.Message($"[ilyvion's Laboratory][VERBOSE] {msg}");
        }
    }

    // A method of its own, so that code that calls it also runs without the game.
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool IsInDevMode() => Prefs.DevMode;

    /// <summary>
    /// Logs <paramref name="message"/> in dev mode while <paramref name="category"/> is enabled.
    /// </summary>
#pragma warning disable IDE0060 // The compiler passes category to the handler, which checks it.
    public static void LogDebug(
        string category,
        [InterpolatedStringHandlerArgument(nameof(category))]
            ref DebugLogInterpolatedStringHandler message
    )
#pragma warning restore IDE0060
    {
        if (message.GetMessage() is { } text)
        {
            LogDevMessage(text);
        }
    }

    // Tests that run without the game substitute these, since the game's log needs it.
    internal static Action<string> WarningOutput { get; set; } = WriteWarning;
    internal static Action<string> ErrorOutput { get; set; } = WriteError;

    internal static void ResetOutputs()
    {
        WarningOutput = WriteWarning;
        ErrorOutput = WriteError;
    }

    private static void WriteWarning(string msg) => Log.Warning(msg);

    private static void WriteError(string msg) => Log.Error(msg);

    public static void LogWarning(string msg) => WarningOutput($"[ilyvion's Laboratory] {msg}");

    public static void LogError(string msg) => ErrorOutput($"[ilyvion's Laboratory] {msg}");
}
