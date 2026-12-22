// ImmediateRunWaitingTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

// Regression guard: an immediate run that waited for a coroutine started outside it never stepped
// that coroutine, so it spun until it gave up.
[TestFixture(TestType.MainMenu)]
internal sealed class ImmediateRunWaitingTests
{
    private const string AbortedLog =
        @"RunCoroutineImmediatelyToCompletion aborted after \d+ iterations";
    private const string CoroutineFailedLog = "MoveNext caused exception on coroutine";

    private static Coroutine WaitsFor(CoroutineHandle handle, Action onResumed)
    {
        yield return handle.ResumeWhenOtherCoroutineIsCompleted();
        onResumed();
    }

    [Test]
    public static void CompletesAGameCoroutineAndTheCoroutinesItWaitsFor() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            List<string> events = [];

            Coroutine Grandchild()
            {
                yield return ResumeImmediately.Singleton;
                events.Add("grandchild");
            }

            Coroutine Child()
            {
                yield return Grandchild().ResumeWhenOtherCoroutineSucceeds();
                events.Add("child");
            }

            Coroutine Parent()
            {
                yield return Child().ResumeWhenOtherCoroutineIsCompleted();
                events.Add("parent");
            }

            var ticked = MultiTickCoroutineManager.StartCoroutine(
                Parent(),
                () => events.Add("finished")
            );
            manager.GameComponentTick();
            Expect.IsFalse(ticked.IsCompleted);

            WaitsFor(ticked, () => events.Add("waiter"))
                .RunImmediatelyToCompletion(out var exceptions);

            Expect.IsNull(exceptions);
            Expect.AreEqual(
                "grandchild, child, parent, finished, waiter",
                string.Join(", ", events)
            );

