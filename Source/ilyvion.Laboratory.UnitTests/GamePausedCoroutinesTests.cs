// GamePausedCoroutinesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class GamePausedCoroutinesTests : CoroutineTestBase
{
    private const float StepInterval = CoroutineScheduler.PausedStepInterval;

    private static Coroutine Counts(Action count)
    {
        while (true)
        {
            count();
            yield return ResumeImmediately.Singleton;
        }
    }

    // Goes through frames that each last exactly as long as a step.
    private static void UpdatePaused(CoroutineScheduler scheduler, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            scheduler.Update(isGamePaused: true, StepInterval);
        }
    }

    [Fact]
    public void OnlyCoroutinesThatOptedInRunWhileTheGameIsPaused() =>
        WithScheduler(scheduler =>
        {
            var normalCount = 0;
            var optedInCount = 0;
            var normal = CoroutineScheduler.StartCoroutine(Counts(() => normalCount++));
            var optedIn = CoroutineScheduler.StartCoroutine(
                Counts(() => optedInCount++),
                runWhileGamePaused: true
            );
            Assert.False(normal.RunsWhileGamePaused);
            Assert.True(optedIn.RunsWhileGamePaused);

            UpdatePaused(scheduler, 3);
            Assert.Equal(0, normalCount);
            Assert.Equal(3, optedInCount);

            scheduler.Tick();
            Assert.Equal(1, normalCount);
            Assert.Equal(4, optedInCount);
        });

    [Fact]
    public void UpdatesDoNotRunCoroutinesWhileTheGameIsNotPaused() =>
        WithScheduler(scheduler =>
        {
            var count = 0;
            _ = CoroutineScheduler.StartCoroutine(Counts(() => count++), runWhileGamePaused: true);

            for (var i = 0; i < 5; i++)
            {
                scheduler.Update(isGamePaused: false, StepInterval);
            }

            Assert.Equal(0, count);
        });

    [Fact]
    public void ShortFramesDoNotRunCoroutinesMoreOftenWhilePaused() =>
        WithScheduler(scheduler =>
        {
            var count = 0;
            _ = CoroutineScheduler.StartCoroutine(Counts(() => count++), runWhileGamePaused: true);

            for (var i = 0; i < 40; i++)
            {
                scheduler.Update(isGamePaused: true, StepInterval / 4f);
            }

            Assert.Equal(10, count);
        });

    [Fact]
    public void ALongFrameIsNotFollowedByABurstWhilePaused() =>
        WithScheduler(scheduler =>
        {
            var count = 0;
            _ = CoroutineScheduler.StartCoroutine(Counts(() => count++), runWhileGamePaused: true);

            scheduler.Update(isGamePaused: true, 10f);
            Assert.Equal(1, count);

            for (var i = 0; i < 20; i++)
            {
                scheduler.Update(isGamePaused: true, 0f);
            }
            Assert.Equal(2, count);
        });

    [Fact]
    public void PausingTheGameDoesNotCheckTheResumeConditionsOfOtherCoroutines() =>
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

            _ = CoroutineScheduler.StartCoroutine(Waits());
            // Something has to run for the list to be processed at all.
            _ = CoroutineScheduler.StartCoroutine(Counts(() => { }), runWhileGamePaused: true);
            scheduler.Tick();
            UpdatePaused(scheduler, 3);
            Assert.Equal(0, checks);

            scheduler.Tick();
            Assert.Equal(1, checks);
        });

    [Fact]
    public void CoroutinesStartedByOneThatOptedInRunWhileTheGameIsPausedToo() =>
        WithScheduler(scheduler =>
        {
            CoroutineHandle? child = null;

            static Coroutine Child()
            {
                yield return new ResumeAfterTicks(2);
            }

            Coroutine Parent()
            {
                child = CoroutineScheduler.StartCoroutine(Child());
                yield return child.ResumeWhenOtherCoroutineIsCompleted();
            }

            var parent = CoroutineScheduler.StartCoroutine(Parent(), runWhileGamePaused: true);
            UpdatePaused(scheduler, 10);

            Assert.True(child is { RunsWhileGamePaused: true, IsCompleted: true });
            Assert.True(parent.IsCompleted);
        });

    [Fact]
    public void ACoroutinePausedThroughItsHandleStaysPausedWhileTheGameIsPaused() =>
        WithScheduler(scheduler =>
        {
            var count = 0;
            var handle = CoroutineScheduler.StartCoroutine(
                Counts(() => count++),
                runWhileGamePaused: true
            );
            handle.Pause();
            UpdatePaused(scheduler, 3);
            Assert.Equal(0, count);

            handle.Unpause();
            UpdatePaused(scheduler, 1);
            Assert.Equal(1, count);
        });

    [Fact]
    public void MultiTickCachedValueUpdatesWhileTheGameIsPausedOnlyWhenOptedIn() =>
        WithScheduler(scheduler =>
        {
            static Coroutine Updater(AnyBoxed<int> result)
            {
                yield return ResumeImmediately.Singleton;
                result.Value = 7;
            }

            MultiTickCachedValue<int> normal = new(42, Updater);
            MultiTickCachedValue<int> optedIn = new(42, Updater) { UpdateWhileGamePaused = true };
            _ = normal.DoUpdateIfNeeded();
            _ = optedIn.DoUpdateIfNeeded();

            UpdatePaused(scheduler, 10);
            Assert.Equal(42, normal.Value);
            Assert.Equal(7, optedIn.Value);

            for (var i = 0; i < 10; i++)
            {
                scheduler.Tick();
            }
            Assert.Equal(7, normal.Value);
        });
}
