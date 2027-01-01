// CoroutineSnapshotTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class CoroutineSnapshotTests
{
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

    private sealed class NeverMet<T> : IResumeCondition
    {
        private readonly bool _isMet = typeof(T) == typeof(void);

        public bool ShouldResume() => _isMet;
    }

    // .NET's own name for the condition is 'NeverMet`1'.
    [Test]
    public static void AConditionOfAModIsDescribedWithItsNameInCode() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            _ = MultiTickCoroutineManager.StartCoroutine([new NeverMet<int>()]);
            manager.GameComponentTick();

            Expect.AreEqual(
                "NeverMet<int>",
                DebugActions.DescribeWait(MultiTickCoroutineManager.GetCoroutineSnapshots()[0])
            );
        });

    // It was described as waiting for 'ResumeAfterTicks', which the mod's author never wrote.
    [Test]
    public static void ADelayedCallIsDescribedAsWaitingForItsDelay() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            Current.Game.tickManager = new();
            string? whileCalled = null;
            _ = TickCallbacks.RunAfter(
                5,
                () =>
                    whileCalled = DebugActions.DescribeWait(
                        MultiTickCoroutineManager.GetCoroutineSnapshots()[0]
                    )
            );

            Expect.AreEqual(
                "the delay to end",
                DebugActions.DescribeWait(MultiTickCoroutineManager.GetCoroutineSnapshots()[0])
            );
            manager.GameComponentTick();
            Expect.AreEqual(
                "the delay to end",
                DebugActions.DescribeWait(MultiTickCoroutineManager.GetCoroutineSnapshots()[0])
            );

            for (var i = 0; i < 10; i++)
            {
                manager.GameComponentTick();
            }
            Expect.AreEqual("", whileCalled);
        });

    [Test]
    public static void TheListOfCoroutinesMarksDelayedCalls() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            Current.Game.tickManager = new();
            _ = MultiTickCoroutineManager.StartCoroutine(WaitsForever());
            _ = TickCallbacks.RunAfter(5, () => { });
            manager.GameComponentTick();

            var snapshots = MultiTickCoroutineManager.GetCoroutineSnapshots();
            var column = DebugActions.CoroutineColumns.Single(c => c.label == "delayed call");
            Expect.AreEqual(false.ToStringCheckBlank(), column.getter(snapshots[0]));
            Expect.AreEqual(true.ToStringCheckBlank(), column.getter(snapshots[1]));
        });

    [Test]
    public static void WaitingForSeveralCoroutinesIsDescribedWithTheirNames() =>
        LeavingGameCoroutinesTests.WithGame(manager =>
        {
            var first = MultiTickCoroutineManager.StartCoroutine(
                WaitsForever(),
                debugHandle: "first"
            );
            var second = MultiTickCoroutineManager.StartCoroutine(
                WaitsForever(),
                debugHandle: "second"
            );
            _ = MultiTickCoroutineManager.StartCoroutine([new ResumeWhenAll(first, second)]);
            manager.GameComponentTick();

            Expect.AreEqual(
                "ResumeWhenAll (first, second)",
                DebugActions.DescribeWait(MultiTickCoroutineManager.GetCoroutineSnapshots()[2])
            );
        });
}
