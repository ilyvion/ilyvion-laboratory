// ScribeCircularBufferTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.Collections;

namespace ilyvion.Laboratory.Tests;

// Regression suite for the Scribe_CircularBuffer fixes: previously the outer lookMode passed to
// Look() was never forwarded to the inner element scribe (elements were always scribed with
// LookMode.Undefined regardless of what the caller asked for), and LookMode.Reference buffers
// were unconditionally nulled out during the ResolvingCrossRefs pass instead of being populated
// with the resolved references. A corrupt/hand-edited save with capacity 0 or a missing "values"
// node also used to throw/NRE instead of loading a recoverable empty buffer.
[TestFixture(TestType.MainMenu)]
internal sealed class ScribeCircularBufferTests
{
    /// <summary>
    /// A minimal cross-referenceable object usable with <see cref="LookMode.Reference"/> without
    /// needing a real <see cref="Thing"/>/map.
    /// </summary>
    private sealed class FakeReferenceable : IExposable, ILoadReferenceable
    {
        public string LoadId = Guid.NewGuid().ToString();

        public string GetUniqueLoadID() => LoadId;

        public void ExposeData() { }
    }

    /// <summary>
    /// Drives <see cref="Scribe_CircularBuffer.Look{T}(ref CircularBuffer{T}?, string, LookMode)"/>
    /// through a full save, then a load/resolve-cross-refs cycle, entirely in memory.
    /// </summary>
    private sealed class CircularBufferRoundTripHarness<T>(
        string label,
        LookMode lookMode,
        IReadOnlyList<ILoadReferenceable> extraCrossRefs
    ) : IExposable
    {
        public CircularBuffer<T>? Value;

        public void ExposeData()
        {
            Scribe_CircularBuffer.Look(ref Value, label, lookMode);

            if (Scribe.mode == LoadSaveMode.Saving)
            {
                foreach (var extraCrossRef in extraCrossRefs)
                {
                    Scribe.saver.loadIDsErrorsChecker.RegisterDeepSaved(extraCrossRef, label);
                }
            }
            else if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                foreach (var extraCrossRef in extraCrossRefs)
                {
                    Scribe.loader.crossRefs.RegisterForCrossRefResolve((IExposable)extraCrossRef);
                }
            }
        }

        public static CircularBuffer<T>? RoundTrip(
            CircularBuffer<T>? value,
            LookMode lookMode = LookMode.Undefined,
            params ILoadReferenceable[] extraCrossRefs
        )
        {
            const string label = "buffer";

            var saveHarness = new CircularBufferRoundTripHarness<T>(label, lookMode, extraCrossRefs)
            {
                Value = value,
            };
            var loadHarness = new CircularBufferRoundTripHarness<T>(
                label,
                lookMode,
                extraCrossRefs
            );
            ScribeRoundTrip.Run(saveHarness, loadHarness);

            return loadHarness.Value;
        }
    }

    [Test]
    public static void ValueLookModeRoundTripsElementsAndCapacity()
    {
        var original = new CircularBuffer<int>(5);
        original.PushBack(1);
        original.PushBack(2);
        original.PushBack(3);

        var loaded = CircularBufferRoundTripHarness<int>.RoundTrip(
            original,
            lookMode: LookMode.Value
        );

        Expect.IsTrue(loaded != null);
        if (loaded == null)
        {
            return;
        }
        Expect.AreEqual(5, loaded.Capacity);
        Expect.AreEqual(3, loaded.Count());
        Expect.IsTrue(loaded.Contains(1));
        Expect.IsTrue(loaded.Contains(2));
        Expect.IsTrue(loaded.Contains(3));
    }

    [Test]
    public static void ReferenceLookModeRoundTripsElements()
    {
        // Regression guard: previously LookMode.Reference buffers were unconditionally nulled
        // out during ResolvingCrossRefs instead of being populated with the resolved values, so
        // the loaded buffer was always null.
        var first = new FakeReferenceable();
        var second = new FakeReferenceable();
        var original = new CircularBuffer<FakeReferenceable>(4);
        original.PushBack(first);
        original.PushBack(second);

        var loaded = CircularBufferRoundTripHarness<FakeReferenceable>.RoundTrip(
            original,
            lookMode: LookMode.Reference,
            first,
            second
        );

        Expect.IsTrue(loaded != null);
        if (loaded == null)
        {
            return;
        }
        Expect.AreEqual(2, loaded.Count());
        Expect.IsTrue(ReferenceEquals(loaded[0], first));
        Expect.IsTrue(ReferenceEquals(loaded[1], second));
    }

    [Test]
    public static void NullBufferRoundTripsAsNull()
    {
        var loaded = CircularBufferRoundTripHarness<int>.RoundTrip(null, lookMode: LookMode.Value);

        Expect.IsTrue(loaded == null);
    }

    [Test]
    public static void LoadingCorruptZeroCapacityWithMissingValuesNodeRecoversInsteadOfThrowing()
    {
        // Regression guard: a hand-edited/corrupt save with capacity 0 used to throw inside the
        // CircularBuffer constructor, and a save missing the "values" node entirely used to NRE
        // on serialized.values.Count. Both should now recover with an empty, capacity-1 buffer.
        const string label = "buffer";

        var harness = new CircularBufferRoundTripHarness<int>(label, LookMode.Value, []);
        ScribeRoundTrip.Load($"<root><{label}><capacity>0</capacity></{label}></root>", harness);

        Expect.IsTrue(harness.Value != null);
        if (harness.Value == null)
        {
            return;
        }
        Expect.AreEqual(1, harness.Value.Capacity);
        Expect.AreEqual(0, harness.Value.Size);
    }
}
