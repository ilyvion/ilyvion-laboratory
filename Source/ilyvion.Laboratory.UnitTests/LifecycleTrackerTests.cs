// LifecycleTrackerTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class LifecycleTrackerTests : IDisposable
{
    private sealed class FakeGame(params string[] maps)
    {
        internal List<string> Maps { get; } = [.. maps];
    }

    private readonly DiagnosticsRegistry _original = DiagnosticsRegistry.Current;
    private readonly DiagnosticsRegistry _registry = new();
    private readonly List<string> _errors = [];
    private readonly List<string> _calls = [];
    private readonly LifecycleTracker<FakeGame, string> _tracker;
    private Action<string> _onCall = _ => { };

    public LifecycleTrackerTests()
    {
        DiagnosticsRegistry.Current = _registry;
        Logger.ErrorOutput = _errors.Add;
        _tracker = new(
            game => game.Maps,
            _ => Called("new game"),
            _ => Called("loaded"),
            _ => Called("ending"),
            map => Called($"{map} ready"),
            map => Called($"{map} removed")
        );
    }

    public void Dispose()
    {
        DiagnosticsRegistry.Current = _original;
        Logger.ResetOutputs();
    }

    private void Called(string call)
    {
        _calls.Add(call);
        _onCall(call);
    }

    [Fact]
    public void TheMapsOfANewGameAreReadyOnceItHasStarted()
    {
        _tracker.MapGenerated("a");
        Assert.Empty(_calls);

        _tracker.NewGameStarted(new("a"));

        Assert.Equal(["new game", "a ready"], _calls);
    }

    [Fact]
    public void TheMapsOfASaveAreReadyOnceItIsLoaded()
    {
        _tracker.GameLoaded(new("a", "b"));

        Assert.Equal(["loaded", "a ready", "b ready"], _calls);
    }

    [Fact]
    public void MapsGeneratedAndRemovedLaterAreReported()
    {
        _tracker.GameLoaded(new());
        _calls.Clear();

        _tracker.MapGenerated("a");
        _tracker.MapRemoved("a");

        Assert.Equal(["a ready", "a removed"], _calls);
    }

    // Leaving a game goes through several methods that each report it.
    [Fact]
    public void AGameEndsOnce()
    {
        _tracker.GameLoaded(new("a"));
        _calls.Clear();

        _tracker.GameEnding();
        _tracker.GameEnding();
        _tracker.MapRemoved("a");

        Assert.Equal(["ending"], _calls);
    }

    [Fact]
    public void AGameThatNeverStartedDoesNotEnd()
    {
        _tracker.GameEnding();

        Assert.Empty(_calls);
    }

    [Fact]
    public void TheNextGameIsReportedLikeTheFirst()
    {
        _tracker.GameLoaded(new("a"));
        _tracker.GameEnding();
        _calls.Clear();

        _tracker.GameLoaded(new("a"));
        _tracker.GameEnding();

        Assert.Equal(["loaded", "a ready", "ending"], _calls);
    }

    [Fact]
    public void AMapGeneratedByACallbackIsReadyOnce()
    {
        var game = new FakeGame("a");
        _onCall = call =>
        {
            if (call == "loaded")
            {
                game.Maps.Add("b");
                _tracker.MapGenerated("b");
            }
        };

        _tracker.GameLoaded(game);

        Assert.Equal(["loaded", "b ready", "a ready"], _calls);
    }

    [Fact]
    public void AMapRemovedByACallbackBeforeItWasReadyIsNotReported()
    {
        var game = new FakeGame("a", "b");
        _onCall = call =>
        {
            if (call == "a ready")
            {
                _ = game.Maps.Remove("b");
                _tracker.MapRemoved("b");
            }
        };

        _tracker.GameLoaded(game);

        Assert.Equal(["loaded", "a ready"], _calls);
    }

    [Fact]
    public void NoMapIsReadyAfterACallbackHasLeftTheGame()
    {
        _onCall = call =>
        {
            if (call == "loaded")
            {
                _tracker.GameEnding();
            }
        };

        _tracker.GameLoaded(new("a"));

        Assert.Equal(["loaded", "ending"], _calls);
    }

    private static void Throws() => throw new InvalidOperationException("expected");

    [Fact]
    public void ACallbackThatFailsIsReportedEachTimeAndDoesNotStopTheOthers()
    {
        var runs = 0;
        List<Action> callbacks = [Throws, () => runs++];

        LifecycleCallbacks.Run("GameLoaded", callbacks, callback => callback());
        LifecycleCallbacks.Run("GameLoaded", callbacks, callback => callback());

        Assert.Equal(2, runs);
        Assert.Equal(2, _errors.Count);
        Assert.Contains(
            "LifecycleTrackerTests.Throws (GameLoaded) failed:\nSystem.InvalidOperationException: expected",
            _errors[0],
            StringComparison.Ordinal
        );
        var failure = Assert.IsType<FeatureFailedEvent>(Assert.Single(_registry.GetEvents()));
        Assert.Equal(2, failure.Count);
        Assert.Equal(HealthStatus.Broken, failure.Status);
        Assert.Equal(typeof(LifecycleTrackerTests).Assembly, Assert.Single(failure.Sources));
    }

    // The compiler's name for a lambda used to be shown, such as 'MyMod+<>c.<.ctor>b__0_0'.
    [Fact]
    public void ALambdaThatFailsIsNamedAfterTheMethodItIsWrittenIn()
    {
        const string name =
            $"{nameof(LifecycleTrackerTests)}.{nameof(ALambdaThatFailsIsNamedAfterTheMethodItIsWrittenIn)} (GameLoaded)";

        LifecycleCallbacks.Run<Action>(
            "GameLoaded",
            [() => throw new InvalidOperationException("expected")],
            callback => callback()
        );

        Assert.Equal(name, Assert.Single(_registry.GetEvents()).Subject);
        Assert.Contains(
            $"The callback {name} failed:",
            Assert.Single(_errors),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void HandlersOfAnEventAreSplitSoThatEachRuns()
    {
        var runs = 0;
        Action? handlers = null;
        Assert.Empty(LifecycleCallbacks.Split(handlers));

        handlers += Throws;
        handlers += () => runs++;
        LifecycleCallbacks.Run("Test", LifecycleCallbacks.Split(handlers), run => run());

        Assert.Equal(1, runs);
        _ = Assert.Single(_errors);
    }
}
