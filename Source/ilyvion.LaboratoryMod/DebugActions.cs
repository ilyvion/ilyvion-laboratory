// DebugActions.cs
// Copyright (c) 2024–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.Coroutines;
using ilyvion.Laboratory.Extensions;
#if !v1_3 && !v1_4
using LudeonTK;
#endif

namespace ilyvion.LaboratoryMod;

internal static class DebugActions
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
        "Fake patch problems...",
        allowedGameStates = AllowedGameStates.Entry
    )]
    private static void FakeProblems() => FakePatchProblems.OpenMenu();

    [IlyvionDebugAction(
        IlyvionDebugActionAttribute.IlyvionLaboratoryCategory,
        "Fake patch problems...",
        allowedGameStates = AllowedGameStates.Playing
    )]
    private static void FakeProblemsPlaying() => FakeProblems();

    [IlyvionDebugAction(
        IlyvionDebugActionAttribute.IlyvionLaboratoryCategory,
        "List coroutines",
        allowedGameStates = AllowedGameStates.Playing
    )]
    private static void ListCoroutines() =>
        DebugTables.MakeTablesDialog(
            MultiTickCoroutineManager.GetCoroutineSnapshots(),
            CoroutineColumns
        );
#pragma warning restore IDE0051

    /// <summary>The columns of the table that 'List coroutines' shows.</summary>
    internal static TableDataGetter<CoroutineSnapshot>[] CoroutineColumns =>
        [
            new("name", snapshot => snapshot.DebugHandle),
            new("delayed call", snapshot => snapshot.IsDelayedCall.ToStringCheckBlank()),
            new("started", snapshot => snapshot.IsStarted.ToStringCheckBlank()),
            new("paused", snapshot => snapshot.IsPaused.ToStringCheckBlank()),
            new("waiting for", DescribeWait),
        ];

    /// <summary>
    /// What the coroutine waits for: the end of the delay of a delayed call, the name of another
    /// coroutine, or else the kind of resume condition, with the source of its predicate or the
    /// names of the coroutines it waits for if it has any. Empty if it isn't waiting.
    /// </summary>
    internal static string DescribeWait(CoroutineSnapshot snapshot)
    {
        if (CoroutinesHealthTab.IsWaitingForDelay(snapshot))
        {
            return "the delay to end";
        }
        if (snapshot.AwaitedDebugHandle is { } awaited)
        {
            return awaited;
        }
        var description = snapshot.ResumeConditionType is { } condition
            ? ReadableNameExtensions.GetReadableTypeName(condition)
            : "";
        var details = snapshot.PredicateName ?? string.Join(", ", snapshot.AwaitedDebugHandles);
        return details.Length == 0 ? description : $"{description} ({details})";
    }
}
