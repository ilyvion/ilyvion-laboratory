// MergeableDefEntriesTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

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
        // Finding the real names needs the game.
        InvolvedPatches.NameOfMod = _ => null;
    }

    public void Dispose()
    {
        DiagnosticsRegistry.Current = _original;
        Logger.ResetOutputs();
        InvolvedPatches.ResetNameOfMod();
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

    private sealed class GenericEntry<T> : IMergeableDefEntry
    {
        public int Priority => 0;

        public bool CanMerge(IMergeableDefEntry other) => true;

        public void Merge(IMergeableDefEntry other) =>
            throw new InvalidOperationException(typeof(T).Name);
    }

    private static class Other
    {
        internal sealed class GenericEntry<T> : IMergeableDefEntry
        {
            public int Priority => 0;

            public bool CanMerge(IMergeableDefEntry other) => true;

            public void Merge(IMergeableDefEntry other) =>
                throw new InvalidOperationException(typeof(T).Name);
        }
    }

    [Fact]
    public void FailuresOfAGenericClassAreOneProblemThatNamesTheLatestTypes()
    {
        const string name =
            $"Merging ilyvion.Laboratory.UnitTests.{nameof(MergeableDefEntriesTests)}";

        _ = Merge(new GenericEntry<int>(), new GenericEntry<int>());
        _ = Merge(new GenericEntry<string>(), new GenericEntry<string>());
        // A class with the same name in another class is a different problem.
        _ = Merge(new Other.GenericEntry<int>(), new Other.GenericEntry<int>());

        Assert.Equal(3, _errors.Count);
        Assert.Contains(
            $"{name}.GenericEntry<int> on SomeDef failed",
            _errors[0],
            StringComparison.Ordinal
        );
        Assert.Contains(
            $"{name}.GenericEntry<string> on SomeDef failed",
            _errors[1],
            StringComparison.Ordinal
        );
        Assert.Contains(
            $"{name}.Other.GenericEntry<int> on SomeDef failed",
            _errors[2],
            StringComparison.Ordinal
        );
        var failures = _registry.GetEvents().Cast<FeatureFailedEvent>().ToList();
        Assert.Equal(2, failures.Count);
        Assert.Contains(
            failures,
            failure =>
                failure.Count == 2
                && failure.ReportText.StartsWith(
                    $"{name}.GenericEntry<string> failed",
                    StringComparison.Ordinal
                )
        );
    }
}
