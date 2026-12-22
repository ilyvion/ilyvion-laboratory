// PausedCoroutinesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class PausedCoroutinesTests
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

    private static void Tick(MultiTickCoroutineManager manager, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            manager.GameComponentTick();
        }
    }

    [Test]
    public static void APausedCoroutineContinuesWhereItWasOnceUnpaused() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var count = 0;
            var handle = MultiTickCoroutineManager.StartCoroutine(Counts(() => count++));
            Expect.IsFalse(handle.IsPaused);
            Tick(manager, 2);

            handle.Pause();
            handle.Pause();
            Tick(manager, 3);
            Expect.IsTrue(handle is { IsPaused: true, IsCompleted: false });
            Expect.AreEqual(2, count);

            handle.Unpause();
            Expect.IsFalse(handle.IsPaused);
            Tick(manager, 2);
            Expect.AreEqual(4, count);
        });

    [Test]
    public static void ACoroutinePausedBeforeItsFirstTickDoesNotStart() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var count = 0;
            var handle = MultiTickCoroutineManager.StartCoroutine(Counts(() => count++));
            handle.Pause();

            Tick(manager, 2);
            Expect.IsFalse(handle.IsStarted);
            Expect.AreEqual(0, count);

            handle.Unpause();
            Tick(manager, 1);
            Expect.AreEqual(1, count);
        });

    [Test]
    public static void PausingFreezesTheRemainingTicksOfResumeAfterTicks() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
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
                    Tick(manager, 1);
                    ticks++;
                }
                return ticks;
            }

            var expected = TicksUntilCompleted(MultiTickCoroutineManager.StartCoroutine(Waits()));

            var paused = MultiTickCoroutineManager.StartCoroutine(Waits());
            Tick(manager, 3);
            paused.Pause();
            Tick(manager, 20);
            Expect.IsFalse(paused.IsCompleted);
            paused.Unpause();

            Expect.AreEqual(expected - 3, TicksUntilCompleted(paused));
        });

    [Test]
    public static void PausingDoesNotCheckTheResumeCondition() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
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

            var handle = MultiTickCoroutineManager.StartCoroutine(Waits());
            Tick(manager, 2);
            var checksBefore = checks;
            handle.Pause();
            Tick(manager, 3);

            Expect.AreEqual(1, checksBefore);
            Expect.AreEqual(1, checks);
        });

    [Test]
    public static void PausingACoroutinePausesItsDescendantsAndKeepsTheirOwnPauses() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var childCount = 0;
            var grandchildCount = 0;
            CoroutineHandle? child = null;
            CoroutineHandle? grandchild = null;

            Coroutine Child()
            {
                grandchild = MultiTickCoroutineManager.StartCoroutine(
                    Counts(() => grandchildCount++)
                );
                while (true)
                {
                    childCount++;
                    yield return ResumeImmediately.Singleton;
                }
            }

            Coroutine Parent()
            {
                child = MultiTickCoroutineManager.StartCoroutine(Child());
                yield return new ResumeWhenTrue(() => false);
            }

            var parent = MultiTickCoroutineManager.StartCoroutine(Parent());
            Tick(manager, 1);
            Expect.AreEqual(1, childCount);
            Expect.AreEqual(1, grandchildCount);

            parent.Pause();
            Tick(manager, 3);
            Expect.IsTrue(child!.IsPaused);
            Expect.IsTrue(grandchild!.IsPaused);
            Expect.AreEqual(1, childCount);
            Expect.AreEqual(1, grandchildCount);

            // Unpausing a child doesn't override its parent's pause.
            child.Unpause();
            Expect.IsTrue(child.IsPaused);

            grandchild.Pause();
            parent.Unpause();
            Tick(manager, 2);
            Expect.IsFalse(child.IsPaused);
            Expect.IsTrue(grandchild.IsPaused);
            Expect.AreEqual(3, childCount);
            Expect.AreEqual(1, grandchildCount);
        });

    [Test]
    public static void ACoroutinePausingItselfStopsAtItsNextYieldAlongWithChildrenItStartsAfter() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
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
                child = MultiTickCoroutineManager.StartCoroutine(Child());
                yield return ResumeImmediately.Singleton;
                events.Add("after yield");
            }

            self = MultiTickCoroutineManager.StartCoroutine(PausesItself());
            Tick(manager, 3);
            Expect.AreEqual("after pausing", string.Join(", ", events));
            Expect.IsTrue(child!.IsPaused);

            self.Unpause();
            Tick(manager, 3);
            Expect.AreEqual("after pausing, after yield, child", string.Join(", ", events));
            Expect.IsTrue(self.IsCompleted);
        });

    // A completed coroutine can't be unpaused any more, so its children would be stuck forever.
    [Test]
    public static void AChildOutlivingItsPausedParentResumesWhenTheParentCompletes() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var childCount = 0;
            var pausedDuringLastStep = false;
            CoroutineHandle? parent = null;
            CoroutineHandle? child = null;

            Coroutine Parent()
            {
                child = MultiTickCoroutineManager.StartCoroutine(Counts(() => childCount++));
                yield return ResumeImmediately.Singleton;
                parent!.Pause();
                pausedDuringLastStep = child.IsPaused;
            }

            parent = MultiTickCoroutineManager.StartCoroutine(Parent());
            Tick(manager, 2);
            Expect.IsTrue(pausedDuringLastStep);
            Expect.IsTrue(parent is { IsCompleted: true, IsPaused: false });
            Expect.IsFalse(child!.IsPaused);

            var countBefore = childCount;
            Tick(manager, 2);
            Expect.AreEqual(countBefore + 2, childCount);

            // Pausing the completed parent has no effect.
            parent.Pause();
            Expect.IsFalse(parent.IsPaused);
            Expect.IsFalse(child.IsPaused);
        });

    [Test]
    public static void CancellingAPausedCoroutineRunsTheFinallyBlocksOfItAndItsChildren() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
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

            var handle = MultiTickCoroutineManager.StartCoroutine(Parent());
            Tick(manager, 1);
            handle.Pause();
            Tick(manager, 1);
            handle.Cancel();

            Expect.AreEqual("child, parent", string.Join(", ", disposed));
            Expect.IsTrue(handle is { IsCompleted: true, IsCancelled: true, IsPaused: false });
        });

    // The update is shared, so a paused coroutine that waits for it must not hold it up for others.
    [Test]
    public static void PausingACoroutineDoesNotPauseTheCachedValueUpdateItRequested() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            static Coroutine Updater(AnyBoxed<int> box)
            {
                yield return new ResumeAfterTicks(3);
                box.Value = 7;
            }

            var previousTick = CacheClock.CurrentTick;
            CacheClock.CurrentTick = () => 0;
            try
            {
                MultiTickCachedValue<int> cached = new(42, Updater);
                var resumed = false;
                CoroutineHandle? update = null;

                Coroutine RequestsUpdate()
                {
                    update = cached.ForceUpdate();
                    yield return update.ResumeWhenOtherCoroutineIsCompleted();
                    resumed = true;
                }

                var requester = MultiTickCoroutineManager.StartCoroutine(RequestsUpdate());
                Tick(manager, 1);
                requester.Pause();
                Expect.IsFalse(update!.IsPaused);

                Tick(manager, 10);
                Expect.IsTrue(update.IsCompleted);
                Expect.AreEqual(7, cached.Value);
                Expect.IsFalse(resumed);

                requester.Unpause();
                Tick(manager, 1);
                Expect.IsTrue(resumed);
            }
            finally
            {
                CacheClock.CurrentTick = previousTick;
            }
        });

    [Test]
    [ErrorsAllowed(AbortedOnPausedLog)]
    public static void AnImmediateRunWaitingForAPausedCoroutineGivesUpAtOnce() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var childCount = 0;
            var waiterResumed = false;
            var waiterDisposed = false;
            CoroutineHandle? child = null;

            Coroutine Parent()
            {
                child = MultiTickCoroutineManager.StartCoroutine(Counts(() => childCount++));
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

            var parent = MultiTickCoroutineManager.StartCoroutine(Parent());
            Tick(manager, 1);
            parent.Pause();

            Waiter().RunImmediatelyToCompletion(out var exceptions);

            Expect.IsNull(exceptions);
            Expect.IsFalse(waiterResumed);
            Expect.IsTrue(waiterDisposed);
            Expect.AreEqual(1, childCount);
            Expect.IsTrue(child is { IsCompleted: false, IsPaused: true });

            parent.Unpause();
            Tick(manager, 1);
            Expect.AreEqual(2, childCount);
        });

    [Test]
    [ErrorsAllowed(AbortedOnPausedLog)]
    public static void AnImmediateRunWhoseOwnCoroutineStaysPausedGivesUpAtOnce()
    {
        CoroutineHandle? child = null;

        Coroutine Root()
        {
            child = MultiTickCoroutineManager.StartCoroutine(Counts(() => { }));
            child.Pause();
            yield return child.ResumeWhenOtherCoroutineIsCompleted();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Expect.IsNull(exceptions);
        Expect.IsTrue(child is { IsCancelled: true });
    }

    [Test]
    public static void AnImmediateRunCompletesWhenOneOfItsCoroutinesUnpausesAnother()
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
            child = MultiTickCoroutineManager.StartCoroutine(Child());
            child.Pause();
            _ = MultiTickCoroutineManager.StartCoroutine(UnpausesLater(child));
            yield return child.ResumeWhenOtherCoroutineIsCompleted();
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Expect.IsNull(exceptions);
        Expect.IsTrue(child is { IsCompleted: true, IsCancelled: false });
    }

    // The awaited coroutine isn't needed as long as the one waiting for it can't continue.
    [Test]
    [ErrorsAllowed(AbortedOnPausedLog)]
    public static void AnImmediateRunDoesNotRunWhatOnlyAPausedCoroutineWaitsFor() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var count = 0;
            var awaited = MultiTickCoroutineManager.StartCoroutine(Counts(() => count++));
            var paused = MultiTickCoroutineManager.StartCoroutine(WaitsFor(awaited, () => { }));
            Tick(manager, 2);
            paused.Pause();
            var countBefore = count;

            WaitsFor(paused, () => { }).RunImmediatelyToCompletion(out _);

            Expect.AreEqual(countBefore, count);
        });
}
