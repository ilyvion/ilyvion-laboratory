// QuitDetection.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
#if v1_7_OR_GREATER
using Waylith.UnityCompat;
#endif

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Tells <see cref="GameLifecycle"/> when RimWorld is closing, and saves the health report then.
/// </summary>
internal static class QuitDetection
{
    /// <summary>
    /// Starts listening. Can be called again, such as when the game makes the mod classes anew, and
    /// still only listens once.
    /// </summary>
    internal static void Start(Action<string> logError)
    {
#if v1_7_OR_GREATER
        // Application.quitting only comes from Application.Quit, so not when the player closes the
        // window. This comes in both cases.
        if (UnityRuntime.Current is not { App: { } app })
        {
            logError("Could not find out when the game closes: there is no UnityRuntime.");
            return;
        }
        app.ShuttingDown -= OnQuitting;
        app.ShuttingDown += OnQuitting;
#else
        _ = logError;
        Application.quitting -= OnQuitting;
        Application.quitting += OnQuitting;
#endif
    }

    private static void OnQuitting()
    {
        GameLifecycle.Notify_Quitting();
        // After the callbacks, so that the report has those that failed.
        if (SavedHealthReports.CanSave)
        {
            SavedHealthReports.Current?.SaveWhenQuitting();
        }
    }
}
