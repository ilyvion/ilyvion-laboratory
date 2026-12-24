// CoroutineSnapshotTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class CoroutineSnapshotTests
{
    [TearDown]
    public static void TearDown() => CacheClock.ResetCurrentTick();

    private static Coroutine WaitsForever()
    {
        yield return new ResumeWhenTrue(() => false);
    }

    private static Coroutine WaitsFor(CoroutineHandle handle)
    {
        yield return handle.ResumeWhenOtherCoroutineIsCompleted();
    }

    private static Coroutine Ends()
    {
        yield break;
    }

    [Test]
    public static void ThereAreNoSnapshotsWithoutAGame()
    {
        var previousGame = Current.Game;
        Current.Game = null;
        try
        {
            Expect.AreEqual(0, MultiTickCoroutineManager.GetCoroutineSnapshots().Count);
        }
        finally
        {
            Current.Game = previousGame;
        }
    }

    [Test]
    public static void SnapshotsTellTheStateOfEachUnfinishedCoroutine() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var awaited = MultiTickCoroutineManager.StartCoroutine(
                WaitsForever(),
                debugHandle: "awaited"
            );
            _ = MultiTickCoroutineManager.StartCoroutine(WaitsFor(awaited), debugHandle: "waiter");
            _ = MultiTickCoroutineManager.StartCoroutine(Ends(), debugHandle: "ends");
            manager.GameComponentTick();
            awaited.Pause();
            var cancelled = MultiTickCoroutineManager.StartCoroutine(WaitsForever());
            cancelled.Cancel();
            _ = MultiTickCoroutineManager.StartCoroutine(WaitsForever(), debugHandle: "new");

            var snapshots = MultiTickCoroutineManager.GetCoroutineSnapshots();

            Expect.AreEqual(
                "awaited, waiter, new",
                string.Join(", ", snapshots.Select(snapshot => snapshot.DebugHandle))
            );

            Expect.IsTrue(snapshots[0].IsStarted);
            Expect.IsTrue(snapshots[0].IsPaused);
            Expect.AreEqual(typeof(ResumeWhenTrue), snapshots[0].ResumeConditionType);
            Expect.IsTrue(snapshots[0].AwaitedDebugHandle == null);
            Expect.AreEqual(
                "ResumeWhenTrue (CoroutineSnapshotTests.WaitsForever)",
                DebugActions.DescribeWait(snapshots[0])
            );
            Expect.IsTrue(snapshots[1].PredicateName == null);

            Expect.IsTrue(snapshots[1].IsStarted);
            Expect.IsFalse(snapshots[1].IsPaused);
            Expect.AreEqual("awaited", snapshots[1].AwaitedDebugHandle);
            Expect.AreEqual("awaited", DebugActions.DescribeWait(snapshots[1]));

            Expect.IsFalse(snapshots[2].IsStarted);
            Expect.IsTrue(snapshots[2].ResumeConditionType == null);
            Expect.AreEqual("", DebugActions.DescribeWait(snapshots[2]));
        });

    private static bool Never() => false;

    private static Coroutine WaitsForPredicate(Func<bool> predicate)
    {
        yield return new ResumeWhenTrue(predicate);
    }

    [Test]
    public static void PredicatesAreNamedAfterTheirMethod() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var captured = false;
            bool Local()
            {
                return captured;
            }

            _ = MultiTickCoroutineManager.StartCoroutine(WaitsForPredicate(Never));
            _ = MultiTickCoroutineManager.StartCoroutine(WaitsForPredicate(Local));
            _ = MultiTickCoroutineManager.StartCoroutine(WaitsForPredicate(() => captured));
            manager.GameComponentTick();

            Expect.AreEqual(
                "CoroutineSnapshotTests.Never, CoroutineSnapshotTests.Local, "
                    + $"CoroutineSnapshotTests.{nameof(PredicatesAreNamedAfterTheirMethod)}",
                string.Join(
                    ", ",
                    MultiTickCoroutineManager
                        .GetCoroutineSnapshots()
                        .Select(snapshot => snapshot.PredicateName)
                )
            );
        });

    [Test]
    public static void SnapshotsCanBeTakenByARunningCoroutineAndByItsCallbacks() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            List<CoroutineSnapshot> taken = [];
            void TakeSnapshot()
            {
                taken.Add(MultiTickCoroutineManager.GetCoroutineSnapshots().Single());
            }

            Coroutine TakesSnapshots()
            {
                yield return ResumeImmediately.Singleton;
                TakeSnapshot();
            }

            _ = MultiTickCoroutineManager.StartCoroutine(TakesSnapshots(), TakeSnapshot);
            manager.GameComponentTick();
            manager.GameComponentTick();

            Expect.AreEqual(2, taken.Count);
            foreach (var snapshot in taken)
            {
                Expect.IsTrue(snapshot.IsStarted);
                Expect.IsTrue(snapshot.ResumeConditionType == null);
            }
        });

    [Test]
    public static void CoroutinesWithoutANameAreNamedAfterTheirMethod() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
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
                var name = MultiTickCoroutineManager.StartCoroutine(coroutine).DebugHandle;
                Expect.IsTrue(name.StartsWith(expectedStart, StringComparison.Ordinal), name);
            }
        });
}
