// CoroutineSnapshotTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class CoroutineSnapshotTests : CoroutineTestBase
{
    private static Coroutine WaitsForever()
    {
        yield return new ResumeWhenTrue(() => false);
    }

    private static bool Never() => false;

    private static Coroutine WaitsForPredicate(Func<bool> predicate)
    {
        yield return new ResumeWhenTrue(predicate);
    }

    [Fact]
    public void PredicatesAreNamedAfterTheirMethod() =>
        WithScheduler(scheduler =>
        {
            var captured = false;
            bool Local()
            {
                return captured;
            }

            _ = CoroutineScheduler.StartCoroutine(WaitsForPredicate(Never));
            _ = CoroutineScheduler.StartCoroutine(WaitsForPredicate(Local));
            _ = CoroutineScheduler.StartCoroutine(WaitsForPredicate(() => captured));
            scheduler.Tick();

            Assert.Equal(
                "CoroutineSnapshotTests.Never, CoroutineSnapshotTests.Local, "
                    + $"CoroutineSnapshotTests.{nameof(PredicatesAreNamedAfterTheirMethod)}",
                string.Join(
                    ", ",
                    CoroutineScheduler
                        .GetCoroutineSnapshots()
                        .Select(snapshot => snapshot.PredicateName)
                )
            );
        });

    [Fact]
    public void SnapshotsCanBeTakenByARunningCoroutineAndByItsCallbacks() =>
        WithScheduler(scheduler =>
        {
            List<CoroutineSnapshot> taken = [];
            void TakeSnapshot()
            {
                taken.Add(CoroutineScheduler.GetCoroutineSnapshots().Single());
            }

            Coroutine TakesSnapshots()
            {
                yield return ResumeImmediately.Singleton;
                TakeSnapshot();
            }

            _ = CoroutineScheduler.StartCoroutine(TakesSnapshots(), TakeSnapshot);
            scheduler.Tick();
            scheduler.Tick();

            Assert.Equal(2, taken.Count);
            foreach (var snapshot in taken)
            {
                Assert.True(snapshot.IsStarted);
                Assert.True(snapshot.ResumeConditionType == null);
            }
        });

    [Fact]
    public void CoroutinesWithoutANameAreNamedAfterTheirMethod() =>
        WithScheduler(scheduler =>
        {
            var captured = 0;
            Coroutine Local()
            {
                captured++;
                yield return ResumeImmediately.Singleton;
            }

            ExpectName("CoroutineSnapshotTests.WaitsForever(", WaitsForever());
            ExpectName("CoroutineSnapshotTests.Local(", Local());
            ExpectName("List`1(", Enumerable.Empty<IResumeCondition>().ToList());

            static void ExpectName(string expectedStart, Coroutine coroutine)
            {
                var name = CoroutineScheduler.StartCoroutine(coroutine).DebugHandle;
                Assert.True(name.StartsWith(expectedStart, StringComparison.Ordinal), name);
            }
        });
}
