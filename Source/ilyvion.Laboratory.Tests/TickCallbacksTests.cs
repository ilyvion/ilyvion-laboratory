// TickCallbacksTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

/// <summary>Callbacks on the ticks of a real game, with things as their owners.</summary>
[TestFixture(TestType.Playing)]
internal sealed class TickCallbacksTests
{
    /// <summary>Calls <see cref="TickCallbacks.RunAfter"/> while the things on the map tick.</summary>
    private sealed class DelayingThing : Thing
    {
        public int? StartTick { get; private set; }
        public int? CallTick { get; private set; }

#if v1_6_OR_GREATER
        protected override void Tick()
#else
        public override void Tick()
#endif
        {
            if (StartTick == null)
            {
                StartTick = Find.TickManager.TicksGame;
                _ = TickCallbacks.RunAfter(
                    1,
                    () => CallTick = Find.TickManager.TicksGame,
                    owner: this
                );
            }
        }
    }

    [Test]
    public static IEnumerator TheNextTickIsTheSameFromAThingsTickAndFromOutsideATick()
    {
        using var scene = new TestScene(Find.CurrentMap);
        ThingDef def = new()
        {
            defName = "LaboratoryDelayingThing",
            thingClass = typeof(DelayingThing),
            tickerType = TickerType.Normal,
            category = ThingCategory.Ethereal,
            drawerType = DrawerType.None,
        };
        DelayingThing thing = new() { def = def };
        thing.PostMake();
        _ = scene.Spawn(thing, scene.Map.Center);

        var start = Find.TickManager.TicksGame;
        int? calledAt = null;
        _ = TickCallbacks.RunAfter(1, () => calledAt = Find.TickManager.TicksGame);
        yield return TestScene.TickFor(5);

        Expect.AreEqual(start + 1, calledAt);
        Expect.IsTrue(thing.StartTick.HasValue);
        Expect.AreEqual(thing.StartTick + 1, thing.CallTick);
    }

    [Test]
    public static IEnumerator RecurringCallbacksEndWhenTheirOwnerDespawns()
    {
        using var scene = new TestScene(Find.CurrentMap);
        var owner = scene.Spawn(ThingDefOf.Steel, scene.Map.Center);
        var calls = 0;
        void Count()
        {
            calls++;
        }
        scene.OnDispose(() => TickCallbacks.Stop(Count));

        TickCallbacks.RunEvery(5, Count, owner);
        yield return TestScene.TickFor(20);
        Expect.AreEqual(4, calls);

        var delayed = 0;
        _ = TickCallbacks.RunAfter(3, () => delayed++, owner);
        owner.DeSpawn();
        yield return TestScene.TickFor(20);
        Expect.AreEqual(4, calls);
        Expect.AreEqual(0, delayed);
        Expect.IsFalse(TickCallbacks.Stop(Count));
    }
}
