// LeavingGameCoroutinesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

// Regression guard: a game's coroutines were abandoned when the player left it, so their
// finally blocks never ran and their handles never completed.
public sealed class LeavingGameCoroutinesTests : CoroutineTestBase
{
    private const string CleanupFailedLog = "Disposing coroutine .* threw";

    private static Coroutine NeverResumes(Action onDispose)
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
    public void LeavingTheGameCancelsEveryCoroutineEvenWhenAFinallyBlockThrows() =>
        WithScheduler(scheduler =>
        {
            List<string> disposed = [];
            var first = CoroutineScheduler.StartCoroutine(
                NeverResumes(() =>
                {
                    disposed.Add("first");
                    throw new InvalidOperationException("expected");
                })
            );
            var second = CoroutineScheduler.StartCoroutine(
                NeverResumes(() => disposed.Add("second"))
            );
            scheduler.Tick();
            var notStarted = CoroutineScheduler.StartCoroutine(NeverResumes(() => { }));

            scheduler.CancelAllAndRefuseNew();
            scheduler.CancelAllAndRefuseNew();

            Assert.Equal("first, second", string.Join(", ", disposed));
            Assert.True(first is { IsCompleted: true, IsCancelled: true });
            Assert.True(second is { IsCompleted: true, IsCancelled: true });
            Assert.True(notStarted is { IsCompleted: true, IsCancelled: true });
        });

    [Fact]
    public void LeavingTheGameCancelsPausedCoroutines() =>
        WithScheduler(scheduler =>
        {
            var disposals = 0;
            var handle = CoroutineScheduler.StartCoroutine(NeverResumes(() => disposals++));
            scheduler.Tick();
            handle.Pause();

            scheduler.CancelAllAndRefuseNew();

            Assert.Equal(1, disposals);
            Assert.True(handle is { IsCompleted: true, IsCancelled: true, IsPaused: false });
        });

    [Fact]
    public void CoroutinesStartedWhileLeavingTheGameAreCancelledAndNeverRun() =>
        WithScheduler(scheduler =>
        {
            var ran = false;
            CoroutineHandle? startedInFinally = null;

            Coroutine Runs()
            {
                ran = true;
                yield return ResumeImmediately.Singleton;
            }

            _ = CoroutineScheduler.StartCoroutine(
                NeverResumes(() => startedInFinally = CoroutineScheduler.StartCoroutine(Runs()))
            );
            scheduler.Tick();

            scheduler.CancelAllAndRefuseNew();
            var startedAfterwards = CoroutineScheduler.StartCoroutine(Runs());
            scheduler.Tick();

            Assert.True(startedInFinally is { IsCompleted: true, IsCancelled: true });
            Assert.True(startedAfterwards is { IsCompleted: true, IsCancelled: true });
            Assert.False(ran);
        });

    [Fact]
    public void ImmediateCompletionStillWorksWhileLeavingTheGame() =>
        WithScheduler(scheduler =>
        {
            var childFinished = false;

            Coroutine Child()
            {
                yield return ResumeImmediately.Singleton;
                childFinished = true;
            }

            Coroutine Parent()
            {
                yield return Child().ResumeWhenOtherCoroutineIsCompleted();
            }

            scheduler.CancelAllAndRefuseNew();
            Parent().RunImmediatelyToCompletion(out var exceptions);

            Assert.Null(exceptions);
            Assert.True(childFinished);
        });

    [Fact]
    public void ACoroutineCanLeaveTheGameWhileTheManagerIsRunning() =>
        WithScheduler(scheduler =>
        {
            var disposals = 0;
            var laterRan = false;
            CoroutineHandle? startedAfterLeaving = null;

            Coroutine Leaves()
            {
                yield return ResumeImmediately.Singleton;
                scheduler.CancelAllAndRefuseNew();
                startedAfterLeaving = CoroutineScheduler.StartCoroutine(Later());
            }

            Coroutine Later()
            {
                yield return ResumeImmediately.Singleton;
                laterRan = true;
            }

            var earlier = CoroutineScheduler.StartCoroutine(NeverResumes(() => disposals++));
            _ = CoroutineScheduler.StartCoroutine(Leaves());
            var later = CoroutineScheduler.StartCoroutine(Later());

            scheduler.Tick();
            scheduler.Tick();
            scheduler.Tick();

            Assert.Equal(1, disposals);
            Assert.False(laterRan);
            Assert.True(earlier is { IsCompleted: true, IsCancelled: true });
            Assert.True(later is { IsCompleted: true, IsCancelled: true });
            Assert.True(startedAfterLeaving is { IsCompleted: true, IsCancelled: true });
        });
}
