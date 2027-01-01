// CoroutineSnapshotTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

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
    public void SnapshotsNameTheUnfinishedCoroutinesThatAreWaitedFor() =>
        WithScheduler(scheduler =>
        {
            static CoroutineHandle Start(string name)
            {
                return CoroutineScheduler.StartCoroutine(WaitsForever(), debugHandle: name);
            }

            var a = Start("a");
            var b = Start("b");
            var c = Start("c");
            _ = CoroutineScheduler.StartCoroutine([new ResumeWhenAll(a, b, c)]);
            _ = CoroutineScheduler.StartCoroutine([new ResumeWhenAny(b, c)]);
            _ = CoroutineScheduler.StartCoroutine([b.ResumeWhenOtherCoroutineSucceeds()]);
            scheduler.Tick();
            a.Cancel();

            var snapshots = CoroutineScheduler.GetCoroutineSnapshots();

            Assert.Equal(5, snapshots.Count);
            Assert.Empty(snapshots[0].AwaitedDebugHandles);
            Assert.Equal(["b", "c"], snapshots[2].AwaitedDebugHandles);
            Assert.Null(snapshots[2].AwaitedDebugHandle);
            Assert.Equal(["b", "c"], snapshots[3].AwaitedDebugHandles);
            Assert.Null(snapshots[3].AwaitedDebugHandle);
            Assert.Equal(["b"], snapshots[4].AwaitedDebugHandles);
            Assert.Equal("b", snapshots[4].AwaitedDebugHandle);
        });

    /// <summary>Starts 'parent', which starts 'child', which starts 'grandchild'.</summary>
    private static List<CoroutineHandle> StartFamily(CoroutineScheduler scheduler)
    {
        List<CoroutineHandle> family = [];
        Coroutine Starts(params string[] names)
        {
            if (names.Length > 0)
            {
                family.Add(
                    CoroutineScheduler.StartCoroutine(
                        Starts([.. names.Skip(1)]),
                        debugHandle: names[0]
                    )
                );
            }
            yield return new ResumeWhenTrue(() => false);
        }

        family.Add(
            CoroutineScheduler.StartCoroutine(Starts("child", "grandchild"), debugHandle: "parent")
        );
        scheduler.Tick();
        return family;
    }

    [Fact]
    public void SnapshotsTellWhichCoroutineKeepsAnotherPaused() =>
        WithScheduler(scheduler =>
        {
            static string Describe()
            {
                return string.Join(
                    ", ",
                    CoroutineScheduler
                        .GetCoroutineSnapshots()
                        .Select(s => $"{s.IsPausedItself}/{s.PausedAncestorDebugHandle ?? "-"}")
                );
            }

            var family = StartFamily(scheduler);
            Assert.Equal("False/-, False/-, False/-", Describe());

            family[0].Pause();
            Assert.Equal("True/-, False/parent, False/parent", Describe());

            family[1].Pause();
            Assert.Equal("True/-, True/parent, False/child", Describe());

            family[0].Unpause();
            Assert.Equal("False/-, True/-, False/child", Describe());
        });

    [Fact]
    public void TheUnfinishedDescendantsAreTheCoroutinesCancelledAlongWithOne() =>
        WithScheduler(scheduler =>
        {
            var family = StartFamily(scheduler);
            var snapshots = CoroutineScheduler.GetCoroutineSnapshots();
            Assert.Equal(family, snapshots.Select(snapshot => snapshot.Handle));

            Assert.Equal([family[1], family[2]], family[0].UnfinishedDescendants);
            Assert.Equal([family[2]], family[1].UnfinishedDescendants);
            Assert.Empty(family[2].UnfinishedDescendants);

            family[2].Cancel();
            Assert.Equal([family[1]], family[0].UnfinishedDescendants);

            family[0].Cancel();
            Assert.True(family[1].IsCancelled);
            Assert.Empty(family[0].UnfinishedDescendants);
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
            ExpectName("List<IResumeCondition>(", Enumerable.Empty<IResumeCondition>().ToList());

            static void ExpectName(string expectedStart, Coroutine coroutine)
            {
                var name = CoroutineScheduler.StartCoroutine(coroutine).DebugHandle;
                Assert.True(name.StartsWith(expectedStart, StringComparison.Ordinal), name);
            }
        });
}
