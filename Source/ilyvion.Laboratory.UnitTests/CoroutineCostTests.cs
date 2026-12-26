// CoroutineCostTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;

namespace ilyvion.Laboratory.UnitTests;

public sealed class CoroutineCostTests : CoroutineTestBase
{
    private static readonly Assembly Own = typeof(CoroutineCostTests).Assembly;
    private static readonly Assembly Library = typeof(CoroutineScheduler).Assembly;

    // The time that has passed on the meter's clock, in milliseconds.
    private double _now;

    private CoroutineCostMeter CreateMeter() =>
        new(() => (long)Math.Round(_now * Stopwatch.Frequency / 1000d));

    /// <summary>Takes the given times, one in each run, and then ends.</summary>
    private Coroutine Takes(params double[] milliseconds)
    {
        foreach (var time in milliseconds)
        {
            _now += time;
            yield return ResumeImmediately.Singleton;
        }
    }

    private static Coroutine WaitsForever()
    {
        yield return new ResumeWhenTrue(() => false);
    }

    private static CoroutineSnapshot SnapshotOf(CoroutineHandle handle) =>
        CoroutineScheduler
            .GetCoroutineSnapshots()
            .Single(snapshot => snapshot.DebugHandle == handle.DebugHandle);

    [Fact]
    public void NothingIsMeasuredWithoutAMeter() =>
        WithScheduler(scheduler =>
        {
            var handle = CoroutineScheduler.StartCoroutine(Takes(1d, 1d, 1d));
            scheduler.Tick();

            Assert.Null(SnapshotOf(handle).AverageMilliseconds);
        });

    [Fact]
    public void TheAverageCoversTheRunsSinceMeasuringStarted() =>
        WithScheduler(scheduler =>
        {
            var handle = CoroutineScheduler.StartCoroutine(Takes(100d, 2d, 4d, 0d));
            var waiting = CoroutineScheduler.StartCoroutine(WaitsForever());
            scheduler.Tick();
            scheduler.CostMeter = CreateMeter();
            Assert.Null(SnapshotOf(handle).AverageMilliseconds);

            scheduler.Tick();
            scheduler.Tick();

            Assert.Equal(3d, SnapshotOf(handle).AverageMilliseconds!.Value, 3);
            Assert.Null(SnapshotOf(waiting).AverageMilliseconds);
        });

    [Fact]
    public void TheTotalOfAModIncludesCoroutinesThatHaveEnded() =>
        WithScheduler(scheduler =>
        {
            var meter = scheduler.CostMeter = CreateMeter();
            _ = CoroutineScheduler.StartCoroutine(Takes(1d));
            _ = CoroutineScheduler.StartCoroutine(Takes(2d, 5d));

            for (var i = 0; i < 4; i++)
            {
                scheduler.Tick();
            }

            Assert.Empty(CoroutineScheduler.GetCoroutineSnapshots());
            Assert.Equal([Own], meter.Owners);
            Assert.Equal(2d, meter.GetMillisecondsPerTick(Own), 3);
            Assert.Equal(0d, meter.GetMillisecondsPerTick(Library));
        });

    [Fact]
    public void CoroutinesRunImmediatelyCountOnceAsPartOfTheCoroutineThatRunsThem() =>
        WithScheduler(scheduler =>
        {
            var meter = scheduler.CostMeter = CreateMeter();
            Coroutine RunsAnother()
            {
                Takes(3d).RunImmediatelyToCompletion(out _);
                yield return new ResumeWhenTrue(() => false);
            }
            var handle = CoroutineScheduler.StartCoroutine(RunsAnother());

            scheduler.Tick();

            Assert.Equal(3d, SnapshotOf(handle).AverageMilliseconds!.Value, 3);
            Assert.Equal(3d, meter.GetMillisecondsPerTick(Own), 3);
        });

    [Fact]
    public void RunsWhileTheGameIsPausedAreMeasured() =>
        WithScheduler(scheduler =>
        {
            var meter = scheduler.CostMeter = CreateMeter();
            var handle = CoroutineScheduler.StartCoroutine(Takes(2d, 2d), runWhileGamePaused: true);

            scheduler.Update(isGamePaused: true, CoroutineScheduler.PausedStepInterval);

            Assert.Equal(1, meter.Ticks);
            Assert.Equal(2d, SnapshotOf(handle).AverageMilliseconds!.Value, 3);
            Assert.Equal(0, SnapshotOf(handle).TicksAlive);
        });

    [Fact]
    public void ACoroutinesAgeIsCountedFromWhenItWasStarted() =>
        WithScheduler(scheduler =>
        {
            scheduler.Tick();
            scheduler.Tick();
            var handle = CoroutineScheduler.StartCoroutine(WaitsForever());
            Assert.Equal(0, SnapshotOf(handle).TicksAlive);

            scheduler.Tick();
            handle.Pause();
            scheduler.Tick();

            Assert.Equal(2, SnapshotOf(handle).TicksAlive);
        });

    [Fact]
    public void ACoroutineBelongsToTheAssemblyWithItsCode() =>
        WithScheduler(_ =>
        {
            Assert.Equal(Own, CoroutineScheduler.StartCoroutine(WaitsForever()).OwnerAssembly);
            Assert.Equal(
                Own,
                CoroutineScheduler.StartCoroutine<int>(result => WaitsForever()).OwnerAssembly
            );
        });

    [Fact]
    public void AListOfResumeConditionsBelongsToTheCoroutineThatStartedIt() =>
        WithScheduler(scheduler =>
        {
            CoroutineHandle? child = null;
            Coroutine StartsList()
            {
                List<IResumeCondition> conditions = [.. WaitsForever()];
                child = CoroutineScheduler.StartCoroutine(conditions);
                yield return child.ResumeWhenOtherCoroutineIsCompleted();
            }
            _ = CoroutineScheduler.StartCoroutine(StartsList());

            scheduler.Tick();

            Assert.Equal(Own, child!.OwnerAssembly);
        });

    // The library's own coroutine around the mod's would otherwise belong to the library.
    [Fact]
    public void TheUpdateOfACachedValueBelongsToTheModWithTheUpdater() =>
        WithScheduler(scheduler =>
        {
            var cached = new MultiTickCachedValue<int>(0, _ => WaitsForever());

            var handle = cached.ForceUpdate();
            Assert.Equal(Own, handle.OwnerAssembly);
            scheduler.Tick();

            Assert.All(
                CoroutineScheduler.GetCoroutineSnapshots(),
                snapshot => Assert.Equal(Own, snapshot.OwnerAssembly)
            );
            Assert.Equal(2, CoroutineScheduler.GetCoroutineSnapshots().Count);
        });
}
