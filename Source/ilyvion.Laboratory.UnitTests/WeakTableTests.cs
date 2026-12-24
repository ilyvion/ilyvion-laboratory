// WeakTableTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class WeakTableTests
{
    // GetOrCreateValue requires a public parameterless constructor at runtime.
    private sealed class Value { }

    [Fact]
    public static void AddOrUpdateAddsAMissingKey()
    {
        var table = new WeakTable<object, string>();
        var key = new object();

        table.AddOrUpdate(key, "value");

        Assert.True(table.TryGetValue(key, out var value));
        Assert.Equal("value", value);
    }

    [Fact]
    public static void AddOrUpdateReplacesAnExistingValue()
    {
        var table = new WeakTable<object, string>();
        var key = new object();
        table.Add(key, "old");

        table.AddOrUpdate(key, "new");

        Assert.True(table.TryGetValue(key, out var value));
        Assert.Equal("new", value);
        _ = Assert.Single(table);
    }

    [Fact]
    public static void ClearRemovesEveryEntry()
    {
        var table = new WeakTable<object, string>();
        var first = new object();
        var second = new object();
        table.Add(first, "first");
        _ = table.GetValue(second, _ => "second");

        table.Clear();

        Assert.False(table.TryGetValue(first, out _));
        Assert.False(table.TryGetValue(second, out _));
        Assert.Empty(table);
    }

    [Fact]
    public static void EnumerationYieldsEveryEntry()
    {
        var table = new WeakTable<object, string>();
        var first = new object();
        var second = new object();
        table.Add(first, "first");
        table.Add(second, "second");

        var entries = table.ToDictionary(entry => entry.Key, entry => entry.Value);

        Assert.Equal(2, entries.Count);
        Assert.Equal("first", entries[first]);
        Assert.Equal("second", entries[second]);
    }

    [Fact]
    public static void RemoveDropsTheEntry()
    {
        var table = new WeakTable<object, string>();
        var key = new object();
        table.Add(key, "value");

        Assert.True(table.Remove(key));

        Assert.False(table.TryGetValue(key, out _));
        Assert.Empty(table);
        Assert.False(table.Remove(key));
    }

#if !v1_6_OR_GREATER
    private static int KeyReferenceCount(object table)
    {
        var field = table
            .GetType()
            .GetField("keyReferencesByHash", BindingFlags.NonPublic | BindingFlags.Instance);
        var bucketsByHash = (IDictionary)field.GetValue(table);
        var count = 0;
        foreach (ICollection bucket in bucketsByHash.Values)
        {
            count += bucket.Count;
        }
        return count;
    }

    // Regression guard: GetOrCreateValue/GetValue used to add a fresh WeakReference
    // on every call instead of deduping on the already-tracked live key, so repeated lookups of
    // the same key grew keyReferences without bound and could yield duplicate enumeration
    // entries.
    [Fact]
    public static void GetOrCreateValueWithSameKeyDoesNotDuplicateReference()
    {
        var table = new WeakTable<object, Value>();
        var key = new object();

        _ = table.GetOrCreateValue(key);
        _ = table.GetOrCreateValue(key);
        _ = table.GetOrCreateValue(key);

        Assert.Equal(1, KeyReferenceCount(table));
        _ = Assert.Single(table);
    }

    [Fact]
    public static void GetValueWithSameKeyDoesNotDuplicateReference()
    {
        var table = new WeakTable<object, string>();
        var key = new object();

        _ = table.GetValue(key, _ => "value");
        _ = table.GetValue(key, _ => "value");

        Assert.Equal(1, KeyReferenceCount(table));
        _ = Assert.Single(table);
    }

    // Regression guard: only the dead references in the added key's own hash bucket were pruned, so
    // those of nearly every other dead key were kept forever.
    [Fact]
    public static void DeadKeyReferencesDoNotAccumulate()
    {
        var table = new WeakTable<object, string>();
        for (var round = 0; round < 10; round++)
        {
            AddAndDropKeys(table, 100);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        Assert.InRange(KeyReferenceCount(table), 0, 500);
    }

    [System.Runtime.CompilerServices.MethodImpl(
        System.Runtime.CompilerServices.MethodImplOptions.NoInlining
    )]
    private static void AddAndDropKeys(WeakTable<object, string> table, int count)
    {
        for (var i = 0; i < count; i++)
        {
            table.Add(new object(), "value");
        }
    }

    [Fact]
    public static void LiveKeysSurvivePruning()
    {
        var table = new WeakTable<object, string>();
        List<object> keys = [.. Enumerable.Range(0, 100).Select(_ => new object())];
        foreach (var key in keys)
        {
            table.Add(key, "live");
        }

        AddAndDropKeys(table, 1000);

        Assert.Equal(100, table.Count(entry => entry.Value == "live"));
        Assert.All(keys, key => Assert.True(table.TryGetValue(key, out _)));
        GC.KeepAlive(keys);
    }
#else
    [Fact]
    public static void GetOrCreateValueWithSameKeyReturnsTheSameValue()
    {
        var table = new WeakTable<object, Value>();
        var key = new object();

        var first = table.GetOrCreateValue(key);
        var second = table.GetOrCreateValue(key);

        Assert.Same(first, second);
        _ = Assert.Single(table);
    }
#endif
}
