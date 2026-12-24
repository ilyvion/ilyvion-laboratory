// GamePausedCoroutinesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class GamePausedCoroutinesTests
{
    private const float StepInterval = MultiTickCoroutineManager.PausedStepInterval;

    [TearDown]
    public static void TearDown() => CacheClock.ResetCurrentTick();

    private static Coroutine Counts(Action count)
    {
        while (true)
        {
            count();
            yield return ResumeImmediately.Singleton;
        }
    }

    // Goes through frames that each last exactly as long as a step.
    private static void UpdatePaused(MultiTickCoroutineManager manager, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            manager.Update(isGamePaused: true, StepInterval);
        }
    }

    [Test]
    public static void OnlyCoroutinesThatOptedInRunWhileTheGameIsPaused() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var normalCount = 0;
            var optedInCount = 0;
            var normal = MultiTickCoroutineManager.StartCoroutine(Counts(() => normalCount++));
            var optedIn = MultiTickCoroutineManager.StartCoroutine(
                Counts(() => optedInCount++),
                runWhileGamePaused: true
            );
            Expect.IsFalse(normal.RunsWhileGamePaused);
            Expect.IsTrue(optedIn.RunsWhileGamePaused);

            UpdatePaused(manager, 3);
            Expect.AreEqual(0, normalCount);
            Expect.AreEqual(3, optedInCount);

            manager.GameComponentTick();
            Expect.AreEqual(1, normalCount);
            Expect.AreEqual(4, optedInCount);
        });

    [Test]
    public static void UpdatesDoNotRunCoroutinesWhileTheGameIsNotPaused() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var count = 0;
            _ = MultiTickCoroutineManager.StartCoroutine(
                Counts(() => count++),
                runWhileGamePaused: true
            );

            for (var i = 0; i < 5; i++)
            {
                manager.Update(isGamePaused: false, StepInterval);
            }

            Expect.AreEqual(0, count);
        });

    [Test]
    public static void TheGamesUpdateRunsCoroutinesWhileItsTickManagerIsPaused() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            // The CurTimeSpeed property can't be set without a world.
            Current.Game.tickManager = new() { curTimeSpeed = TimeSpeed.Paused };
            var count = 0;
            _ = MultiTickCoroutineManager.StartCoroutine(
                Counts(() => count++),
                runWhileGamePaused: true
            );

            // The time per call is that of the test's own frame.
            for (var i = 0; i < 1000 && count == 0; i++)
            {
                manager.GameComponentUpdate();
            }

            Expect.AreEqual(1, count);
        });

    [Test]
    public static void ShortFramesDoNotRunCoroutinesMoreOftenWhilePaused() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var count = 0;
            _ = MultiTickCoroutineManager.StartCoroutine(
                Counts(() => count++),
                runWhileGamePaused: true
            );

            for (var i = 0; i < 40; i++)
            {
                manager.Update(isGamePaused: true, StepInterval / 4f);
            }

            Expect.AreEqual(10, count);
        });

    [Test]
    public static void ALongFrameIsNotFollowedByABurstWhilePaused() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var count = 0;
            _ = MultiTickCoroutineManager.StartCoroutine(
                Counts(() => count++),
                runWhileGamePaused: true
            );

            manager.Update(isGamePaused: true, 10f);
            Expect.AreEqual(1, count);

            for (var i = 0; i < 20; i++)
            {
                manager.Update(isGamePaused: true, 0f);
            }
            Expect.AreEqual(2, count);
        });

    [Test]
    public static void PausingTheGameDoesNotCheckTheResumeConditionsOfOtherCoroutines() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var checks = 0;

            Coroutine Waits()
            {
                yield return new ResumeWhenTrue(() =>
                {
                    checks++;
                    return false;
                });
            }

            _ = MultiTickCoroutineManager.StartCoroutine(Waits());
            // Something has to run for the list to be processed at all.
            _ = MultiTickCoroutineManager.StartCoroutine(
                Counts(() => { }),
                runWhileGamePaused: true
            );
            manager.GameComponentTick();
            UpdatePaused(manager, 3);
            Expect.AreEqual(0, checks);

            manager.GameComponentTick();
            Expect.AreEqual(1, checks);
        });

    [Test]
    public static void CoroutinesStartedByOneThatOptedInRunWhileTheGameIsPausedToo() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            CoroutineHandle? child = null;

            static Coroutine Child()
            {
                yield return new ResumeAfterTicks(2);
            }

            Coroutine Parent()
            {
                child = MultiTickCoroutineManager.StartCoroutine(Child());
                yield return child.ResumeWhenOtherCoroutineIsCompleted();
            }

            var parent = MultiTickCoroutineManager.StartCoroutine(
                Parent(),
                runWhileGamePaused: true
            );
            UpdatePaused(manager, 10);

            Expect.IsTrue(child is { RunsWhileGamePaused: true, IsCompleted: true });
            Expect.IsTrue(parent.IsCompleted);
        });

    [Test]
    public static void ACoroutinePausedThroughItsHandleStaysPausedWhileTheGameIsPaused() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var count = 0;
            var handle = MultiTickCoroutineManager.StartCoroutine(
                Counts(() => count++),
                runWhileGamePaused: true
            );
            handle.Pause();
            UpdatePaused(manager, 3);
            Expect.AreEqual(0, count);

            handle.Unpause();
            UpdatePaused(manager, 1);
            Expect.AreEqual(1, count);
        });

    [Test]
    public static void MultiTickCachedValueUpdatesWhileTheGameIsPausedOnlyWhenOptedIn() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            CacheClock.CurrentTick = () => 0;

            static Coroutine Updater(AnyBoxed<int> result)
            {
                yield return ResumeImmediately.Singleton;
                result.Value = 7;
            }

            MultiTickCachedValue<int> normal = new(42, Updater);
            MultiTickCachedValue<int> optedIn = new(42, Updater) { UpdateWhileGamePaused = true };
            _ = normal.DoUpdateIfNeeded();
            _ = optedIn.DoUpdateIfNeeded();

            UpdatePaused(manager, 10);
            Expect.AreEqual(42, normal.Value);
            Expect.AreEqual(7, optedIn.Value);

            for (var i = 0; i < 10; i++)
            {
                manager.GameComponentTick();
            }
            Expect.AreEqual(7, normal.Value);
        });
}
