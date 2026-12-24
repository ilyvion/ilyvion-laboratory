// ScribeEitherLookMappedTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class ScribeEitherLookMappedTests
{
    /// <summary>Maps types Scribe can't save to a long and a string.</summary>
    private sealed class ValueHarness : IExposable
    {
        public Either<TimeSpan, Guid>? Value;
        public Either<long, string>? Scratch;

        public List<LoadSaveMode> MapBackModes { get; } = [];

        public void ExposeData() =>
            Scribe_Either.LookMapped(
                ref Value,
                ref Scratch,
                "either",
                left => left.Ticks,
                right => right.ToString(),
                left =>
                {
                    MapBackModes.Add(Scribe.mode);
                    return new TimeSpan(left);
                },
                right =>
                {
                    MapBackModes.Add(Scribe.mode);
                    return new Guid(right);
                }
            );
    }

    private static ValueHarness RoundTrip(Either<TimeSpan, Guid>? value)
    {
        var loaded = new ValueHarness();
        ScribeRoundTrip.Run(new ValueHarness { Value = value }, loaded);
        return loaded;
    }

    private static void ExpectRoundTrips(Either<TimeSpan, Guid> value)
    {
        var loaded = RoundTrip(value);

        Expect.AreEqual(value, loaded.Value);
        Expect.AreEqual(
            LoadSaveMode.PostLoadInit.ToString(),
            string.Join(",", loaded.MapBackModes),
            "Passes the value was mapped back in"
        );
        Expect.IsNull(loaded.Scratch, "The scratch value is dropped after loading");
    }

    [Test]
    public static void LeftValueRoundTrips() =>
        ExpectRoundTrips(Either<TimeSpan, Guid>.Left(TimeSpan.FromMinutes(5)));

    [Test]
    public static void RightValueRoundTrips() =>
        ExpectRoundTrips(Either<TimeSpan, Guid>.Right(Guid.NewGuid()));

    // Scribe leaves out values that equal the default, which must not lose the side.
    [Test]
    public static void DefaultLeftValueRoundTrips() =>
        ExpectRoundTrips(Either<TimeSpan, Guid>.Left(TimeSpan.Zero));

    [Test]
    public static void NullRoundTrips()
    {
        var loaded = RoundTrip(null);

        Expect.IsNull(loaded.Value);
        Expect.IsEmpty(loaded.MapBackModes);
    }

    [Test]
    public static void AMissingNodeLoadsAsNull()
    {
        var loaded = new ValueHarness();

        ScribeRoundTrip.Load("<root></root>", loaded);

        Expect.IsNull(loaded.Value);
        Expect.IsEmpty(loaded.MapBackModes);
    }

    private sealed class Referenced : IExposable, ILoadReferenceable
    {
        private readonly string loadId = Guid.NewGuid().ToString();

        public string GetUniqueLoadID() => loadId;

        public void ExposeData() { }
    }

    private sealed record Wrapper(Referenced Inner);

    /// <summary>
    /// Maps a wrapper to the object it holds, which is saved as a reference and so is only known
    /// after the ResolvingCrossRefs pass.
    /// </summary>
    private sealed class ReferenceHarness(Referenced referenced) : IExposable
    {
        public Either<Wrapper, int>? Value;
        private Either<Referenced, int>? scratch;

        public void ExposeData()
        {
            Scribe_Either.LookMapped(
                ref Value,
                ref scratch,
                "either",
                left => left.Inner,
                right => right,
                left => new Wrapper(left),
                right => right,
                mappedLeftLookMode: LookMode.Reference
            );

            // The object isn't part of the saved document, so Scribe has to be told about it.
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                Scribe.saver.loadIDsErrorsChecker.RegisterDeepSaved(referenced, "referenced");
            }
            else if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                Scribe.loader.crossRefs.RegisterForCrossRefResolve(referenced);
            }
        }
    }

    [Test]
    public static void ReferencesAreResolvedBeforeTheyAreMappedBack()
    {
        var referenced = new Referenced();
        var loaded = new ReferenceHarness(referenced);

        ScribeRoundTrip.Run(
            new ReferenceHarness(referenced)
            {
                Value = Either<Wrapper, int>.Left(new Wrapper(referenced)),
            },
            loaded
        );

        Expect.IsTrue(loaded.Value?.IsLeft == true);
        Expect.ReferencesAreEqual(referenced, loaded.Value?.UnwrapLeft().Inner);
    }
}
