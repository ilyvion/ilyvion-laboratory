// MergeableDefEntriesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class MergeableDefEntriesTests : IDisposable
{
    private class Entry(string values, int priority = 0) : IMergeableDefEntry
    {
        internal string Values { get; private set; } = values;

        internal bool Refuses { get; init; }

        internal bool Throws { get; init; }

        public int Priority => priority;

        public bool CanMerge(IMergeableDefEntry other) => !Refuses && !((Entry)other).Refuses;

        public void Merge(IMergeableDefEntry other)
        {
            if (Throws)
            {
                throw new InvalidOperationException("expected");
            }
            Values += ((Entry)other).Values;
        }

        // Entries with the same values are still different entries.
        public override bool Equals(object? obj) => obj is Entry;

        public override int GetHashCode() => 0;
    }

    private sealed class DerivedEntry(string values) : Entry(values);

    private readonly DiagnosticsRegistry _original = DiagnosticsRegistry.Current;
    private readonly DiagnosticsRegistry _registry = new();
    private readonly List<string> _errors = [];

    public MergeableDefEntriesTests()
    {
        DiagnosticsRegistry.Current = _registry;
        Logger.ErrorOutput = _errors.Add;
    }

    public void Dispose()
    {
        DiagnosticsRegistry.Current = _original;
        Logger.ResetOutputs();
    }

    private static string Merge(params object?[] entries)
    {
        List<object?> list = [.. entries];
        MergeableDefEntries.Merge(list, "SomeDef");
        return string.Join(" ", list.Select(e => e is Entry entry ? entry.Values : e ?? "null"));
    }

    [Fact]
    public void EntriesOfTheSameClassAreMergedIntoTheFirst() =>
        Assert.Equal("abc", Merge(new Entry("a"), new Entry("b"), new Entry("c")));

    [Fact]
    public void TheHighestPriorityStaysAndTheOthersFollowInOrder() =>
        Assert.Equal(
            "x cbad",
            Merge(new Entry("a"), "x", new Entry("b", 1), new Entry("c", 2), new Entry("d"))
        );

    [Fact]
    public void EntriesThatDoNotAgreeStay() =>
        Assert.Equal(
            "ac b",
            Merge(new Entry("a"), new Entry("b") { Refuses = true }, new Entry("c"))
        );

    [Fact]
    public void EntriesOfDerivedClassesAreSeparate() =>
        Assert.Equal(
            "ac bd",
            Merge(new Entry("a"), new DerivedEntry("b"), new Entry("c"), new DerivedEntry("d"))
        );

    [Fact]
    public void OtherEntriesAreLeftAlone() =>
        Assert.Equal("x null ab x", Merge("x", null, new Entry("a"), "x", new Entry("b")));

    [Fact]
    public void AnEntryIsNotMergedIntoItself()
    {
        var entry = new Entry("a");

        Assert.Equal("a a", Merge(entry, entry));
    }

    [Fact]
    public void ADefWithoutAListIsSkipped() => MergeableDefEntries.Merge(null, "SomeDef");

    [Fact]
    public void AFailureIsReportedAndKeepsTheEntriesAndMergesOtherClasses()
    {
        Assert.Equal(
            "a b cd",
            Merge(
                new Entry("a") { Throws = true },
                new Entry("b"),
                new DerivedEntry("c"),
                new DerivedEntry("d")
            )
        );

        var error = Assert.Single(_errors);
        Assert.Contains("Entry on SomeDef failed", error, StringComparison.Ordinal);
        var failure = Assert.IsType<FeatureFailedEvent>(Assert.Single(_registry.GetEvents()));
        Assert.Equal(typeof(Entry).Assembly, Assert.Single(failure.Sources));
    }
}
