// MultiTickCoroutinesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class MultiTickCoroutinesTests
{
    private static Coroutine ImmediatelyDone()
    {
        yield return ResumeImmediately.Singleton;
    }

    // Regression guard for BUG-16: a coroutine started via StartCoroutine() while another
    // coroutine is being force-completed by RunCoroutineImmediatelyToCompletion() used to always
    // be scheduled onto the manager's normal per-tick list, which never advances while the
    // immediate-completion loop is spinning synchronously. Waiting on such a child therefore
    // hung the calling thread forever (hard game freeze). The child must be routed into the same
    // immediate-completion batch as its parent so it gets force-completed too.
    [Test]
    public static void ChildCoroutineStartedDuringImmediateRunCompletesSynchronously()
    {
        var childCompleted = false;

        Coroutine Parent()
        {
            var child = MultiTickCoroutineManager.StartCoroutine(
                ImmediatelyDone(),
                coroutineFinishedCallback: () => childCompleted = true
            );
            yield return child.ResumeWhenOtherCoroutineIsCompleted();
        }

        MultiTickCoroutineManager.RunCoroutineImmediatelyToCompletion(Parent(), out var exceptions);

        Expect.IsTrue(childCompleted);
        Expect.IsNull(exceptions);
    }

    // Regression guard for BUG-16: RunCoroutineImmediatelyToCompletion() used to track its batch
    // in a single static list, so a coroutine that itself called
    // RunCoroutineImmediatelyToCompletion() (reentrancy) shared that list with the outer call,
    // corrupting both batches. Each call must use its own independent batch.
    [Test]
    public static void ReentrantImmediateCompletionDoesNotCorruptOuterBatch()
    {
        var innerCompleted = false;
        var outerCompleted = false;

        Coroutine Outer()
        {
            MultiTickCoroutineManager.RunCoroutineImmediatelyToCompletion(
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

        MultiTickCoroutineManager.RunCoroutineImmediatelyToCompletion(Outer(), out _);

        Expect.IsTrue(innerCompleted);
        Expect.IsTrue(outerCompleted);
    }

    // Regression guard for BUG-16: a coroutine waiting on a condition that can never resolve
    // synchronously (e.g. one depending on real ticks passing, or on another coroutine that was
    // never scheduled into this batch) used to spin RunCoroutineImmediatelyToCompletion() forever.
    // It must give up after a bounded number of iterations instead of hanging the caller.
    [Test]
    [ErrorsAllowed(@"RunCoroutineImmediatelyToCompletion aborted after \d+ iterations")]
    public static void NeverResumingCoroutineDoesNotHangImmediateCompletion()
    {
        static Coroutine NeverResumes()
        {
            yield return new ResumeWhenTrue(() => false);
        }

        MultiTickCoroutineManager.RunCoroutineImmediatelyToCompletion(NeverResumes(), out _);
    }

    private const string CoroutineFailedLog = "MoveNext caused exception on coroutine";

    private static Coroutine Throws(Exception exception)
    {
        yield return ResumeImmediately.Singleton;
        throw exception;
    }

    [Test]
    [WarningsAllowed(CoroutineFailedLog)]
    public static void ImmediateCompletionReportsTheCoroutinesException()
    {
        InvalidOperationException failure = new("expected");

        Throws(failure).RunImmediatelyToCompletion(out var exceptions);

        Expect.IsTrue(exceptions is { Count: 1 } && exceptions[0] == failure);
    }

    // A parent resumes normally after a child fails, so one run can have several failures.
    [Test]
    [WarningsAllowed(CoroutineFailedLog)]
    public static void ImmediateCompletionReportsChildAndParentExceptionsInOrder()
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

        Expect.IsTrue(
            exceptions is { Count: 3 }
                && exceptions[0] == firstChildFailure
                && exceptions[1] == secondChildFailure
                && exceptions[2] == parentFailure
        );
    }

    [Test]
    public static void ResumeWhenOtherCoroutineSucceedsResumesAfterAChildThatFinished()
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

        Expect.IsTrue(events.SequenceEqual(["child finished", "parent resumed"]));
        Expect.IsNull(exceptions);
    }

    [Test]
    [WarningsAllowed(CoroutineFailedLog, ResumeConditionFailedLog)]
    public static void ResumeWhenOtherCoroutineSucceedsFailsTheParentWithTheChildsException()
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
            parent = MultiTickCoroutineManager.StartCoroutine(Parent());
            yield return parent.ResumeWhenOtherCoroutineIsCompleted();
        }

        Outer().RunImmediatelyToCompletion(out var exceptions);

        Expect.IsFalse(resumed);
        Expect.IsTrue(parentFinallyRan);
        Expect.IsTrue(parent is { IsCompleted: true, IsCancelled: false });
        Expect.IsTrue(parent!.Exception == childFailure);
        Expect.IsTrue(
            exceptions is { Count: 2 }
                && exceptions[0] == childFailure
                && exceptions[1] == childFailure
        );
    }

    [Test]
    [WarningsAllowed(ResumeConditionFailedLog)]
    public static void ResumeWhenOtherCoroutineSucceedsFailsTheParentWhenTheChildIsCancelled()
    {
        var resumed = false;
        CoroutineHandle? parent = null;

        Coroutine Parent()
        {
            var child = MultiTickCoroutineManager.StartCoroutine([new ResumeWhenTrue(() => false)]);
            child.Cancel();
            yield return child.ResumeWhenOtherCoroutineSucceeds();
            resumed = true;
        }

        Coroutine Outer()
        {
            parent = MultiTickCoroutineManager.StartCoroutine(Parent());
            yield return parent.ResumeWhenOtherCoroutineIsCompleted();
        }

        Outer().RunImmediatelyToCompletion(out var exceptions);

        Expect.IsFalse(resumed);
        Expect.IsTrue(parent!.Exception is OperationCanceledException);
        Expect.IsTrue(exceptions is { Count: 1 } && exceptions[0] is OperationCanceledException);
    }

    [Test]
    [WarningsAllowed(CoroutineFailedLog)]
    public static void NestedImmediateCompletionReportsExceptionsOnlyToItsOwnCaller()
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

        Expect.IsTrue(innerExceptions.Count == 1 && innerExceptions[0] == failure);
        Expect.IsNull(outerExceptions);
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
            child = MultiTickCoroutineManager.StartCoroutine(Child());
            childsParent = child.Parent;
            yield return new ResumeWhenTrue(() => false);
        }

        Coroutine Root()
        {
            parent = MultiTickCoroutineManager.StartCoroutine(Parent());
            yield return ResumeImmediately.Singleton;
            parent.Cancel();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Expect.IsNull(exceptions);
        Expect.IsNotNull(child);
        Expect.ReferencesAreEqual(parent, childsParent);
        Expect.IsFalse(childFinished);
    }

    [Test]
    public static void ChildStartedAfterNestedImmediateRunIsCancelledWithItsParent() =>
        ExpectChildStartedAfterNestedRunIsCancelledWithParent(() =>
            ImmediatelyDone().RunImmediatelyToCompletion(out _)
        );

    [Test]
    public static void CancellingACoroutineMarksItAndItsUnfinishedChildrenAsCancelled()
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
            finishedChild = MultiTickCoroutineManager.StartCoroutine(ImmediatelyDone());
            runningChild = MultiTickCoroutineManager.StartCoroutine(NeverResumes());
            yield return finishedChild.ResumeWhenOtherCoroutineIsCompleted();
            yield return new ResumeWhenTrue(() => false);
        }

        Coroutine Root()
        {
            parent = MultiTickCoroutineManager.StartCoroutine(Parent());
            yield return new ResumeAfterTicks(5);
            Expect.IsTrue(parent is { IsCompleted: false, IsCancelled: false });
            parent.Cancel();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Expect.IsNull(exceptions);
        Expect.IsTrue(parent is { IsCompleted: true, IsCancelled: true });
        Expect.IsTrue(runningChild is { IsCompleted: true, IsCancelled: true });
        Expect.IsTrue(finishedChild is { IsCompleted: true, IsCancelled: false });
    }

    // IsCompleted is still false while the callbacks are called.
    [Test]
    [WarningsAllowed(CoroutineFailedLog)]
    public static void CancellingACoroutineThatHasEndedDoesNotMarkItAsCancelled()
    {
        CoroutineHandle? finished = null;
        CoroutineHandle? failed = null;

        Coroutine Root()
        {
            finished = MultiTickCoroutineManager.StartCoroutine(
                ImmediatelyDone(),
                coroutineFinishedCallback: () => finished!.Cancel()
            );
            failed = MultiTickCoroutineManager.StartCoroutine(
                Throws(new InvalidOperationException("expected")),
                coroutineFailedCallback: _ => failed!.Cancel()
            );
            yield return finished.ResumeWhenOtherCoroutineIsCompleted();
            yield return failed.ResumeWhenOtherCoroutineIsCompleted();
            finished.Cancel();
        }

        Root().RunImmediatelyToCompletion(out _);

        Expect.IsTrue(finished is { IsCompleted: true, IsCancelled: false });
        Expect.IsTrue(failed is { IsCompleted: true, IsCancelled: false, HasException: true });
    }

    private const string FinishedCallbackFailedLog = "The finished callback of coroutine .* threw";
    private const string FailedCallbackFailedLog = "The failed callback of coroutine .* threw";

    [Test]
    [ErrorsAllowed(FinishedCallbackFailedLog)]
    public static void ThrowingFinishedCallbackIsCalledOnceAndDoesNotStopOtherCoroutines()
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
            handle = MultiTickCoroutineManager.StartCoroutine(
                ImmediatelyDone(),
                coroutineFinishedCallback: () =>
                {
                    callbackCalls++;
                    throw callbackFailure;
                }
            );
            _ = MultiTickCoroutineManager.StartCoroutine(Later());
            yield return handle.ResumeWhenOtherCoroutineIsCompleted();
            waiterResumed = true;
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Expect.AreEqual(1, callbackCalls);
        Expect.AreEqual(5, stepsOfLaterCoroutine);
        Expect.IsTrue(waiterResumed);
        Expect.IsTrue(handle is { IsCompleted: true, HasException: false });
        Expect.IsTrue(exceptions is { Count: 1 } && exceptions[0] == callbackFailure);
    }

    [Test]
    [WarningsAllowed(CoroutineFailedLog)]
    [ErrorsAllowed(FailedCallbackFailedLog, FinishedCallbackFailedLog)]
    public static void ThrowingFailedCallbackDoesNotPreventFinishedCallbackOrCompletion()
    {
        InvalidOperationException failure = new("coroutine");
        InvalidOperationException failedCallbackFailure = new("failed callback");
        InvalidOperationException finishedCallbackFailure = new("finished callback");
        var failedCalls = 0;
        var finishedCalls = 0;
        CoroutineHandle? handle = null;

        Coroutine Root()
        {
            handle = MultiTickCoroutineManager.StartCoroutine(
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

        Expect.AreEqual(1, failedCalls);
        Expect.AreEqual(1, finishedCalls);
        Expect.IsTrue(handle is { IsCompleted: true } && handle.Exception == failure);
        Expect.IsTrue(
            exceptions is { Count: 3 }
                && exceptions[0] == failure
                && exceptions[1] == failedCallbackFailure
                && exceptions[2] == finishedCallbackFailure
        );
    }

    [Test]
    [ErrorsAllowed(FinishedCallbackFailedLog)]
    public static void ChildStartedAfterThrowingCallbackIsCancelledWithItsParent()
    {
        static Coroutine StartsCoroutineWithThrowingCallback()
        {
            _ = MultiTickCoroutineManager.StartCoroutine(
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

    [Test]
    [WarningsAllowed(ResumeConditionFailedLog)]
    public static void ThrowingResumeConditionFailsItsCoroutineOnceAndDoesNotStopOtherCoroutines()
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
            handle = MultiTickCoroutineManager.StartCoroutine(
                WaitsOnThrowingCondition(),
                coroutineFinishedCallback: () => events.Add("finished"),
                coroutineFailedCallback: e =>
                    events.Add(e == conditionFailure ? "failed" : "failed with another exception")
            );
            _ = MultiTickCoroutineManager.StartCoroutine(Later());
            yield return handle.ResumeWhenOtherCoroutineIsCompleted();
            waiterResumed = true;
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Expect.AreEqual(1, conditionChecks);
        Expect.AreEqual(5, stepsOfLaterCoroutine);
        Expect.IsFalse(resumedAfterCondition);
        Expect.IsTrue(waiterResumed);
        Expect.AreEqual("finally, failed, finished", string.Join(", ", events));
        Expect.IsTrue(handle is { IsCompleted: true } && handle.Exception == conditionFailure);
        Expect.IsTrue(exceptions is { Count: 1 } && exceptions[0] == conditionFailure);
    }

    [Test]
    [WarningsAllowed(ResumeConditionFailedLog)]
    public static void YieldingNullFailsTheCoroutine()
    {
        List<string> events = [];

        Coroutine YieldsNull()
        {
            yield return null!;
            events.Add("resumed");
        }

        YieldsNull().RunImmediatelyToCompletion(out var exceptions);

        Expect.IsEmpty(events);
        Expect.IsTrue(exceptions is { Count: 1 } && exceptions[0] is NullReferenceException);
    }

    // A coroutine that fails on its resume condition is suspended, so disposing it runs its
    // finally blocks, which can throw too.
    [Test]
    [WarningsAllowed(ResumeConditionFailedLog)]
    [ErrorsAllowed(CleanupFailedLog)]
    public static void ThrowingFinallyBlockAfterThrowingResumeConditionDoesNotPreventCompletion()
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
            handle = MultiTickCoroutineManager.StartCoroutine(
                ThrowsInFinally(),
                coroutineFinishedCallback: () => finishedCalls++,
                coroutineFailedCallback: _ => failedCalls++
            );
            yield return handle.ResumeWhenOtherCoroutineIsCompleted();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Expect.AreEqual(1, failedCalls);
        Expect.AreEqual(1, finishedCalls);
        Expect.IsTrue(handle is { IsCompleted: true } && handle.Exception == conditionFailure);
        Expect.IsTrue(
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

    [Test]
    [ErrorsAllowed(CleanupFailedLog)]
    public static void ThrowingFinallyBlockDoesNotStopCancellationOfSiblingsAndParent()
    {
        CoroutineHandle? parent = null;
        CoroutineHandle? throwingChild = null;
        CoroutineHandle? sibling = null;
        var throwingChildFinishedCalls = 0;
        List<string> disposed = [];
        Exception? cancelException = null;

        Coroutine Parent()
        {
            throwingChild = MultiTickCoroutineManager.StartCoroutine(
                NeverResumesAndRunsWhenDisposed(() =>
                {
                    disposed.Add("throwing child");
                    throw new InvalidOperationException("expected");
                }),
                coroutineFinishedCallback: () => throwingChildFinishedCalls++
            );
            sibling = MultiTickCoroutineManager.StartCoroutine(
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
            parent = MultiTickCoroutineManager.StartCoroutine(Parent());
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

        Expect.IsNull(cancelException);
        Expect.AreEqual("throwing child, sibling, parent", string.Join(", ", disposed));
        Expect.IsTrue(throwingChild is { IsCompleted: true, IsCancelled: true });
        Expect.IsTrue(sibling is { IsCompleted: true, IsCancelled: true });
        Expect.IsTrue(parent is { IsCompleted: true, IsCancelled: true });
        Expect.AreEqual(0, throwingChildFinishedCalls);
    }

    [Test]
    public static void FinallyBlockCancellingItsParentDoesNotStopCancellationOfSiblings()
    {
        CoroutineHandle? parent = null;
        CoroutineHandle? sibling = null;
        var childDisposals = 0;

        Coroutine Parent()
        {
            _ = MultiTickCoroutineManager.StartCoroutine(
                NeverResumesAndRunsWhenDisposed(() =>
                {
                    childDisposals++;
                    parent!.Cancel();
                })
            );
            sibling = MultiTickCoroutineManager.StartCoroutine(
                NeverResumesAndRunsWhenDisposed(() => { })
            );
            yield return new ResumeWhenTrue(() => false);
        }

        Coroutine Root()
        {
            parent = MultiTickCoroutineManager.StartCoroutine(Parent());
            yield return new ResumeAfterTicks(3);
            parent.Cancel();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Expect.IsNull(exceptions);
        Expect.AreEqual(1, childDisposals);
        Expect.IsTrue(sibling is { IsCompleted: true, IsCancelled: true });
        Expect.IsTrue(parent is { IsCompleted: true, IsCancelled: true });
    }

    [Test]
    [ErrorsAllowed(
        @"RunCoroutineImmediatelyToCompletion aborted after \d+ iterations",
        CleanupFailedLog
    )]
    public static void GivingUpOnImmediateCompletionCancelsEveryCoroutineAndReportsCleanupFailures()
    {
        InvalidOperationException rootFailure = new("root");
        InvalidOperationException firstFailure = new("first");
        CoroutineHandle? first = null;
        CoroutineHandle? second = null;

        Coroutine Root()
        {
            first = MultiTickCoroutineManager.StartCoroutineWithoutParent(
                NeverResumesAndRunsWhenDisposed(() => throw firstFailure)
            );
            second = MultiTickCoroutineManager.StartCoroutineWithoutParent(
                NeverResumesAndRunsWhenDisposed(() => { })
            );
            foreach (var condition in NeverResumesAndRunsWhenDisposed(() => throw rootFailure))
            {
                yield return condition;
            }
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Expect.IsTrue(first is { IsCompleted: true, IsCancelled: true });
        Expect.IsTrue(second is { IsCompleted: true, IsCancelled: true });
        Expect.IsTrue(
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
            handle = MultiTickCoroutineManager.StartCoroutine(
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

    [Test]
    public static void CoroutineCancelledWhileRunningRunsItsFinallyBlocksAtItsNextYield()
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

        Expect.AreEqual("before yield, finally, root done", string.Join(", ", events));
        Expect.IsTrue(handle is { IsCompleted: true, IsCancelled: true, HasException: false });
        Expect.IsNull(exceptions);
    }

    [Test]
    public static void CoroutineCancelledWhileRunningThatEndsDoesNotCallItsCallbacks()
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

        Expect.AreEqual("end, finally, root done", string.Join(", ", events));
        Expect.IsTrue(handle is { IsCompleted: true, IsCancelled: true, HasException: false });
        Expect.IsNull(exceptions);
    }

    [Test]
    [ErrorsAllowed("Coroutine .* threw an exception after it was cancelled")]
    public static void CoroutineCancelledWhileRunningThatThrowsOnlyReportsTheException()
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

        Expect.AreEqual("finally, root done", string.Join(", ", events));
        Expect.IsTrue(handle is { IsCompleted: true, IsCancelled: true, HasException: false });
        Expect.IsTrue(exceptions is { Count: 1 } && exceptions[0] == failure);
    }

    [Test]
    [ErrorsAllowed(CleanupFailedLog)]
    public static void ThrowingFinallyBlockOfCoroutineCancelledWhileRunningIsReported()
    {
        InvalidOperationException failure = new("expected");

        var handle = RunSelfCancellingCoroutine(
            _ => NeverResumesAndRunsWhenDisposed(() => throw failure),
            out var events,
            out var exceptions
        );

        Expect.AreEqual("root done", string.Join(", ", events));
        Expect.IsTrue(handle is { IsCompleted: true, IsCancelled: true, HasException: false });
        Expect.IsTrue(exceptions is { Count: 1 } && exceptions[0] == failure);
    }

    [Test]
    public static void CoroutinesStartedByACancelledCoroutineNeverRun()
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
                startedBeforeYield = MultiTickCoroutineManager.StartCoroutine(Child(events));
                yield return ResumeImmediately.Singleton;
            }
            finally
            {
                startedInFinally = MultiTickCoroutineManager.StartCoroutine(Child(events));
            }
        }

        _ = RunSelfCancellingCoroutine(StartsChildren, out var events, out var exceptions);

        Expect.AreEqual("root done", string.Join(", ", events));
        Expect.IsTrue(startedBeforeYield is { IsCompleted: true, IsCancelled: true });
        Expect.IsTrue(startedInFinally is { IsCompleted: true, IsCancelled: true });
        Expect.IsNull(exceptions);
    }

    [Test]
    public static void ChildCancellingItsParentRunsTheFinallyBlocksOfBoth()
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
            child = MultiTickCoroutineManager.StartCoroutine(Child());
            foreach (var condition in NeverResumesAndRunsWhenDisposed(() => disposed.Add("parent")))
            {
                yield return condition;
            }
        }

        Coroutine Root()
        {
            parent = MultiTickCoroutineManager.StartCoroutine(Parent());
            yield return parent.ResumeWhenOtherCoroutineIsCompleted();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Expect.AreEqual("parent, child", string.Join(", ", disposed));
        Expect.IsTrue(parent is { IsCompleted: true, IsCancelled: true });
        Expect.IsTrue(child is { IsCompleted: true, IsCancelled: true });
        Expect.IsNull(exceptions);
    }
}
