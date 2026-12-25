// MultiTickCoroutinesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

// The scheduling itself is tested without the game, in ilyvion.Laboratory.UnitTests. These tests
// cover the manager's connection to it.
[TestFixture(TestType.MainMenu)]
internal sealed class MultiTickCoroutinesTests
{
    private const string CoroutineFailedLog = "MoveNext caused exception on coroutine";

    private static Coroutine Throws(Exception exception)
    {
        yield return ResumeImmediately.Singleton;
        throw exception;
    }

    [Test]
    [WarningsAllowed(CoroutineFailedLog)]
    public static void ObsoleteImmediateCompletionOverloadsRunTheCoroutineWithoutThrowing()
    {
        var runs = 0;

        Coroutine CountsThenThrows()
        {
            yield return ResumeImmediately.Singleton;
            runs++;
            throw new InvalidOperationException("expected");
        }

#pragma warning disable CS0618 // Verifies the behavior existing callers get
        CountsThenThrows().RunImmediatelyToCompletion();
        MultiTickCoroutineManager.RunCoroutineImmediatelyToCompletion(CountsThenThrows());
#pragma warning restore CS0618

        Expect.AreEqual(2, runs);
    }

    [Test]
    [WarningsAllowed(CoroutineFailedLog)]
    public static void ImmediateCompletionReportsTheCoroutinesException()
    {
        InvalidOperationException failure = new("expected");

        MultiTickCoroutineManager.RunCoroutineImmediatelyToCompletion(
            Throws(failure),
            out var exceptions
        );

        Expect.IsTrue(exceptions is { Count: 1 } && exceptions[0] == failure);
    }

    [Test]
    [WarningsAllowed(CoroutineFailedLog)]
    public static void StartCoroutineRunsItOnTheGamesTicksWithTheGivenCallbacksAndName() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            InvalidOperationException failure = new("expected");
            List<string> events = [];

            var normal = MultiTickCoroutineManager.StartCoroutine(
                Throws(failure),
                () => events.Add("normal finished"),
                e => events.Add(e == failure ? "normal failed" : "wrong exception"),
                "normal"
            );
            var runsWhilePaused = MultiTickCoroutineManager.StartCoroutine(
                Throws(failure),
                true,
                () => events.Add("paused finished"),
                e => events.Add(e == failure ? "paused failed" : "wrong exception"),
                "paused"
            );
            manager.GameComponentTick();
            Expect.IsEmpty(events);
            manager.GameComponentTick();

            Expect.AreEqual(
                "normal failed, normal finished, paused failed, paused finished",
                string.Join(", ", events)
            );
            Expect.IsTrue(normal is { DebugHandle: "normal", RunsWhileGamePaused: false });
            Expect.IsTrue(runsWhilePaused is { DebugHandle: "paused", RunsWhileGamePaused: true });
        });

    [Test]
    [WarningsAllowed(CoroutineFailedLog)]
    public static void StartCoroutineWithAResultPassesOnItsArgumentsAndGivesTheResult() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            InvalidOperationException failure = new("expected");
            List<string> events = [];

            static Coroutine Gives(AnyBoxed<int> result, int value)
            {
                yield return ResumeImmediately.Singleton;
                result.Value = value;
            }

            var normal = MultiTickCoroutineManager.StartCoroutine<int>(
                result => Gives(result, 5),
                () => events.Add("normal finished"),
                debugHandle: "normal"
            );
            var runsWhilePaused = MultiTickCoroutineManager.StartCoroutine<int>(
                result => Gives(result, 6),
                true,
                () => events.Add("paused finished"),
                debugHandle: "paused"
            );
            _ = MultiTickCoroutineManager.StartCoroutine<int>(
                _ => Throws(failure),
                coroutineFailedCallback: _ => events.Add("normal failed")
            );
            _ = MultiTickCoroutineManager.StartCoroutine<int>(
                _ => Throws(failure),
                true,
                coroutineFailedCallback: _ => events.Add("paused failed")
            );
            manager.GameComponentTick();
            manager.GameComponentTick();

            Expect.AreEqual(
                "normal finished, paused finished, normal failed, paused failed",
                string.Join(", ", events)
            );
            Expect.AreEqual(5, normal.Result);
            Expect.AreEqual(6, runsWhilePaused.Result);
            Expect.IsTrue(normal is { DebugHandle: "normal", RunsWhileGamePaused: false });
            Expect.IsTrue(runsWhilePaused is { DebugHandle: "paused", RunsWhileGamePaused: true });
        });
}
