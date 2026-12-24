using ilyvion.Laboratory;
using ilyvion.Laboratory.Coroutines;
#if !v1_3 && !v1_4
using LudeonTK;
#endif

namespace ilyvion.LaboratoryMod;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
public static class DebugActions
#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member
{
    [IlyvionDebugAction(
        IlyvionDebugActionAttribute.IlyvionLaboratoryCategory,
        "Hot reload languages",
        displayPriority: 9999,
        allowedGameStates = AllowedGameStates.Entry
    )]
    private static void HotReloadLanguages() =>
        LongEventHandler.ExecuteWhenFinished(
            delegate
            {
                LanguageDatabase.Clear();
                LanguageDatabase.InitAllMetadata();
                GenLabel.ClearCache();
            }
        );

    [IlyvionDebugAction(
        IlyvionDebugActionAttribute.IlyvionLaboratoryCategory,
        "Hot reload languages",
        displayPriority: 9999,
        allowedGameStates = AllowedGameStates.Playing
    )]
#pragma warning disable IDE0051 // Used by reflection
    private static void HotReloadLanguagesPlaying() => HotReloadLanguages();

    [IlyvionDebugAction(
        IlyvionDebugActionAttribute.IlyvionLaboratoryCategory,
        "Show mod updates",
        allowedGameStates = AllowedGameStates.Entry
    )]
    private static void ShowModUpdates() => UpdateHistoryWindow.Open();

    [IlyvionDebugAction(
        IlyvionDebugActionAttribute.IlyvionLaboratoryCategory,
        "Show mod updates",
        allowedGameStates = AllowedGameStates.Playing
    )]
    private static void ShowModUpdatesPlaying() => ShowModUpdates();

    [IlyvionDebugAction(
        IlyvionDebugActionAttribute.IlyvionLaboratoryCategory,
        "List coroutines",
        allowedGameStates = AllowedGameStates.Playing
    )]
    private static void ListCoroutines() =>
        DebugTables.MakeTablesDialog(
            MultiTickCoroutineManager.GetCoroutineSnapshots(),
            new TableDataGetter<CoroutineSnapshot>("name", snapshot => snapshot.DebugHandle),
            new TableDataGetter<CoroutineSnapshot>(
                "started",
                snapshot => snapshot.IsStarted.ToStringCheckBlank()
            ),
            new TableDataGetter<CoroutineSnapshot>(
                "paused",
                snapshot => snapshot.IsPaused.ToStringCheckBlank()
            ),
            new TableDataGetter<CoroutineSnapshot>("waiting for", DescribeWait)
        );
#pragma warning restore IDE0051

    /// <summary>
    /// What the coroutine waits for: the name of another coroutine, or else the kind of resume
    /// condition, with the source of its predicate if it has one. Empty if it isn't waiting.
    /// </summary>
    internal static string DescribeWait(CoroutineSnapshot snapshot)
    {
        var description = snapshot.AwaitedDebugHandle ?? snapshot.ResumeConditionType?.Name ?? "";
        return snapshot.PredicateName == null
            ? description
            : $"{description} ({snapshot.PredicateName})";
    }
}
