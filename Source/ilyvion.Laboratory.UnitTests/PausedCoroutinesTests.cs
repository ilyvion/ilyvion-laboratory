// PausedCoroutinesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class PausedCoroutinesTests : CoroutineTestBase
{
    // Only matches giving up early, not after running out of iterations.
    private const string AbortedOnPausedLog =
        "RunCoroutineImmediatelyToCompletion aborted because nothing it runs can continue";

    private static Coroutine Counts(Action count)
    {
        while (true)
        {
            count();
            yield return ResumeImmediately.Singleton;
        }
    }

    private static Coroutine WaitsFor(CoroutineHandle handle, Action onResumed)
    {
        yield return handle.ResumeWhenOtherCoroutineIsCompleted();
        onResumed();
    }

    private static void Tick(CoroutineScheduler scheduler, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            scheduler.Tick();
        }
    }

    [Fact]
    public void APausedCoroutineContinuesWhereItWasOnceUnpaused() =>
        WithScheduler(scheduler =>
        {
            var count = 0;
            var handle = CoroutineScheduler.StartCoroutine(Counts(() => count++));
            Assert.False(handle.IsPaused);
            Tick(scheduler, 2);

            handle.Pause();
            handle.Pause();
            Tick(scheduler, 3);
            Assert.True(handle is { IsPaused: true, IsCompleted: false });
            Assert.Equal(2, count);

            handle.Unpause();
            Assert.False(handle.IsPaused);
            Tick(scheduler, 2);
            Assert.Equal(4, count);
        });

    [Fact]
    public void ACoroutinePausedBeforeItsFirstTickDoesNotStart() =>
        WithScheduler(scheduler =>
        {
            var count = 0;
            var handle = CoroutineScheduler.StartCoroutine(Counts(() => count++));
            handle.Pause();

            Tick(scheduler, 2);
            Assert.False(handle.IsStarted);
            Assert.Equal(0, count);

            handle.Unpause();
            Tick(scheduler, 1);
            Assert.Equal(1, count);
        });

    [Fact]
    public void PausingFreezesTheRemainingTicksOfResumeAfterTicks() =>
        WithScheduler(scheduler =>
        {
            static Coroutine Waits()
            {
                yield return new ResumeAfterTicks(5);
            }

            int TicksUntilCompleted(CoroutineHandle handle)
            {
                var ticks = 0;
                while (!handle.IsCompleted && ticks < 100)
                {
                    Tick(scheduler, 1);
                    ticks++;
                }
                return ticks;
            }

            var expected = TicksUntilCompleted(CoroutineScheduler.StartCoroutine(Waits()));

            var paused = CoroutineScheduler.StartCoroutine(Waits());
            Tick(scheduler, 3);
            paused.Pause();
            Tick(scheduler, 20);
            Assert.False(paused.IsCompleted);
            paused.Unpause();

            Assert.Equal(expected - 3, TicksUntilCompleted(paused));
        });

    [Fact]
    public void PausingDoesNotCheckTheResumeCondition() =>
        WithScheduler(scheduler =>
        {
            var checks = 0;

            Coroutine Waits()
            {
                yield return new ResumeWhenTrue(() =>
                {
                    checks++;
                    return false;
                });
            }

            var handle = CoroutineScheduler.StartCoroutine(Waits());
            Tick(scheduler, 2);
            var checksBefore = checks;
            handle.Pause();
            Tick(scheduler, 3);

            Assert.Equal(1, checksBefore);
            Assert.Equal(1, checks);
        });

    [Fact]
    public void PausingACoroutinePausesItsDescendantsAndKeepsTheirOwnPauses() =>
        WithScheduler(scheduler =>
        {
            var childCount = 0;
            var grandchildCount = 0;
            CoroutineHandle? child = null;
            CoroutineHandle? grandchild = null;

            Coroutine Child()
            {
                grandchild = CoroutineScheduler.StartCoroutine(Counts(() => grandchildCount++));
                while (true)
                {
                    childCount++;
                    yield return ResumeImmediately.Singleton;
                }
            }

            Coroutine Parent()
            {
                child = CoroutineScheduler.StartCoroutine(Child());
                yield return new ResumeWhenTrue(() => false);
            }

            var parent = CoroutineScheduler.StartCoroutine(Parent());
            Tick(scheduler, 1);
            Assert.Equal(1, childCount);
            Assert.Equal(1, grandchildCount);

            parent.Pause();
            Tick(scheduler, 3);
            Assert.True(child!.IsPaused);
            Assert.True(grandchild!.IsPaused);
            Assert.Equal(1, childCount);
            Assert.Equal(1, grandchildCount);

            // Unpausing a child doesn't override its parent's pause.
            child.Unpause();
            Assert.True(child.IsPaused);

            grandchild.Pause();
            parent.Unpause();
            Tick(scheduler, 2);
            Assert.False(child.IsPaused);
            Assert.True(grandchild.IsPaused);
            Assert.Equal(3, childCount);
            Assert.Equal(1, grandchildCount);
        });

    [Fact]
    public void ACoroutinePausingItselfStopsAtItsNextYieldAlongWithChildrenItStartsAfter() =>
        WithScheduler(scheduler =>
        {
            List<string> events = [];
            CoroutineHandle? self = null;
            CoroutineHandle? child = null;

            Coroutine Child()
            {
                events.Add("child");
                yield return ResumeImmediately.Singleton;
            }

            Coroutine PausesItself()
            {
                self!.Pause();
                events.Add("after pausing");
                child = CoroutineScheduler.StartCoroutine(Child());
                yield return ResumeImmediately.Singleton;
                events.Add("after yield");
            }

            self = CoroutineScheduler.StartCoroutine(PausesItself());
            Tick(scheduler, 3);
            Assert.Equal("after pausing", string.Join(", ", events));
            Assert.True(child!.IsPaused);

            self.Unpause();
            Tick(scheduler, 3);
            Assert.Equal("after pausing, after yield, child", string.Join(", ", events));
            Assert.True(self.IsCompleted);
        });

    // A completed coroutine can't be unpaused any more, so its children would be stuck forever.
    [Fact]
    public void AChildOutlivingItsPausedParentResumesWhenTheParentCompletes() =>
        WithScheduler(scheduler =>
        {
            var childCount = 0;
            var pausedDuringLastStep = false;
            CoroutineHandle? parent = null;
            CoroutineHandle? child = null;

            Coroutine Parent()
            {
                child = CoroutineScheduler.StartCoroutine(Counts(() => childCount++));
                yield return ResumeImmediately.Singleton;
                parent!.Pause();
                pausedDuringLastStep = child.IsPaused;
            }

            parent = CoroutineScheduler.StartCoroutine(Parent());
            Tick(scheduler, 2);
            Assert.True(pausedDuringLastStep);
            Assert.True(parent is { IsCompleted: true, IsPaused: false });
            Assert.False(child!.IsPaused);

            var countBefore = childCount;
            Tick(scheduler, 2);
            Assert.Equal(countBefore + 2, childCount);

            // Pausing the completed parent has no effect.
            parent.Pause();
            Assert.False(parent.IsPaused);
            Assert.False(child.IsPaused);
        });

    [Fact]
    public void CancellingAPausedCoroutineRunsTheFinallyBlocksOfItAndItsChildren() =>
        WithScheduler(scheduler =>
        {
            List<string> disposed = [];

            Coroutine Child()
            {
                try
                {
                    yield return new ResumeWhenTrue(() => false);
                }
                finally
                {
                    disposed.Add("child");
                }
            }

            Coroutine Parent()
            {
                try
                {
                    yield return Child().ResumeWhenOtherCoroutineIsCompleted();
                }
                finally
                {
                    disposed.Add("parent");
                }
            }

            var handle = CoroutineScheduler.StartCoroutine(Parent());
            Tick(scheduler, 1);
            handle.Pause();
            Tick(scheduler, 1);
            handle.Cancel();

            Assert.Equal("child, parent", string.Join(", ", disposed));
            Assert.True(handle is { IsCompleted: true, IsCancelled: true, IsPaused: false });
        });

    // The update is shared, so a paused coroutine that waits for it must not hold it up for others.
    [Fact]
    public void PausingACoroutineDoesNotPauseTheCachedValueUpdateItRequested() =>
        WithScheduler(scheduler =>
        {
            static Coroutine Updater(AnyBoxed<int> box)
            {
                yield return new ResumeAfterTicks(3);
                box.Value = 7;
            }

            MultiTickCachedValue<int> cached = new(42, Updater);
            var resumed = false;
            CoroutineHandle? update = null;

            Coroutine RequestsUpdate()
            {
                update = cached.ForceUpdate();
                yield return update.ResumeWhenOtherCoroutineIsCompleted();
                resumed = true;
            }

            var requester = CoroutineScheduler.StartCoroutine(RequestsUpdate());
            Tick(scheduler, 1);
            requester.Pause();
            Assert.False(update!.IsPaused);

            Tick(scheduler, 10);
            Assert.True(update.IsCompleted);
            Assert.Equal(7, cached.Value);
            Assert.False(resumed);

            requester.Unpause();
            Tick(scheduler, 1);
            Assert.True(resumed);
        });

    [Fact]
    [ErrorsExpected(AbortedOnPausedLog)]
    public void AnImmediateRunWaitingForAPausedCoroutineGivesUpAtOnce() =>
        WithScheduler(scheduler =>
        {
            var childCount = 0;
            var waiterResumed = false;
            var waiterDisposed = false;
            CoroutineHandle? child = null;

            Coroutine Parent()
            {
                child = CoroutineScheduler.StartCoroutine(Counts(() => childCount++));
                yield return new ResumeWhenTrue(() => false);
            }

            Coroutine Waiter()
            {
                try
                {
                    yield return child!.ResumeWhenOtherCoroutineIsCompleted();
                    waiterResumed = true;
                }
                finally
                {
                    waiterDisposed = true;
                }
            }

            var parent = CoroutineScheduler.StartCoroutine(Parent());
            Tick(scheduler, 1);
            parent.Pause();

            Waiter().RunImmediatelyToCompletion(out var exceptions);

            Assert.Null(exceptions);
            Assert.False(waiterResumed);
            Assert.True(waiterDisposed);
            Assert.Equal(1, childCount);
            Assert.True(child is { IsCompleted: false, IsPaused: true });

            parent.Unpause();
            Tick(scheduler, 1);
            Assert.Equal(2, childCount);
        });

    [Fact]
    [ErrorsExpected(AbortedOnPausedLog)]
    public void AnImmediateRunWhoseOwnCoroutineStaysPausedGivesUpAtOnce()
    {
        CoroutineHandle? child = null;

        Coroutine Root()
        {
            child = CoroutineScheduler.StartCoroutine(Counts(() => { }));
            child.Pause();
            yield return child.ResumeWhenOtherCoroutineIsCompleted();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Assert.Null(exceptions);
        Assert.True(child is { IsCancelled: true });
    }

    [Fact]
    public void AnImmediateRunCompletesWhenOneOfItsCoroutinesUnpausesAnother()
    {
        CoroutineHandle? child = null;

        static Coroutine Child()
        {
            yield return ResumeImmediately.Singleton;
        }

        static Coroutine UnpausesLater(CoroutineHandle handle)
        {
            yield return new ResumeAfterTicks(10);
            handle.Unpause();
        }

        Coroutine Root()
        {
            child = CoroutineScheduler.StartCoroutine(Child());
            child.Pause();
            _ = CoroutineScheduler.StartCoroutine(UnpausesLater(child));
            yield return child.ResumeWhenOtherCoroutineIsCompleted();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Assert.Null(exceptions);
        Assert.True(child is { IsCompleted: true, IsCancelled: false });
    }

    // The awaited coroutine isn't needed as long as the one waiting for it can't continue.
    [Fact]
    [ErrorsExpected(AbortedOnPausedLog)]
    public void AnImmediateRunDoesNotRunWhatOnlyAPausedCoroutineWaitsFor() =>
        WithScheduler(scheduler =>
        {
            var count = 0;
            var awaited = CoroutineScheduler.StartCoroutine(Counts(() => count++));
            var paused = CoroutineScheduler.StartCoroutine(WaitsFor(awaited, () => { }));
            Tick(scheduler, 2);
            paused.Pause();
            var countBefore = count;

            WaitsFor(paused, () => { }).RunImmediatelyToCompletion(out _);

            Assert.Equal(countBefore, count);
        });
}
