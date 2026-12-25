// GamePausedCoroutinesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class GamePausedCoroutinesTests
{
    private static Coroutine Counts(Action count)
    {
        while (true)
        {
            count();
            yield return ResumeImmediately.Singleton;
        }
    }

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
}
