// MultiTickCoroutinesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class MultiTickCoroutinesTests : CoroutineTestBase
{
    private static Coroutine ImmediatelyDone()
    {
        yield return ResumeImmediately.Singleton;
    }

    // Regression guard: a coroutine started via StartCoroutine() while another
    // coroutine is being force-completed by RunCoroutineImmediatelyToCompletion() used to always
    // be scheduled onto the scheduler's normal per-tick list, which never advances while the
    // immediate-completion loop is spinning synchronously. Waiting on such a child therefore
    // hung the calling thread forever (hard game freeze). The child must be routed into the same
    // immediate-completion batch as its parent so it gets force-completed too.
    [Fact]
    public void ChildCoroutineStartedDuringImmediateRunCompletesSynchronously()
    {
        var childCompleted = false;

        Coroutine Parent()
        {
            var child = CoroutineScheduler.StartCoroutine(
                ImmediatelyDone(),
                coroutineFinishedCallback: () => childCompleted = true
            );
            yield return child.ResumeWhenOtherCoroutineIsCompleted();
        }

        CoroutineScheduler.RunCoroutineImmediatelyToCompletion(Parent(), out var exceptions);

        Assert.True(childCompleted);
        Assert.Null(exceptions);
    }

    // Regression guard: RunCoroutineImmediatelyToCompletion() used to track its batch
    // in a single static list, so a coroutine that itself called
    // RunCoroutineImmediatelyToCompletion() (reentrancy) shared that list with the outer call,
    // corrupting both batches. Each call must use its own independent batch.
    [Fact]
    public void ReentrantImmediateCompletionDoesNotCorruptOuterBatch()
    {
        var innerCompleted = false;
        var outerCompleted = false;

        Coroutine Outer()
        {
            CoroutineScheduler.RunCoroutineImmediatelyToCompletion(
                InnerCoroutine(() => innerCompleted = true),
                out _
            );
            outerCompleted = true;
            yield return ResumeImmediately.Singleton;
        }

        static Coroutine InnerCoroutine(Action onDone)
        {
            yield return ResumeImmediately.Singleton;
            onDone();
        }

        CoroutineScheduler.RunCoroutineImmediatelyToCompletion(Outer(), out _);

        Assert.True(innerCompleted);
        Assert.True(outerCompleted);
    }

    // Regression guard: a coroutine waiting on a condition that can never resolve
    // synchronously (e.g. one depending on real ticks passing) used to spin
    // RunCoroutineImmediatelyToCompletion() forever. It must give up after a bounded number of
    // iterations instead of hanging the caller.
    [Fact]
    [ErrorsExpected(@"RunCoroutineImmediatelyToCompletion aborted after \d+ iterations")]
    public void NeverResumingCoroutineDoesNotHangImmediateCompletion()
    {
        static Coroutine NeverResumes()
        {
            yield return new ResumeWhenTrue(() => false);
        }

        CoroutineScheduler.RunCoroutineImmediatelyToCompletion(NeverResumes(), out _);
    }

    [Fact]
    public void ResumeWhenTrueRejectsAMissingPredicate() =>
        Assert.Throws<ArgumentNullException>("predicate", () => new ResumeWhenTrue(null!));

    [Fact]
    public void ResumeWhenOtherCoroutineIsCompletedRejectsAMissingHandle()
    {
        CoroutineHandle missing = null!;

        _ = Assert.Throws<ArgumentNullException>(
            "handle",
            () => new ResumeWhenOtherCoroutineIsCompleted(missing)
        );
        _ = Assert.Throws<ArgumentNullException>(() =>
            _ = missing.ResumeWhenOtherCoroutineIsCompleted()
        );
    }

    [Fact]
    public void ResumeWhenOtherCoroutineSucceedsRejectsAMissingHandle()
    {
        CoroutineHandle missing = null!;

        _ = Assert.Throws<ArgumentNullException>(
            "handle",
            () => new ResumeWhenOtherCoroutineSucceeds(missing)
        );
        _ = Assert.Throws<ArgumentNullException>(() =>
            _ = missing.ResumeWhenOtherCoroutineSucceeds()
        );
    }

    private const string CoroutineFailedLog = "MoveNext caused exception on coroutine";

    private static Coroutine Throws(Exception exception)
    {
        yield return ResumeImmediately.Singleton;
        throw exception;
    }

    [Fact]
    [WarningsExpected(CoroutineFailedLog)]
    public void ImmediateCompletionReportsTheCoroutinesException()
    {
        InvalidOperationException failure = new("expected");

        Throws(failure).RunImmediatelyToCompletion(out var exceptions);

        Assert.True(exceptions is { Count: 1 } && exceptions[0] == failure);
    }

    // A parent resumes normally after a child fails, so one run can have several failures.
    [Fact]
    [WarningsExpected(CoroutineFailedLog)]
    public void ImmediateCompletionReportsChildAndParentExceptionsInOrder()
    {
        InvalidOperationException firstChildFailure = new("first child");
        InvalidOperationException secondChildFailure = new("second child");
        InvalidOperationException parentFailure = new("parent");

        Coroutine Parent()
        {
            yield return Throws(firstChildFailure).ResumeWhenOtherCoroutineIsCompleted();
            yield return Throws(secondChildFailure).ResumeWhenOtherCoroutineIsCompleted();
            throw parentFailure;
        }

        Parent().RunImmediatelyToCompletion(out var exceptions);

        Assert.True(
            exceptions is { Count: 3 }
                && exceptions[0] == firstChildFailure
                && exceptions[1] == secondChildFailure
                && exceptions[2] == parentFailure
        );
    }

    [Fact]
    public void ResumeWhenOtherCoroutineSucceedsResumesAfterAChildThatFinished()
    {
        List<string> events = [];

        Coroutine Child()
        {
            yield return ResumeImmediately.Singleton;
            events.Add("child finished");
        }

        Coroutine Parent()
        {
            yield return Child().ResumeWhenOtherCoroutineSucceeds();
            events.Add("parent resumed");
        }

        Parent().RunImmediatelyToCompletion(out var exceptions);

        Assert.True(events.SequenceEqual(["child finished", "parent resumed"]));
        Assert.Null(exceptions);
    }

    [Fact]
    [WarningsExpected(CoroutineFailedLog, ResumeConditionFailedLog)]
    public void ResumeWhenOtherCoroutineSucceedsFailsTheParentWithTheChildsException()
    {
        InvalidOperationException childFailure = new("child");
        var resumed = false;
        var parentFinallyRan = false;
        CoroutineHandle? parent = null;

        Coroutine Parent()
        {
            try
            {
                yield return Throws(childFailure).ResumeWhenOtherCoroutineSucceeds();
                resumed = true;
            }
            finally
            {
                parentFinallyRan = true;
            }
        }

        Coroutine Outer()
        {
            parent = CoroutineScheduler.StartCoroutine(Parent());
            yield return parent.ResumeWhenOtherCoroutineIsCompleted();
        }

        Outer().RunImmediatelyToCompletion(out var exceptions);

        Assert.False(resumed);
        Assert.True(parentFinallyRan);
        Assert.True(parent is { IsCompleted: true, IsCancelled: false });
        Assert.True(parent!.Exception == childFailure);
        Assert.True(
            exceptions is { Count: 2 }
                && exceptions[0] == childFailure
                && exceptions[1] == childFailure
        );
    }

    [Fact]
    [WarningsExpected(ResumeConditionFailedLog)]
    public void ResumeWhenOtherCoroutineSucceedsFailsTheParentWhenTheChildIsCancelled()
    {
        var resumed = false;
        CoroutineHandle? parent = null;

        Coroutine Parent()
        {
            var child = CoroutineScheduler.StartCoroutine([new ResumeWhenTrue(() => false)]);
            child.Cancel();
            yield return child.ResumeWhenOtherCoroutineSucceeds();
            resumed = true;
        }

        Coroutine Outer()
        {
            parent = CoroutineScheduler.StartCoroutine(Parent());
            yield return parent.ResumeWhenOtherCoroutineIsCompleted();
        }

        Outer().RunImmediatelyToCompletion(out var exceptions);

        Assert.False(resumed);
        Assert.True(parent!.Exception is OperationCanceledException);
        Assert.True(exceptions is { Count: 1 } && exceptions[0] is OperationCanceledException);
    }

    [Fact]
    [WarningsExpected(CoroutineFailedLog)]
    public void NestedImmediateCompletionReportsExceptionsOnlyToItsOwnCaller()
    {
        InvalidOperationException failure = new("inner");
        List<Exception> innerExceptions = [];

        Coroutine Outer()
        {
            Throws(failure).RunImmediatelyToCompletion(out var exceptions);
            innerExceptions.AddRange(exceptions ?? []);
            yield return ResumeImmediately.Singleton;
        }

        Outer().RunImmediatelyToCompletion(out var outerExceptions);

        Assert.True(innerExceptions.Count == 1 && innerExceptions[0] == failure);
        Assert.Null(outerExceptions);
    }

    [Fact]
    public void StartingACoroutineWithoutAGameThrows()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            _ = CoroutineScheduler.StartCoroutine(ImmediatelyDone(), debugHandle: "early")
        );

        Assert.Contains(
            "Cannot start coroutine early",
            exception.Message,
            StringComparison.Ordinal
        );
    }

    // Runs a coroutine that calls nestedRun and then starts a child in the same step, cancels it,
    // and checks that the child was cancelled with it.
    private static void ExpectChildStartedAfterNestedRunIsCancelledWithParent(Action nestedRun)
    {
        CoroutineHandle? parent = null;
        CoroutineHandle? child = null;
        CoroutineHandle? childsParent = null;
        var childFinished = false;

        Coroutine Child()
        {
            yield return ResumeImmediately.Singleton;
            childFinished = true;
        }

        Coroutine Parent()
        {
            nestedRun();
            child = CoroutineScheduler.StartCoroutine(Child());
            childsParent = child.Parent;
            yield return new ResumeWhenTrue(() => false);
        }

        Coroutine Root()
        {
            parent = CoroutineScheduler.StartCoroutine(Parent());
            yield return ResumeImmediately.Singleton;
            parent.Cancel();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Assert.Null(exceptions);
        Assert.NotNull(child);
        Assert.Same(parent, childsParent);
        Assert.False(childFinished);
    }

    [Fact]
    public void ChildStartedAfterNestedImmediateRunIsCancelledWithItsParent() =>
        ExpectChildStartedAfterNestedRunIsCancelledWithParent(() =>
            ImmediatelyDone().RunImmediatelyToCompletion(out _)
        );

    [Fact]
    public void CancellingACoroutineMarksItAndItsUnfinishedChildrenAsCancelled()
    {
        CoroutineHandle? parent = null;
        CoroutineHandle? finishedChild = null;
        CoroutineHandle? runningChild = null;

        static Coroutine NeverResumes()
        {
            yield return new ResumeWhenTrue(() => false);
        }

        Coroutine Parent()
        {
            finishedChild = CoroutineScheduler.StartCoroutine(ImmediatelyDone());
            runningChild = CoroutineScheduler.StartCoroutine(NeverResumes());
            yield return finishedChild.ResumeWhenOtherCoroutineIsCompleted();
            yield return new ResumeWhenTrue(() => false);
        }

        Coroutine Root()
        {
            parent = CoroutineScheduler.StartCoroutine(Parent());
            yield return new ResumeAfterTicks(5);
            Assert.True(parent is { IsCompleted: false, IsCancelled: false });
            parent.Cancel();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Assert.Null(exceptions);
        Assert.True(parent is { IsCompleted: true, IsCancelled: true });
        Assert.True(runningChild is { IsCompleted: true, IsCancelled: true });
        Assert.True(finishedChild is { IsCompleted: true, IsCancelled: false });
    }

    // IsCompleted is still false while the callbacks are called.
    [Fact]
    [WarningsExpected(CoroutineFailedLog)]
    public void CancellingACoroutineThatHasEndedDoesNotMarkItAsCancelled()
    {
        CoroutineHandle? finished = null;
        CoroutineHandle? failed = null;

        Coroutine Root()
        {
            finished = CoroutineScheduler.StartCoroutine(
                ImmediatelyDone(),
                coroutineFinishedCallback: () => finished!.Cancel()
            );
            failed = CoroutineScheduler.StartCoroutine(
                Throws(new InvalidOperationException("expected")),
                coroutineFailedCallback: _ => failed!.Cancel()
            );
            yield return finished.ResumeWhenOtherCoroutineIsCompleted();
            yield return failed.ResumeWhenOtherCoroutineIsCompleted();
            finished.Cancel();
        }

        Root().RunImmediatelyToCompletion(out _);

        Assert.True(finished is { IsCompleted: true, IsCancelled: false });
        Assert.True(failed is { IsCompleted: true, IsCancelled: false, HasException: true });
    }

    private const string FinishedCallbackFailedLog = "The finished callback of coroutine .* threw";
    private const string FailedCallbackFailedLog = "The failed callback of coroutine .* threw";

    [Fact]
    [ErrorsExpected(FinishedCallbackFailedLog)]
    public void ThrowingFinishedCallbackIsCalledOnceAndDoesNotStopOtherCoroutines()
    {
        InvalidOperationException callbackFailure = new("callback");
        var callbackCalls = 0;
        var stepsOfLaterCoroutine = 0;
        var waiterResumed = false;
        CoroutineHandle? handle = null;

        Coroutine Later()
        {
            for (var i = 0; i < 5; i++)
            {
                stepsOfLaterCoroutine++;
                yield return ResumeImmediately.Singleton;
            }
        }

        Coroutine Root()
        {
            handle = CoroutineScheduler.StartCoroutine(
                ImmediatelyDone(),
                coroutineFinishedCallback: () =>
                {
                    callbackCalls++;
                    throw callbackFailure;
                }
            );
            _ = CoroutineScheduler.StartCoroutine(Later());
            yield return handle.ResumeWhenOtherCoroutineIsCompleted();
            waiterResumed = true;
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Assert.Equal(1, callbackCalls);
        Assert.Equal(5, stepsOfLaterCoroutine);
        Assert.True(waiterResumed);
        Assert.True(handle is { IsCompleted: true, HasException: false });
        Assert.True(exceptions is { Count: 1 } && exceptions[0] == callbackFailure);
    }

    [Fact]
    [WarningsExpected(CoroutineFailedLog)]
    [ErrorsExpected(FailedCallbackFailedLog, FinishedCallbackFailedLog)]
    public void ThrowingFailedCallbackDoesNotPreventFinishedCallbackOrCompletion()
    {
        InvalidOperationException failure = new("coroutine");
        InvalidOperationException failedCallbackFailure = new("failed callback");
        InvalidOperationException finishedCallbackFailure = new("finished callback");
        var failedCalls = 0;
        var finishedCalls = 0;
        CoroutineHandle? handle = null;

        Coroutine Root()
        {
            handle = CoroutineScheduler.StartCoroutine(
                Throws(failure),
                coroutineFinishedCallback: () =>
                {
                    finishedCalls++;
                    throw finishedCallbackFailure;
                },
                coroutineFailedCallback: _ =>
                {
                    failedCalls++;
                    throw failedCallbackFailure;
                }
            );
            yield return handle.ResumeWhenOtherCoroutineIsCompleted();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Assert.Equal(1, failedCalls);
        Assert.Equal(1, finishedCalls);
        Assert.True(handle is { IsCompleted: true } && handle.Exception == failure);
        Assert.True(
            exceptions is { Count: 3 }
                && exceptions[0] == failure
                && exceptions[1] == failedCallbackFailure
                && exceptions[2] == finishedCallbackFailure
        );
    }

    [Fact]
    [ErrorsExpected(FinishedCallbackFailedLog)]
    public void ChildStartedAfterThrowingCallbackIsCancelledWithItsParent()
    {
        static Coroutine StartsCoroutineWithThrowingCallback()
        {
            _ = CoroutineScheduler.StartCoroutine(
                ImmediatelyDone(),
                coroutineFinishedCallback: () => throw new InvalidOperationException("expected")
            );
            yield return ResumeImmediately.Singleton;
        }

        ExpectChildStartedAfterNestedRunIsCancelledWithParent(() =>
            StartsCoroutineWithThrowingCallback().RunImmediatelyToCompletion(out _)
        );
    }

    private const string ResumeConditionFailedLog = "The resume condition of coroutine .* threw";
    private const string CleanupFailedLog = "Disposing coroutine .* threw";

    [Fact]
    [WarningsExpected(ResumeConditionFailedLog)]
    public void ThrowingResumeConditionFailsItsCoroutineOnceAndDoesNotStopOtherCoroutines()
    {
        InvalidOperationException conditionFailure = new("condition");
        var conditionChecks = 0;
        var stepsOfLaterCoroutine = 0;
        var resumedAfterCondition = false;
        var waiterResumed = false;
        List<string> events = [];
        CoroutineHandle? handle = null;

        Coroutine WaitsOnThrowingCondition()
        {
            try
            {
                yield return new ResumeWhenTrue(() =>
                {
                    conditionChecks++;
                    throw conditionFailure;
                });
                resumedAfterCondition = true;
            }
            finally
            {
                events.Add("finally");
            }
        }

        Coroutine Later()
        {
            for (var i = 0; i < 5; i++)
            {
                stepsOfLaterCoroutine++;
                yield return ResumeImmediately.Singleton;
            }
        }

        Coroutine Root()
        {
            handle = CoroutineScheduler.StartCoroutine(
                WaitsOnThrowingCondition(),
                coroutineFinishedCallback: () => events.Add("finished"),
                coroutineFailedCallback: e =>
                    events.Add(e == conditionFailure ? "failed" : "failed with another exception")
            );
            _ = CoroutineScheduler.StartCoroutine(Later());
            yield return handle.ResumeWhenOtherCoroutineIsCompleted();
            waiterResumed = true;
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Assert.Equal(1, conditionChecks);
        Assert.Equal(5, stepsOfLaterCoroutine);
        Assert.False(resumedAfterCondition);
        Assert.True(waiterResumed);
        Assert.Equal("finally, failed, finished", string.Join(", ", events));
        Assert.True(handle is { IsCompleted: true } && handle.Exception == conditionFailure);
        Assert.True(exceptions is { Count: 1 } && exceptions[0] == conditionFailure);
    }

    [Fact]
    [WarningsExpected(ResumeConditionFailedLog)]
    public void YieldingNullFailsTheCoroutine()
    {
        List<string> events = [];

        Coroutine YieldsNull()
        {
            yield return null!;
            events.Add("resumed");
        }

        YieldsNull().RunImmediatelyToCompletion(out var exceptions);

        Assert.Empty(events);
        Assert.True(exceptions is { Count: 1 } && exceptions[0] is NullReferenceException);
    }

    // A coroutine that fails on its resume condition is suspended, so disposing it runs its
    // finally blocks, which can throw too.
    [Fact]
    [WarningsExpected(ResumeConditionFailedLog)]
    [ErrorsExpected(CleanupFailedLog)]
    public void ThrowingFinallyBlockAfterThrowingResumeConditionDoesNotPreventCompletion()
    {
        InvalidOperationException conditionFailure = new("condition");
        InvalidOperationException finallyFailure = new("finally");
        var failedCalls = 0;
        var finishedCalls = 0;
        CoroutineHandle? handle = null;

        Coroutine ThrowsInFinally()
        {
            try
            {
                yield return new ResumeWhenTrue(() => throw conditionFailure);
            }
            finally
            {
                ThrowFinallyFailure();
            }
        }

        void ThrowFinallyFailure()
        {
            throw finallyFailure;
        }

        Coroutine Root()
        {
            handle = CoroutineScheduler.StartCoroutine(
                ThrowsInFinally(),
                coroutineFinishedCallback: () => finishedCalls++,
                coroutineFailedCallback: _ => failedCalls++
            );
            yield return handle.ResumeWhenOtherCoroutineIsCompleted();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Assert.Equal(1, failedCalls);
        Assert.Equal(1, finishedCalls);
        Assert.True(handle is { IsCompleted: true } && handle.Exception == conditionFailure);
        Assert.True(
            exceptions is { Count: 2 }
                && exceptions[0] == conditionFailure
                && exceptions[1] == finallyFailure
        );
    }

    private static Coroutine NeverResumesAndRunsWhenDisposed(Action onDispose)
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

    [Fact]
    [ErrorsExpected(CleanupFailedLog)]
    public void ThrowingFinallyBlockDoesNotStopCancellationOfSiblingsAndParent()
    {
        CoroutineHandle? parent = null;
        CoroutineHandle? throwingChild = null;
        CoroutineHandle? sibling = null;
        var throwingChildFinishedCalls = 0;
        List<string> disposed = [];
        Exception? cancelException = null;

        Coroutine Parent()
        {
            throwingChild = CoroutineScheduler.StartCoroutine(
                NeverResumesAndRunsWhenDisposed(() =>
                {
                    disposed.Add("throwing child");
                    throw new InvalidOperationException("expected");
                }),
                coroutineFinishedCallback: () => throwingChildFinishedCalls++
            );
            sibling = CoroutineScheduler.StartCoroutine(
                NeverResumesAndRunsWhenDisposed(() => disposed.Add("sibling"))
            );
            try
            {
                yield return new ResumeWhenTrue(() => false);
            }
            finally
            {
                disposed.Add("parent");
            }
        }

        Coroutine Root()
        {
            parent = CoroutineScheduler.StartCoroutine(Parent());
            yield return new ResumeAfterTicks(3);
            try
            {
                parent.Cancel();
            }
            catch (InvalidOperationException e)
            {
                cancelException = e;
            }
            yield return new ResumeAfterTicks(3);
        }

        Root().RunImmediatelyToCompletion(out _);

        Assert.Null(cancelException);
        Assert.Equal("throwing child, sibling, parent", string.Join(", ", disposed));
        Assert.True(throwingChild is { IsCompleted: true, IsCancelled: true });
        Assert.True(sibling is { IsCompleted: true, IsCancelled: true });
        Assert.True(parent is { IsCompleted: true, IsCancelled: true });
        Assert.Equal(0, throwingChildFinishedCalls);
    }

    [Fact]
    public void FinallyBlockCancellingItsParentDoesNotStopCancellationOfSiblings()
    {
        CoroutineHandle? parent = null;
        CoroutineHandle? sibling = null;
        var childDisposals = 0;

        Coroutine Parent()
        {
            _ = CoroutineScheduler.StartCoroutine(
                NeverResumesAndRunsWhenDisposed(() =>
                {
                    childDisposals++;
                    parent!.Cancel();
                })
            );
            sibling = CoroutineScheduler.StartCoroutine(NeverResumesAndRunsWhenDisposed(() => { }));
            yield return new ResumeWhenTrue(() => false);
        }

        Coroutine Root()
        {
            parent = CoroutineScheduler.StartCoroutine(Parent());
            yield return new ResumeAfterTicks(3);
            parent.Cancel();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Assert.Null(exceptions);
        Assert.Equal(1, childDisposals);
        Assert.True(sibling is { IsCompleted: true, IsCancelled: true });
        Assert.True(parent is { IsCompleted: true, IsCancelled: true });
    }

    [Fact]
    [ErrorsExpected(
        @"RunCoroutineImmediatelyToCompletion aborted after \d+ iterations",
        CleanupFailedLog
    )]
    public void GivingUpOnImmediateCompletionCancelsEveryCoroutineAndReportsCleanupFailures()
    {
        InvalidOperationException rootFailure = new("root");
        InvalidOperationException firstFailure = new("first");
        CoroutineHandle? first = null;
        CoroutineHandle? second = null;

        Coroutine Root()
        {
            first = CoroutineScheduler.StartCoroutineWithoutParent(
                NeverResumesAndRunsWhenDisposed(() => throw firstFailure)
            );
            second = CoroutineScheduler.StartCoroutineWithoutParent(
                NeverResumesAndRunsWhenDisposed(() => { })
            );
            foreach (var condition in NeverResumesAndRunsWhenDisposed(() => throw rootFailure))
            {
                yield return condition;
            }
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Assert.True(first is { IsCompleted: true, IsCancelled: true });
        Assert.True(second is { IsCompleted: true, IsCancelled: true });
        Assert.True(
            exceptions is { Count: 2 }
                && exceptions[0] == rootFailure
                && exceptions[1] == firstFailure
        );
    }

    // Starts a coroutine that cancels itself and then continues with rest in the same step, runs it
    // to completion, and returns its handle and what happened to it.
    private static CoroutineHandle RunSelfCancellingCoroutine(
        Func<List<string>, Coroutine> rest,
        out List<string> events,
        out List<Exception>? exceptions
    )
    {
        CoroutineHandle? handle = null;
        List<string> log = [];

        Coroutine CancelsItself()
        {
            yield return ResumeImmediately.Singleton;
            handle!.Cancel();
            foreach (var condition in rest(log))
            {
                yield return condition;
            }
        }

        Coroutine Root()
        {
            handle = CoroutineScheduler.StartCoroutine(
                CancelsItself(),
                coroutineFinishedCallback: () => log.Add("finished"),
                coroutineFailedCallback: _ => log.Add("failed")
            );
            yield return handle.ResumeWhenOtherCoroutineIsCompleted();
            yield return new ResumeAfterTicks(3);
            log.Add("root done");
        }

        Root().RunImmediatelyToCompletion(out exceptions);

        events = log;
        return handle!;
    }

    [Fact]
    public void CoroutineCancelledWhileRunningRunsItsFinallyBlocksAtItsNextYield()
    {
        static Coroutine Yields(List<string> events)
        {
            try
            {
                events.Add("before yield");
                yield return ResumeImmediately.Singleton;
                events.Add("resumed");
            }
            finally
            {
                events.Add("finally");
            }
        }

        var handle = RunSelfCancellingCoroutine(Yields, out var events, out var exceptions);

        Assert.Equal("before yield, finally, root done", string.Join(", ", events));
        Assert.True(handle is { IsCompleted: true, IsCancelled: true, HasException: false });
        Assert.Null(exceptions);
    }

    [Fact]
    public void CoroutineCancelledWhileRunningThatEndsDoesNotCallItsCallbacks()
    {
        static Coroutine Ends(List<string> events)
        {
            try
            {
                events.Add("end");
                yield break;
            }
            finally
            {
                events.Add("finally");
            }
        }

        var handle = RunSelfCancellingCoroutine(Ends, out var events, out var exceptions);

        Assert.Equal("end, finally, root done", string.Join(", ", events));
        Assert.True(handle is { IsCompleted: true, IsCancelled: true, HasException: false });
        Assert.Null(exceptions);
    }

    [Fact]
    [ErrorsExpected("Coroutine .* threw an exception after it was cancelled")]
    public void CoroutineCancelledWhileRunningThatThrowsOnlyReportsTheException()
    {
        InvalidOperationException failure = new("expected");

        Coroutine ThrowsAtOnce(List<string> events)
        {
            try
            {
                Throw();
                yield return ResumeImmediately.Singleton;
            }
            finally
            {
                events.Add("finally");
            }
        }

        void Throw()
        {
            throw failure;
        }

        var handle = RunSelfCancellingCoroutine(ThrowsAtOnce, out var events, out var exceptions);

        Assert.Equal("finally, root done", string.Join(", ", events));
        Assert.True(handle is { IsCompleted: true, IsCancelled: true, HasException: false });
        Assert.True(exceptions is { Count: 1 } && exceptions[0] == failure);
    }

    [Fact]
    [ErrorsExpected(CleanupFailedLog)]
    public void ThrowingFinallyBlockOfCoroutineCancelledWhileRunningIsReported()
    {
        InvalidOperationException failure = new("expected");

        var handle = RunSelfCancellingCoroutine(
            _ => NeverResumesAndRunsWhenDisposed(() => throw failure),
            out var events,
            out var exceptions
        );

        Assert.Equal("root done", string.Join(", ", events));
        Assert.True(handle is { IsCompleted: true, IsCancelled: true, HasException: false });
        Assert.True(exceptions is { Count: 1 } && exceptions[0] == failure);
    }

    [Fact]
    public void CoroutinesStartedByACancelledCoroutineNeverRun()
    {
        CoroutineHandle? startedBeforeYield = null;
        CoroutineHandle? startedInFinally = null;

        static Coroutine Child(List<string> events)
        {
            events.Add("child ran");
            yield return ResumeImmediately.Singleton;
        }

        Coroutine StartsChildren(List<string> events)
        {
            try
            {
                startedBeforeYield = CoroutineScheduler.StartCoroutine(Child(events));
                yield return ResumeImmediately.Singleton;
            }
            finally
            {
                startedInFinally = CoroutineScheduler.StartCoroutine(Child(events));
            }
        }

        _ = RunSelfCancellingCoroutine(StartsChildren, out var events, out var exceptions);

        Assert.Equal("root done", string.Join(", ", events));
        Assert.True(startedBeforeYield is { IsCompleted: true, IsCancelled: true });
        Assert.True(startedInFinally is { IsCompleted: true, IsCancelled: true });
        Assert.Null(exceptions);
    }

    [Fact]
    public void ChildCancellingItsParentRunsTheFinallyBlocksOfBoth()
    {
        CoroutineHandle? parent = null;
        CoroutineHandle? child = null;
        List<string> disposed = [];

        Coroutine Child()
        {
            yield return ResumeImmediately.Singleton;
            parent!.Cancel();
            foreach (var condition in NeverResumesAndRunsWhenDisposed(() => disposed.Add("child")))
            {
                yield return condition;
            }
        }

        Coroutine Parent()
        {
            child = CoroutineScheduler.StartCoroutine(Child());
            foreach (var condition in NeverResumesAndRunsWhenDisposed(() => disposed.Add("parent")))
            {
                yield return condition;
            }
        }

        Coroutine Root()
        {
            parent = CoroutineScheduler.StartCoroutine(Parent());
            yield return parent.ResumeWhenOtherCoroutineIsCompleted();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Assert.Equal("parent, child", string.Join(", ", disposed));
        Assert.True(parent is { IsCompleted: true, IsCancelled: true });
        Assert.True(child is { IsCompleted: true, IsCancelled: true });
        Assert.Null(exceptions);
    }
}
