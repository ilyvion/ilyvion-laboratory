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
}
