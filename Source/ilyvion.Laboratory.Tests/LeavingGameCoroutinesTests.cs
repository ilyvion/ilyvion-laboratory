// LeavingGameCoroutinesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using Verse.Profile;

namespace ilyvion.Laboratory.Tests;

// Regression guard: a game's coroutines were abandoned when the player left it, so their
// finally blocks never ran and their handles never completed.
[TestFixture(TestType.MainMenu)]
internal sealed class LeavingGameCoroutinesTests
{
    // Makes a game with nothing but a coroutine manager the current one while the action runs.
    internal static void WithGame(Action<MultiTickCoroutineManager> action)
    {
        var previousGame = Current.Game;
#if v1_7_OR_GREATER
        var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
#else
        var game = (Game)
            System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Game));
#endif
        MultiTickCoroutineManager manager = new(game);
        game.components = [manager];
        Current.Game = game;
        try
        {
            action(manager);
        }
        finally
        {
            Current.Game = previousGame;
        }
    }

    private static Coroutine NeverResumes(Action onDispose)
    {
        try
        {
            yield return new ResumeWhenTrue(() => false);
        }
        finally
        {
            onDispose();
        }
    }

    [Test]
    public static void LeavingWithoutAGameDoesNothing()
    {
        var previousGame = Current.Game;
        Current.Game = null;
        try
        {
            MultiTickCoroutineManager.Notify_LeavingCurrentGame();
        }
        finally
        {
            Current.Game = previousGame;
        }
    }

    // Calling these methods for real would change scenes in the middle of the test run, so the
    // prefix Harmony has registered is called directly.
    private static void ExpectPrefixCancelsCoroutinesUnlessSkipped(
        MethodInfo original,
        Type patchType
    ) =>
        WithGame(manager =>
        {
            var prefix = Harmony
                .GetPatchInfo(original)
                ?.Prefixes.Select(p => p.PatchMethod)
                .SingleOrDefault(m => m.DeclaringType == patchType);
            Expect.IsNotNull(prefix);

            var handle = MultiTickCoroutineManager.StartCoroutine(NeverResumes(() => { }));
            manager.GameComponentTick();

            _ = prefix?.Invoke(null, [false]);
            Expect.IsFalse(handle.IsCompleted);

            _ = prefix?.Invoke(null, [true]);
            Expect.IsTrue(handle.IsCancelled);
        });

    [Test]
    public static void GoingToTheMainMenuCancelsCoroutines() =>
        ExpectPrefixCancelsCoroutinesUnlessSkipped(
            AccessTools.Method(typeof(GenScene), nameof(GenScene.GoToMainMenu))!,
            typeof(Verse_GenScene_GoToMainMenu)
        );

    [Test]
    public static void LoadingASaveCancelsCoroutines() =>
        ExpectPrefixCancelsCoroutinesUnlessSkipped(
            AccessTools.Method(
                typeof(GameDataSaveLoader),
                nameof(GameDataSaveLoader.LoadGame),
                [typeof(string)]
            )!,
            typeof(Verse_GameDataSaveLoader_LoadGame)
        );

    // Saving and quitting to the main menu in commitment mode only calls this method.
    [Test]
    public static void ClearingAllMapsAndTheWorldCancelsCoroutines() =>
        WithGame(manager =>
        {
            var disposals = 0;
            var handle = MultiTickCoroutineManager.StartCoroutine(NeverResumes(() => disposals++));
            manager.GameComponentTick();

            MemoryUtility.ClearAllMapsAndWorld();

            Expect.AreEqual(1, disposals);
            Expect.IsTrue(handle.IsCancelled);
        });
}
