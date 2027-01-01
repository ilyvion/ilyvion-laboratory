// TimeoutAndTaskConditionTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class TimeoutAndTaskConditionTests : CoroutineTestBase
{
    private const string CoroutineFailedLog = "MoveNext caused exception on coroutine";
    private const string ResumeConditionFailedLog =
        "The resume condition of coroutine .* threw an exception";

    private static Coroutine WaitsFor(IResumeCondition condition, Action? onResumed = null)
    {
        yield return condition;
        onResumed?.Invoke();
    }

    private static Coroutine Throws(Exception exception)
    {
        yield return ResumeImmediately.Singleton;
        throw exception;
    }

    private static void Tick(CoroutineScheduler scheduler, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            scheduler.Tick();
        }
    }

    [Fact]
    [WarningsExpected(ResumeConditionFailedLog)]
    public void AConditionThatIsNotMetInTimeFailsTheCoroutine() =>
        WithScheduler(scheduler =>
        {
            var resumed = false;
            // Times out on the same tick as this one resumes.
            var reference = CoroutineScheduler.StartCoroutine(WaitsFor(new ResumeAfterTicks(3)));
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(new ResumeWhenTrue(() => false).WithTimeout(3), () => resumed = true)
            );

            Tick(scheduler, 4);
            Assert.False(reference.IsCompleted);
            Assert.False(waiter.IsCompleted);

            scheduler.Tick();
            Assert.True(reference.IsCompleted);
            Assert.True(waiter.IsCompleted);
            Assert.False(resumed);
            var exception = Assert.IsType<TimeoutException>(waiter.Exception);
            Assert.Contains("ResumeWhenTrue", exception.Message, StringComparison.Ordinal);
        });

    private sealed class NeverMet<T> : IResumeCondition
    {
        public bool ShouldResume() => false;
    }

    [Fact]
    public void TheTimeoutOfAGenericConditionNamesItWithItsTypes()
    {
        var condition = new NeverMet<int>().WithTimeout(0);

        var exception = Assert.Throws<TimeoutException>(() => _ = condition.ShouldResume());

        Assert.Equal("NeverMet<int> was not met within 0 ticks", exception.Message);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void AConditionThatIsMetInTimeResumesTheCoroutine(int ticksUntilMet) =>
        WithScheduler(scheduler =>
        {
            var resumed = false;
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(new ResumeAfterTicks(ticksUntilMet).WithTimeout(3), () => resumed = true)
            );

            Tick(scheduler, 5);

            Assert.True(resumed);
            Assert.Null(waiter.Exception);
        });

    [Fact]
    [WarningsExpected(CoroutineFailedLog, ResumeConditionFailedLog)]
    public void AConditionThatFailsBeforeTheTimeoutFailsWithItsOwnException() =>
        WithScheduler(scheduler =>
        {
            InvalidOperationException failure = new("expected");
            var fails = CoroutineScheduler.StartCoroutine(Throws(failure));
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(fails.ResumeWhenOtherCoroutineSucceeds().WithTimeout(10))
            );

            Tick(scheduler, 5);

            Assert.Same(failure, waiter.Exception);
        });

    [Fact]
    [WarningsExpected(ResumeConditionFailedLog)]
    public void TimeDoesNotPassWhileTheCoroutineIsPaused() =>
        WithScheduler(scheduler =>
        {
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(new ResumeWhenTrue(() => false).WithTimeout(3))
            );
            scheduler.Tick();
            waiter.Pause();
            Tick(scheduler, 20);
            waiter.Unpause();
            Tick(scheduler, 3);
            Assert.False(waiter.IsCompleted);

            scheduler.Tick();
            _ = Assert.IsType<TimeoutException>(waiter.Exception);
        });

    [Fact]
    [WarningsExpected(ResumeConditionFailedLog)]
    public void TimingOutLeavesTheAwaitedCoroutineRunning() =>
        WithScheduler(scheduler =>
        {
            var slow = CoroutineScheduler.StartCoroutine(WaitsFor(new ResumeAfterTicks(10)));
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(new ResumeWhenAll(slow).WithTimeout(2))
            );

            Tick(scheduler, 5);
            _ = Assert.IsType<TimeoutException>(waiter.Exception);
            Assert.False(slow.IsCompleted);

            Tick(scheduler, 10);
            Assert.True(slow is { IsCompleted: true, IsCancelled: false });
        });

    [Fact]
    public void InvalidTimeoutsAreRejected()
    {
        _ = Assert.Throws<ArgumentNullException>(
            "condition",
            () => ((IResumeCondition)null!).WithTimeout(1)
        );
        _ = Assert.Throws<ArgumentOutOfRangeException>(
            "ticks",
            () => ResumeImmediately.Singleton.WithTimeout(-1)
        );
    }

    [Fact]
    public void AnImmediateRunCompletesAGameCoroutineThatIsWaitedForWithATimeout() =>
        WithScheduler(_ =>
        {
            var resumed = false;
            var awaited = CoroutineScheduler.StartCoroutine(WaitsFor(new ResumeAfterTicks(3)));

            WaitsFor(new ResumeWhenAll(awaited).WithTimeout(50), () => resumed = true)
                .RunImmediatelyToCompletion(out var exceptions);

            Assert.Null(exceptions);
            Assert.True(resumed);
            Assert.True(awaited.IsCompleted);
        });

    // Without a timeout, the run would be stuck and give up with an error.
    [Fact]
    [WarningsExpected(ResumeConditionFailedLog)]
    public void AnImmediateRunLetsAWaitForAPausedCoroutineTimeOut() =>
        WithScheduler(_ =>
        {
            var paused = CoroutineScheduler.StartCoroutine(WaitsFor(new ResumeAfterTicks(1)));
            paused.Pause();

            WaitsFor(new ResumeWhenAll(paused).WithTimeout(5))
                .RunImmediatelyToCompletion(out var exceptions);

            Assert.True(exceptions is { Count: 1 } && exceptions[0] is TimeoutException);
            Assert.False(paused.IsCompleted);
        });

    [Fact]
    public void SnapshotsDescribeTheConditionThatHasATimeout() =>
        WithScheduler(scheduler =>
        {
            var a = CoroutineScheduler.StartCoroutine(
                WaitsFor(new ResumeWhenTrue(() => false).WithTimeout(50).WithTimeout(60)),
                debugHandle: "a"
            );
            _ = CoroutineScheduler.StartCoroutine(
                WaitsFor(new ResumeWhenAll(a).WithTimeout(50)),
                debugHandle: "b"
            );
            _ = CoroutineScheduler.StartCoroutine(
                WaitsFor(a.ResumeWhenOtherCoroutineIsCompleted().WithTimeout(50)),
                debugHandle: "c"
            );
            scheduler.Tick();

            var snapshots = CoroutineScheduler.GetCoroutineSnapshots();

            Assert.Equal(3, snapshots.Count);
            Assert.True(snapshots[0].ResumeConditionType == typeof(ResumeWhenTrue));
            Assert.NotNull(snapshots[0].PredicateName);
            Assert.Empty(snapshots[0].AwaitedDebugHandles);
            Assert.True(snapshots[1].ResumeConditionType == typeof(ResumeWhenAll));
            Assert.Null(snapshots[1].AwaitedDebugHandle);
            Assert.Equal(["a"], snapshots[1].AwaitedDebugHandles);
            Assert.Equal("a", snapshots[2].AwaitedDebugHandle);
            Assert.Equal(["a"], snapshots[2].AwaitedDebugHandles);
        });

    [Fact]
    public void ATaskResumesTheCoroutineOnceItHasFinished() =>
        WithScheduler(scheduler =>
        {
            TaskCompletionSource<int> source = new();
            var result = 0;
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(
                    new ResumeWhenTaskCompleted(source.Task),
                    () => result = source.Task.GetAwaiter().GetResult()
                )
            );

            Tick(scheduler, 5);
            Assert.False(waiter.IsCompleted);

            source.SetResult(42);
            scheduler.Tick();
            Assert.True(waiter.IsCompleted);
            Assert.Null(waiter.Exception);
            Assert.Equal(42, result);
        });

    [Fact]
    [WarningsExpected(ResumeConditionFailedLog)]
    public void ATaskThatFailsFailsTheCoroutineWithTheSameException() =>
        WithScheduler(scheduler =>
        {
            InvalidOperationException failure = new("expected");
            var resumed = false;
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(
                    new ResumeWhenTaskCompleted(Task.FromException(failure)),
                    () => resumed = true
                )
            );

            Tick(scheduler, 2);

            Assert.False(resumed);
            Assert.Same(failure, waiter.Exception);
        });

    [Fact]
    [WarningsExpected(ResumeConditionFailedLog)]
    public void ATaskThatIsCancelledFailsTheCoroutine() =>
        WithScheduler(scheduler =>
        {
            TaskCompletionSource<int> source = new();
            source.SetCanceled();
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(new ResumeWhenTaskCompleted(source.Task))
            );

            Tick(scheduler, 2);

            _ = Assert.IsAssignableFrom<OperationCanceledException>(waiter.Exception);
        });

    [Fact]
    public void ANullTaskIsRejected() =>
        _ = Assert.Throws<ArgumentNullException>("task", () => new ResumeWhenTaskCompleted(null!));

    [Fact]
    [WarningsExpected(ResumeConditionFailedLog)]
    public void ATaskThatNeverEndsCanTimeOut() =>
        WithScheduler(scheduler =>
        {
            TaskCompletionSource<int> source = new();
            var waiter = CoroutineScheduler.StartCoroutine(
                WaitsFor(new ResumeWhenTaskCompleted(source.Task).WithTimeout(2))
            );

            Tick(scheduler, 4);

            _ = Assert.IsType<TimeoutException>(waiter.Exception);
        });
}
