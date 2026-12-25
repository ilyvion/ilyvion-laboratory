using System.Diagnostics;

namespace ilyvion.Laboratory;

/// <summary>
/// Runtime on/off switch for the debug log categories passed to this library's internal
/// [Conditional("DEBUG")] logging (e.g. MultiTickCoroutines' "Coroutines" category). Any
/// category name can be enabled or disabled; the library does not restrict this to a fixed
/// set. Enabling a category only has an effect when ilyvion.Laboratory itself was built with
/// DEBUG defined, since the underlying log calls are compiled out of release builds.
/// </summary>
[SinceVersion(0, 23, 0)]
public static class IlyvionDebugLogCategories
{
    private static readonly HashSet<string> enabledCategories = [];

    [SinceVersion(0, 23, 0)]
    public static void Enable(string category) => enabledCategories.Add(category);

    [SinceVersion(0, 23, 0)]
    public static void Disable(string category) => enabledCategories.Remove(category);

    [SinceVersion(0, 23, 0)]
    public static bool IsEnabled(string category) => enabledCategories.Contains(category);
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

    [Conditional("DEBUG")]
    public static void LogDebug(string message, string? category = null)
    {
        if (category == null || IlyvionDebugLogCategories.IsEnabled(category))
        {
            LogDevMessage(message);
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
