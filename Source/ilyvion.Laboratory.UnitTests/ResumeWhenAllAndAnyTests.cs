// ResumeWhenAllAndAnyTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class ResumeWhenAllAndAnyTests : CoroutineTestBase
{
    private const string CoroutineFailedLog = "MoveNext caused exception on coroutine";
    private const string ResumeConditionFailedLog =
        "The resume condition of coroutine .* threw an exception";

    // Only matches giving up early, not after running out of iterations.
    private const string AbortedOnPausedLog =
        "RunCoroutineImmediatelyToCompletion aborted because nothing it runs can continue";

    private static Coroutine EndsAfter(int ticks, Exception? failure = null)
    {
        yield return new ResumeAfterTicks(ticks);
        if (failure != null)
        {
            throw failure;
        }
    }

    private static Coroutine Counts(Action count)
    {
        while (true)
        {
            count();
            yield return ResumeImmediately.Singleton;
        }
    }

    private static Coroutine WaitsFor(IResumeCondition condition, Action onResumed)
    {
        yield return condition;
        onResumed();
    }

    private static void TickUntilCompleted(CoroutineScheduler scheduler, CoroutineHandle handle)
    {
        for (var i = 0; i < 100 && !handle.IsCompleted; i++)
        {
            scheduler.Tick();
        }
        Assert.True(handle.IsCompleted);
    }

    [Fact]
    public void AllResumesOnceEveryCoroutineHasFinished() =>
        WithScheduler(scheduler =>
        {
            var resumed = false;
            var quick = CoroutineScheduler.StartCoroutine(EndsAfter(1));
            var slow = CoroutineScheduler.StartCoroutine(EndsAfter(5));
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(new ResumeWhenAll(quick, slow), () => resumed = true)
            );

            TickUntilCompleted(scheduler, quick);
            scheduler.Tick();
            Assert.False(waiter.IsCompleted);

            TickUntilCompleted(scheduler, slow);
            TickUntilCompleted(scheduler, waiter);
            Assert.True(resumed);
        });

    [Fact]
    public void AllResumesWhenThereIsNothingToWaitFor()
    {
        var resumed = false;

        WaitsFor(new ResumeWhenAll(), () => resumed = true)
            .RunImmediatelyToCompletion(out var exceptions);

        Assert.True(resumed);
        Assert.Null(exceptions);
    }

    [Fact]
    [WarningsExpected(CoroutineFailedLog, ResumeConditionFailedLog)]
    public void AllFailsWithTheFirstGivenFailureOnceEveryCoroutineHasEnded() =>
        WithScheduler(scheduler =>
        {
            InvalidOperationException lateFailure = new("late");
            InvalidOperationException earlyFailure = new("early");
            var resumed = false;
            var slow = CoroutineScheduler.StartCoroutine(EndsAfter(8));
            var late = CoroutineScheduler.StartCoroutine(EndsAfter(4, lateFailure));
            var early = CoroutineScheduler.StartCoroutine(EndsAfter(1, earlyFailure));
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(new ResumeWhenAll(slow, late, early), () => resumed = true)
            );

            TickUntilCompleted(scheduler, late);
            Assert.True(early.IsCompleted);
            scheduler.Tick();
            Assert.False(waiter.IsCompleted);

            TickUntilCompleted(scheduler, slow);
            TickUntilCompleted(scheduler, waiter);
            Assert.False(resumed);
            Assert.Same(lateFailure, waiter.Exception);
        });

    [Fact]
    [WarningsExpected(ResumeConditionFailedLog)]
    public void AllFailsWhenACoroutineIsCancelled() =>
        WithScheduler(scheduler =>
        {
            var finishes = CoroutineScheduler.StartCoroutine(EndsAfter(1));
            var cancelled = CoroutineScheduler.StartCoroutine(EndsAfter(1));
            cancelled.Cancel();
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(new ResumeWhenAll(finishes, cancelled), () => { })
            );

            TickUntilCompleted(scheduler, waiter);

            Assert.True(finishes.IsCompleted);
            _ = Assert.IsType<OperationCanceledException>(waiter.Exception);
        });

    [Fact]
    public void AnyResumesOnceOneHasFinishedAndLeavesTheOthersRunning() =>
        WithScheduler(scheduler =>
        {
            var resumed = false;
            var slow = CoroutineScheduler.StartCoroutine(EndsAfter(10));
            var quick = CoroutineScheduler.StartCoroutine(EndsAfter(2));
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(new ResumeWhenAny(slow, quick), () => resumed = true)
            );

            scheduler.Tick();
            Assert.False(waiter.IsCompleted);

            TickUntilCompleted(scheduler, waiter);
            Assert.True(resumed);
            Assert.True(quick.IsCompleted);
            Assert.False(slow.IsCompleted);

            TickUntilCompleted(scheduler, slow);
            Assert.False(slow.IsCancelled);
        });

    [Fact]
    [WarningsExpected(CoroutineFailedLog, ResumeConditionFailedLog)]
    public void AnyFailsWhenTheFirstToEndFailed() =>
        WithScheduler(scheduler =>
        {
            InvalidOperationException failure = new("expected");
            var resumed = false;
            var slow = CoroutineScheduler.StartCoroutine(EndsAfter(10));
            var fails = CoroutineScheduler.StartCoroutine(EndsAfter(1, failure));
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(new ResumeWhenAny(slow, fails), () => resumed = true)
            );

            TickUntilCompleted(scheduler, waiter);

            Assert.False(resumed);
            Assert.Same(failure, waiter.Exception);
            Assert.False(slow.IsCompleted);
        });

    [Fact]
    [WarningsExpected(ResumeConditionFailedLog)]
    public void AnyFailsWhenTheFirstToEndWasCancelled() =>
        WithScheduler(scheduler =>
        {
            var slow = CoroutineScheduler.StartCoroutine(EndsAfter(10));
            var cancelled = CoroutineScheduler.StartCoroutine(EndsAfter(10));
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(new ResumeWhenAny(slow, cancelled), () => { })
            );
            scheduler.Tick();
            cancelled.Cancel();

            TickUntilCompleted(scheduler, waiter);

            _ = Assert.IsType<OperationCanceledException>(waiter.Exception);
            Assert.False(slow.IsCompleted);
        });

    // The waiting coroutine doesn't check its condition while it is paused, so both have ended by
    // the time it does.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [WarningsExpected(CoroutineFailedLog)]
    public void AnyGoesByWhichCoroutineEndedFirstAndNotByTheGivenOrder(bool failingFirst) =>
        WithScheduler(scheduler =>
        {
            var resumed = false;
            var fails = CoroutineScheduler.StartCoroutine(
                EndsAfter(5, new InvalidOperationException("expected"))
            );
            var finishes = CoroutineScheduler.StartCoroutine(EndsAfter(1));
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(
                    failingFirst
                        ? new ResumeWhenAny(fails, finishes)
                        : new ResumeWhenAny(finishes, fails),
                    () => resumed = true
                )
            );
            scheduler.Tick();
            waiter.Pause();
            TickUntilCompleted(scheduler, fails);
            // Cancelling a coroutine that has ended doesn't change when it ended.
            finishes.Cancel();
            waiter.Unpause();

            TickUntilCompleted(scheduler, waiter);

            Assert.True(resumed);
            Assert.Null(waiter.Exception);
        });

    [Fact]
    public void InvalidHandlesAreRejected()
    {
        _ = Assert.Throws<ArgumentNullException>(
            "handles",
            () => new ResumeWhenAll((IEnumerable<CoroutineHandle>)null!)
        );
        _ = Assert.Throws<ArgumentNullException>(
            "handles",
            () => new ResumeWhenAny((IEnumerable<CoroutineHandle>)null!)
        );
        _ = Assert.Throws<ArgumentException>("handles", () => new ResumeWhenAll([null!]));
        _ = Assert.Throws<ArgumentException>("handles", () => new ResumeWhenAny([null!]));
        _ = Assert.Throws<ArgumentException>("handles", () => new ResumeWhenAny());
    }

    [Fact]
    public void AnImmediateRunCompletesEveryGameCoroutineThatAllWaitsFor() =>
        WithScheduler(_ =>
        {
            var resumed = false;
            var first = CoroutineScheduler.StartCoroutine(EndsAfter(1));
            var second = CoroutineScheduler.StartCoroutine(EndsAfter(5));

            WaitsFor(new ResumeWhenAll(first, second), () => resumed = true)
                .RunImmediatelyToCompletion(out var exceptions);

            Assert.Null(exceptions);
            Assert.True(resumed);
            Assert.True(first.IsCompleted);
            Assert.True(second.IsCompleted);
        });

    [Fact]
    public void AnImmediateRunLeavesTheOtherGameCoroutinesOnceAnyHasFinished() =>
        WithScheduler(scheduler =>
        {
            var count = 0;
            var countWhenResumed = 0;
            var endless = CoroutineScheduler.StartCoroutine(Counts(() => count++));
            var quick = CoroutineScheduler.StartCoroutine(EndsAfter(3));

            Coroutine Root()
            {
                yield return new ResumeWhenAny(endless, quick);
                countWhenResumed = count;
                yield return new ResumeAfterTicks(20);
            }

            Root().RunImmediatelyToCompletion(out var exceptions);

            Assert.Null(exceptions);
            Assert.True(quick.IsCompleted);
            Assert.True(countWhenResumed > 0);
            Assert.Equal(countWhenResumed, count);

            scheduler.Tick();
            Assert.Equal(countWhenResumed + 1, count);
        });

    [Fact]
    [ErrorsExpected(AbortedOnPausedLog)]
    public void AnImmediateRunGivesUpAtOnceWhenAllWaitsForAPausedCoroutine() =>
        WithScheduler(_ =>
        {
            var resumed = false;
            var paused = CoroutineScheduler.StartCoroutine(EndsAfter(1));
            paused.Pause();
            var finishes = CoroutineScheduler.StartCoroutine(EndsAfter(3));

            WaitsFor(new ResumeWhenAll(paused, finishes), () => resumed = true)
                .RunImmediatelyToCompletion(out var _);

            Assert.False(resumed);
            Assert.True(finishes.IsCompleted);
            Assert.False(paused.IsCompleted);
        });

    [Fact]
    [ErrorsExpected(AbortedOnPausedLog)]
    public void AnImmediateRunGivesUpAtOnceWhenAnyOnlyWaitsForPausedCoroutines() =>
        WithScheduler(_ =>
        {
            var resumed = false;
            var first = CoroutineScheduler.StartCoroutine(EndsAfter(1));
            var second = CoroutineScheduler.StartCoroutine(EndsAfter(1));
            first.Pause();
            second.Pause();

            WaitsFor(new ResumeWhenAny(first, second), () => resumed = true)
                .RunImmediatelyToCompletion(out var _);

            Assert.False(resumed);
        });

    [Fact]
    public void AnImmediateRunCompletesWhenAnyAlsoWaitsForAPausedCoroutine() =>
        WithScheduler(_ =>
        {
            var resumed = false;
            var paused = CoroutineScheduler.StartCoroutine(EndsAfter(1));
            paused.Pause();
            var finishes = CoroutineScheduler.StartCoroutine(EndsAfter(3));

            WaitsFor(new ResumeWhenAny(paused, finishes), () => resumed = true)
                .RunImmediatelyToCompletion(out var exceptions);

            Assert.Null(exceptions);
            Assert.True(resumed);
            Assert.False(paused.IsCompleted);
        });
}
