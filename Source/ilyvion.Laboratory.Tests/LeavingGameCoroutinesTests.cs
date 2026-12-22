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
    private const string CleanupFailedLog = "Disposing coroutine .* threw";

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
    [ErrorsAllowed(CleanupFailedLog)]
    public static void LeavingTheGameCancelsEveryCoroutineEvenWhenAFinallyBlockThrows() =>
        WithGame(manager =>
        {
            List<string> disposed = [];
            var first = MultiTickCoroutineManager.StartCoroutine(
                NeverResumes(() =>
                {
                    disposed.Add("first");
                    throw new InvalidOperationException("expected");
                })
            );
            var second = MultiTickCoroutineManager.StartCoroutine(
                NeverResumes(() => disposed.Add("second"))
            );
            manager.GameComponentTick();
            var notStarted = MultiTickCoroutineManager.StartCoroutine(NeverResumes(() => { }));

            MultiTickCoroutineManager.Notify_LeavingCurrentGame();
            MultiTickCoroutineManager.Notify_LeavingCurrentGame();

            Expect.AreEqual("first, second", string.Join(", ", disposed));
            Expect.IsTrue(first is { IsCompleted: true, IsCancelled: true });
            Expect.IsTrue(second is { IsCompleted: true, IsCancelled: true });
            Expect.IsTrue(notStarted is { IsCompleted: true, IsCancelled: true });
        });

    [Test]
    public static void LeavingTheGameCancelsPausedCoroutines() =>
        WithGame(manager =>
        {
            var disposals = 0;
            var handle = MultiTickCoroutineManager.StartCoroutine(NeverResumes(() => disposals++));
            manager.GameComponentTick();
            handle.Pause();

            MultiTickCoroutineManager.Notify_LeavingCurrentGame();

            Expect.AreEqual(1, disposals);
            Expect.IsTrue(handle is { IsCompleted: true, IsCancelled: true, IsPaused: false });
        });

    [Test]
    public static void CoroutinesStartedWhileLeavingTheGameAreCancelledAndNeverRun() =>
        WithGame(manager =>
        {
            var ran = false;
            CoroutineHandle? startedInFinally = null;

            Coroutine Runs()
            {
                ran = true;
                yield return ResumeImmediately.Singleton;
            }

            _ = MultiTickCoroutineManager.StartCoroutine(
                NeverResumes(() =>
                    startedInFinally = MultiTickCoroutineManager.StartCoroutine(Runs())
                )
            );
            manager.GameComponentTick();

            MultiTickCoroutineManager.Notify_LeavingCurrentGame();
            var startedAfterwards = MultiTickCoroutineManager.StartCoroutine(Runs());
            manager.GameComponentTick();

            Expect.IsTrue(startedInFinally is { IsCompleted: true, IsCancelled: true });
            Expect.IsTrue(startedAfterwards is { IsCompleted: true, IsCancelled: true });
            Expect.IsFalse(ran);
        });

    [Test]
    public static void ImmediateCompletionStillWorksWhileLeavingTheGame() =>
        WithGame(_ =>
        {
            var childFinished = false;

            Coroutine Child()
            {
                yield return ResumeImmediately.Singleton;
                childFinished = true;
            }

            Coroutine Parent()
            {
                yield return Child().ResumeWhenOtherCoroutineIsCompleted();
            }

            MultiTickCoroutineManager.Notify_LeavingCurrentGame();
            Parent().RunImmediatelyToCompletion(out var exceptions);

            Expect.IsNull(exceptions);
            Expect.IsTrue(childFinished);
        });

    [Test]
    public static void ACoroutineCanLeaveTheGameWhileTheManagerIsRunning() =>
        WithGame(manager =>
        {
            var disposals = 0;
            var laterRan = false;
            CoroutineHandle? startedAfterLeaving = null;

            Coroutine Leaves()
            {
                yield return ResumeImmediately.Singleton;
                MultiTickCoroutineManager.Notify_LeavingCurrentGame();
                startedAfterLeaving = MultiTickCoroutineManager.StartCoroutine(Later());
            }

            Coroutine Later()
            {
                yield return ResumeImmediately.Singleton;
                laterRan = true;
            }

            var earlier = MultiTickCoroutineManager.StartCoroutine(NeverResumes(() => disposals++));
            _ = MultiTickCoroutineManager.StartCoroutine(Leaves());
            var later = MultiTickCoroutineManager.StartCoroutine(Later());

            manager.GameComponentTick();
            manager.GameComponentTick();
            manager.GameComponentTick();

            Expect.AreEqual(1, disposals);
            Expect.IsFalse(laterRan);
            Expect.IsTrue(earlier is { IsCompleted: true, IsCancelled: true });
            Expect.IsTrue(later is { IsCompleted: true, IsCancelled: true });
            Expect.IsTrue(startedAfterLeaving is { IsCompleted: true, IsCancelled: true });
        });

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
            AccessTools.Method(typeof(GenScene), nameof(GenScene.GoToMainMenu)),
            typeof(Verse_GenScene_GoToMainMenu)
        );

    [Test]
    public static void LoadingASaveCancelsCoroutines() =>
        ExpectPrefixCancelsCoroutinesUnlessSkipped(
            AccessTools.Method(
                typeof(GameDataSaveLoader),
                nameof(GameDataSaveLoader.LoadGame),
                [typeof(string)]
            ),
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