            // The completed coroutines are dropped from the game's list without running again.
            manager.GameComponentTick();
            manager.GameComponentTick();
            Expect.AreEqual(5, events.Count);
        });

    [Test]
    public static void OnlyRunsTheGameCoroutinesItWaitsFor() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var unrelatedRan = false;
            var backgroundRan = false;

            Coroutine Runs(Action onRun)
            {
                yield return ResumeImmediately.Singleton;
                onRun();
            }

            Coroutine StartsBackground()
            {
                yield return ResumeImmediately.Singleton;
                _ = MultiTickCoroutineManager.StartCoroutineWithoutParent(
                    Runs(() => backgroundRan = true)
                );
            }

            _ = MultiTickCoroutineManager.StartCoroutine(Runs(() => unrelatedRan = true));
            var awaited = MultiTickCoroutineManager.StartCoroutine(StartsBackground());

            WaitsFor(awaited, () => { }).RunImmediatelyToCompletion(out var exceptions);

            Expect.IsNull(exceptions);
            Expect.IsTrue(awaited.IsCompleted);
            Expect.IsFalse(unrelatedRan);
            Expect.IsFalse(backgroundRan);

            manager.GameComponentTick();
            manager.GameComponentTick();
            Expect.IsTrue(unrelatedRan);
            Expect.IsTrue(backgroundRan);
        });

    [Test]
    [WarningsAllowed(CoroutineFailedLog)]
    public static void ReportsTheExceptionOfAGameCoroutineItWaitsFor() =>
        LeavingGameCoroutinesTests.WithGame(_ =>
        {
            InvalidOperationException failure = new("expected");

            Coroutine Throws()
            {
                yield return ResumeImmediately.Singleton;
                throw failure;
            }

            var awaited = MultiTickCoroutineManager.StartCoroutine(Throws());

            WaitsFor(awaited, () => { }).RunImmediatelyToCompletion(out var exceptions);

            Expect.IsTrue(exceptions is { Count: 1 } && exceptions[0] == failure);
        });

    // The game's list is being processed when the immediate run steps a coroutine that is in it.
    [Test]
    public static void ARunInsideAGameCoroutineCompletesAnotherGameCoroutine() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var awaitedRuns = 0;
            var laterRuns = 0;
            var awaitedCompletedInRun = false;

            Coroutine Counts(Action count)
            {
                yield return ResumeImmediately.Singleton;
                yield return ResumeImmediately.Singleton;
                count();
            }

            var awaited = MultiTickCoroutineManager.StartCoroutine(Counts(() => awaitedRuns++));

            Coroutine RunsImmediately()
            {
                WaitsFor(awaited, () => { }).RunImmediatelyToCompletion(out _);
                awaitedCompletedInRun = awaited.IsCompleted;
                yield return ResumeImmediately.Singleton;
            }

            var runner = MultiTickCoroutineManager.StartCoroutine(RunsImmediately());
            var later = MultiTickCoroutineManager.StartCoroutine(Counts(() => laterRuns++));

            for (var i = 0; i < 4; i++)
            {
                manager.GameComponentTick();
            }

            Expect.IsTrue(awaitedCompletedInRun);
            Expect.AreEqual(1, awaitedRuns);
            Expect.AreEqual(1, laterRuns);
            Expect.IsTrue(runner.IsCompleted);
            Expect.IsTrue(later.IsCompleted);
        });

    [Test]
    public static void ANestedRunCompletesACoroutineOfTheOuterRun()
    {
        var runs = 0;
        var completedInNestedRun = false;

        Coroutine Counts()
        {
            yield return ResumeImmediately.Singleton;
            runs++;
        }

        Coroutine Outer()
        {
            var awaited = MultiTickCoroutineManager.StartCoroutine(Counts());
            WaitsFor(awaited, () => { }).RunImmediatelyToCompletion(out _);
            completedInNestedRun = awaited.IsCompleted;
            yield return ResumeImmediately.Singleton;
        }

        Outer().RunImmediatelyToCompletion(out var exceptions);

        Expect.IsNull(exceptions);
        Expect.IsTrue(completedInNestedRun);
        Expect.AreEqual(1, runs);
    }

    [Test]
    [ErrorsAllowed(AbortedLog)]
    public static void GivingUpLeavesTheGameCoroutinesRunning() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var canResume = false;
            var childFinished = false;
            var waiterResumed = false;

            Coroutine Child()
            {
                yield return new ResumeWhenTrue(() => canResume);
                childFinished = true;
            }

            Coroutine Parent()
            {
                yield return Child().ResumeWhenOtherCoroutineSucceeds();
            }

            var awaited = MultiTickCoroutineManager.StartCoroutine(Parent());

            WaitsFor(awaited, () => waiterResumed = true).RunImmediatelyToCompletion(out _);

            Expect.IsFalse(waiterResumed);
            Expect.IsFalse(awaited.IsCompleted);

            canResume = true;
            manager.GameComponentTick();
            manager.GameComponentTick();
            manager.GameComponentTick();
            Expect.IsTrue(childFinished);
            Expect.IsTrue(
                awaited is { IsCompleted: true, IsCancelled: false, HasException: false }
            );
        });

    // The coroutine can't continue until the run returns, so stepping it would end it early.
    [Test]
    [ErrorsAllowed(AbortedLog)]
    public static void WaitingForTheCoroutineThatStartedTheRunGivesUpWithoutEndingIt() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            CoroutineHandle? self = null;
            var finishedCalls = 0;
            var reachedEnd = false;

            Coroutine WaitsForItself()
            {
                WaitsFor(self!, () => { }).RunImmediatelyToCompletion(out _);
                yield return ResumeImmediately.Singleton;
                reachedEnd = true;
            }

            self = MultiTickCoroutineManager.StartCoroutine(
                WaitsForItself(),
                () => finishedCalls++
            );
            manager.GameComponentTick();
            manager.GameComponentTick();

            Expect.IsTrue(reachedEnd);
            Expect.AreEqual(1, finishedCalls);
        });

    [Test]
    [ErrorsAllowed(AbortedLog)]
    public static void WaitingForACoroutineInItsFinishedCallbackCallsTheCallbackOnce() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            CoroutineHandle? self = null;
            var finishedCalls = 0;

            static Coroutine Done()
            {
                yield return ResumeImmediately.Singleton;
            }

            self = MultiTickCoroutineManager.StartCoroutine(
                Done(),
                () =>
                {
                    if (++finishedCalls == 1)
                    {
                        WaitsFor(self!, () => { }).RunImmediatelyToCompletion(out _);
                    }
                }
            );
            manager.GameComponentTick();
            manager.GameComponentTick();

            Expect.AreEqual(1, finishedCalls);
            Expect.IsTrue(self.IsCompleted);
        });
}
