// GameEndClearingTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.Collections;

namespace ilyvion.Laboratory.UnitTests;

public sealed class GameEndClearingTests : IDisposable
{
    private struct Pair
    {
        public int First;
        public string? Second;

        // Never called, since it would only clear a copy.
        public readonly void Clear() => throw new InvalidOperationException("expected");
    }

    private sealed class ImmutableLike
    {
        public ImmutableLike Clear() => new();
    }

    private sealed class ThrowsOnClear
    {
        public void Clear() => throw new InvalidOperationException("expected");
    }

    private static class Supported
    {
        [ClearOnGameEnd]
        internal static readonly Dictionary<string, int> Dictionary = [];

        [ClearOnGameEnd]
        internal static readonly Queue<int> Queue = new();

        [ClearOnGameEnd]
        internal static readonly LruCache<string, int> LruCache = new(4);

        [ClearOnGameEnd]
        internal static readonly int[] Array = new int[2];

        [ClearOnGameEnd]
        internal static string? Reference;

        [ClearOnGameEnd]
        internal static int Number;

        [ClearOnGameEnd]
        internal static int? Nullable;

        [ClearOnGameEnd]
        internal static Pair Struct;

        [ClearOnGameEnd]
        internal static ImmutableLike? Immutable;

        [field: ClearOnGameEnd]
        internal static string? Property { get; set; }

        internal static readonly List<int> Unmarked = [];
    }

    private static class Failing
    {
        [ClearOnGameEnd]
        internal static readonly ThrowsOnClear Throwing = new();

        [ClearOnGameEnd]
        internal static readonly object ReadOnly = new();

        [ClearOnGameEnd]
        internal static readonly List<int> AfterThem = [];
    }

#pragma warning disable CS0169, CS0414, IDE0044, IDE0051, IDE0052, CA1823 // The fields are only found by reflection.
    private sealed class Unsupported
    {
        [ClearOnGameEnd]
        private const int Constant = 1;

        [ClearOnGameEnd]
        private List<int> instance = [];

        [field: ClearOnGameEnd]
        private List<int> Property { get; } = [];

        [ClearOnGameEnd]
        [ThreadStatic]
        private static List<int>? perThread;
    }

    private static class UnsupportedGeneric<T>
    {
        [ClearOnGameEnd]
        private static List<T>? generic;
    }
#pragma warning restore CS0169, CS0414, IDE0044, IDE0051, IDE0052, CA1823

    private readonly List<string> _errors = [];
    private object? _game = new();

    public GameEndClearingTests()
    {
        Logger.ErrorOutput = _errors.Add;
        CacheClock.CurrentGame = () => _game;
    }

    public void Dispose()
    {
        GameEndClearing.DropValues();
        Logger.ResetOutputs();
        CacheClock.ResetCurrentGame();
    }

    [Fact]
    public void MarkedFieldsAreClearedAndOthersAreKept()
    {
        Supported.Dictionary["a"] = 1;
        Supported.Queue.Enqueue(1);
        Supported.LruCache.Set("a", 1);
        Supported.Array[1] = 1;
        Supported.Reference = "a";
        Supported.Number = 1;
        Supported.Nullable = 1;
        Supported.Struct = new() { First = 1, Second = "a" };
        Supported.Immutable = new();
        Supported.Property = "a";
        Supported.Unmarked.Add(1);

        GameEndClearing.Clear(GameEndClearing.FindFields([typeof(Supported)]));

        Assert.Empty(_errors);
        Assert.Empty(Supported.Dictionary);
        Assert.Empty(Supported.Queue);
        Assert.Equal(0, Supported.LruCache.Count);
        Assert.Equal([0, 0], Supported.Array);
        Assert.Null(Supported.Reference);
        Assert.Equal(0, Supported.Number);
        Assert.Null(Supported.Nullable);
        Assert.Equal(0, Supported.Struct.First);
        Assert.Null(Supported.Struct.Second);
        Assert.Null(Supported.Immutable);
        Assert.Null(Supported.Property);
        _ = Assert.Single(Supported.Unmarked);
    }

    [Fact]
    public void AFieldThatFailsIsLoggedOnceAndDoesNotKeepOthersFromBeingCleared()
    {
        var fields = GameEndClearing.FindFields([typeof(Failing)]);
        Failing.AfterThem.Add(1);

        GameEndClearing.Clear(fields);
        GameEndClearing.Clear(fields);

        Assert.Empty(Failing.AfterThem);
        Assert.Equal(2, _errors.Count);
        Assert.Contains(
            "Failing.Throwing has [ClearOnGameEnd], but could not be cleared: "
                + "System.InvalidOperationException: expected",
            _errors[0],
            StringComparison.Ordinal
        );
        Assert.Contains("Failing.ReadOnly", _errors[1], StringComparison.Ordinal);
        Assert.Contains("it is readonly", _errors[1], StringComparison.Ordinal);
    }

    [Fact]
    public void FieldsThatCannotBeClearedAreLoggedAndLeftOut()
    {
        var fields = GameEndClearing.FindFields([
            typeof(Unsupported),
            typeof(UnsupportedGeneric<>),
        ]);

        Assert.Empty(fields);
        Assert.Equal(5, _errors.Count);
        Assert.Contains(_errors, e => e.EndsWith("it is a constant", StringComparison.Ordinal));
        Assert.Contains(
            _errors,
            e =>
                e.Contains("Unsupported.instance has", StringComparison.Ordinal)
                && e.EndsWith("it isn't static", StringComparison.Ordinal)
        );
        // The compiler's name for the field used to be shown, such as '<Property>k__BackingField'.
        Assert.Contains(
            _errors,
            e => e.Contains("Unsupported.Property has", StringComparison.Ordinal)
        );
        Assert.Contains(
            _errors,
            e => e.EndsWith("it has a value for each thread", StringComparison.Ordinal)
        );
        Assert.Contains(
            _errors,
            e => e.EndsWith("it is in a generic type", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void AGameScopedValueIsKeptWithinAGame()
    {
        var scoped = new GameScoped<List<int>>(() => []);

        scoped.Value.Add(1);

        Assert.Equal([1], scoped.Value);
    }

    [Fact]
    public void AGameScopedValueIsCreatedAgainAfterTheGameHasEnded()
    {
        var scoped = new GameScoped<List<int>>(() => [0]);

        for (var i = 0; i < 2; i++)
        {
            scoped.Value.Add(1);
            GameEndClearing.DropValues();

            Assert.Equal([0], scoped.Value);
        }
    }

    // A value from the main menu must not end up in the game started from there, which nothing has
    // ended before.
    [Fact]
    public void AGameScopedValueIsNotSharedWithAnotherGame()
    {
        _game = null;
        var scoped = new GameScoped<object>(() => new());
        var inMenu = scoped.Value;

        _game = new();
        var inGame = scoped.Value;
        Assert.NotSame(inMenu, inGame);
        Assert.Same(inGame, scoped.Value);

        _game = new();
        Assert.NotSame(inGame, scoped.Value);
    }

    [Fact]
    public void AGameScopedNullIsCreatedOnce()
    {
        var created = 0;
        var scoped = new GameScoped<string?>(() =>
        {
            created++;
            return null;
        });

        Assert.Null(scoped.Value);
        Assert.Null(scoped.Value);
        Assert.Equal(1, created);
    }

    [Fact]
    public void AGameScopedValueNeedsAFactory() =>
        Assert.Throws<ArgumentNullException>(() => new GameScoped<int>(null!));
}
