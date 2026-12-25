// ImmediateRunWaitingTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

// Regression guard: an immediate run that waited for a coroutine started outside it never stepped
// that coroutine, so it spun until it gave up.
public sealed class ImmediateRunWaitingTests : CoroutineTestBase
{
    private const string AbortedLog =
        @"RunCoroutineImmediatelyToCompletion aborted after \d+ iterations";
    private const string CoroutineFailedLog = "MoveNext caused exception on coroutine";

    private static Coroutine WaitsFor(CoroutineHandle handle, Action onResumed)
    {
        yield return handle.ResumeWhenOtherCoroutineIsCompleted();
        onResumed();
    }

    [Fact]
    public void CompletesAGameCoroutineAndTheCoroutinesItWaitsFor() =>
        WithScheduler(scheduler =>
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

            var ticked = CoroutineScheduler.StartCoroutine(Parent(), () => events.Add("finished"));
            scheduler.Tick();
            Assert.False(ticked.IsCompleted);

            WaitsFor(ticked, () => events.Add("waiter"))
                .RunImmediatelyToCompletion(out var exceptions);

            Assert.Null(exceptions);
            Assert.Equal("grandchild, child, parent, finished, waiter", string.Join(", ", events));

            // The completed coroutines are dropped from the game's list without running again.
            scheduler.Tick();
            scheduler.Tick();
            Assert.Equal(5, events.Count);
        });

    [Fact]
    public void OnlyRunsTheGameCoroutinesItWaitsFor() =>
        WithScheduler(scheduler =>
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
                _ = CoroutineScheduler.StartCoroutineWithoutParent(
                    Runs(() => backgroundRan = true)
                );
            }

            _ = CoroutineScheduler.StartCoroutine(Runs(() => unrelatedRan = true));
            var awaited = CoroutineScheduler.StartCoroutine(StartsBackground());

            WaitsFor(awaited, () => { }).RunImmediatelyToCompletion(out var exceptions);

            Assert.Null(exceptions);
            Assert.True(awaited.IsCompleted);
            Assert.False(unrelatedRan);
            Assert.False(backgroundRan);

            scheduler.Tick();
            scheduler.Tick();
            Assert.True(unrelatedRan);
            Assert.True(backgroundRan);
        });

    [Fact]
    public void StopsRunningAGameCoroutineOnceNothingWaitsForIt() =>
        WithScheduler(_ =>
        {
            var count = 0;
            var countWhenCancelled = 0;

            Coroutine Counts()
            {
                while (true)
                {
                    count++;
                    yield return ResumeImmediately.Singleton;
                }
            }

            var awaited = CoroutineScheduler.StartCoroutine(Counts());

            Coroutine Root()
            {
                var waiter = CoroutineScheduler.StartCoroutine(WaitsFor(awaited, () => { }));
                yield return new ResumeWhenTrue(() => count >= 3);
                waiter.Cancel();
                countWhenCancelled = count;
                yield return new ResumeAfterTicks(20);
            }

            Root().RunImmediatelyToCompletion(out var exceptions);

            Assert.Null(exceptions);
            Assert.False(awaited.IsCompleted);
            // It is still run in the tick in which the waiting coroutine is cancelled.
            Assert.InRange(count, countWhenCancelled, countWhenCancelled + 1);
        });

    [Fact]
    [WarningsExpected(CoroutineFailedLog)]
    public void ReportsTheExceptionOfAGameCoroutineItWaitsFor() =>
        WithScheduler(_ =>
        {
            InvalidOperationException failure = new("expected");

            Coroutine Throws()
            {
                yield return ResumeImmediately.Singleton;
                throw failure;
            }

            var awaited = CoroutineScheduler.StartCoroutine(Throws());

            WaitsFor(awaited, () => { }).RunImmediatelyToCompletion(out var exceptions);

            Assert.True(exceptions is { Count: 1 } && exceptions[0] == failure);
        });

    // The game's list is being processed when the immediate run steps a coroutine that is in it.
    [Fact]
    public void ARunInsideAGameCoroutineCompletesAnotherGameCoroutine() =>
        WithScheduler(scheduler =>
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

            var awaited = CoroutineScheduler.StartCoroutine(Counts(() => awaitedRuns++));

            Coroutine RunsImmediately()
            {
                WaitsFor(awaited, () => { }).RunImmediatelyToCompletion(out _);
                awaitedCompletedInRun = awaited.IsCompleted;
                yield return ResumeImmediately.Singleton;
            }

            var runner = CoroutineScheduler.StartCoroutine(RunsImmediately());
            var later = CoroutineScheduler.StartCoroutine(Counts(() => laterRuns++));

            for (var i = 0; i < 4; i++)
            {
                scheduler.Tick();
            }

            Assert.True(awaitedCompletedInRun);
            Assert.Equal(1, awaitedRuns);
            Assert.Equal(1, laterRuns);
            Assert.True(runner.IsCompleted);
            Assert.True(later.IsCompleted);
        });

    [Fact]
    public void ANestedRunCompletesACoroutineOfTheOuterRun()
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
            var awaited = CoroutineScheduler.StartCoroutine(Counts());
            WaitsFor(awaited, () => { }).RunImmediatelyToCompletion(out _);
            completedInNestedRun = awaited.IsCompleted;
            yield return ResumeImmediately.Singleton;
        }

        Outer().RunImmediatelyToCompletion(out var exceptions);

        Assert.Null(exceptions);
        Assert.True(completedInNestedRun);
        Assert.Equal(1, runs);
    }

    [Fact]
    [ErrorsExpected(AbortedLog)]
    public void GivingUpLeavesTheGameCoroutinesRunning() =>
        WithScheduler(scheduler =>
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

            var awaited = CoroutineScheduler.StartCoroutine(Parent());

            WaitsFor(awaited, () => waiterResumed = true).RunImmediatelyToCompletion(out _);

            Assert.False(waiterResumed);
            Assert.False(awaited.IsCompleted);

            canResume = true;
            scheduler.Tick();
            scheduler.Tick();
            scheduler.Tick();
            Assert.True(childFinished);
            Assert.True(awaited is { IsCompleted: true, IsCancelled: false, HasException: false });
        });

    // The coroutine can't continue until the run returns, so stepping it would end it early.
    [Fact]
    [ErrorsExpected(AbortedLog)]
    public void WaitingForTheCoroutineThatStartedTheRunGivesUpWithoutEndingIt() =>
        WithScheduler(scheduler =>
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

            self = CoroutineScheduler.StartCoroutine(WaitsForItself(), () => finishedCalls++);
            scheduler.Tick();
            scheduler.Tick();

            Assert.True(reachedEnd);
            Assert.Equal(1, finishedCalls);
        });

    [Fact]
    [ErrorsExpected(AbortedLog)]
    public void WaitingForACoroutineInItsFinishedCallbackCallsTheCallbackOnce() =>
        WithScheduler(scheduler =>
        {
            CoroutineHandle? self = null;
            var finishedCalls = 0;

            static Coroutine Done()
            {
                yield return ResumeImmediately.Singleton;
            }

            self = CoroutineScheduler.StartCoroutine(
                Done(),
                () =>
                {
                    if (++finishedCalls == 1)
                    {
                        WaitsFor(self!, () => { }).RunImmediatelyToCompletion(out _);
                    }
                }
            );
            scheduler.Tick();
            scheduler.Tick();

            Assert.Equal(1, finishedCalls);
            Assert.True(self.IsCompleted);
        });
}
