// MainThreadQueueTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class MainThreadQueueTests : CoroutineTestBase
{
    private const string ActionFailedLog = "queued to run on the main thread, failed:\n.*expected";

    private readonly DiagnosticsRegistry _original = DiagnosticsRegistry.Current;
    private readonly DiagnosticsRegistry _registry = new();
    private readonly MainThreadQueue _queue = new();
    private readonly List<string> _ran = [];
    private object? _currentGame = new();
    private bool _isLoading;

    public MainThreadQueueTests()
    {
        DiagnosticsRegistry.Current = _registry;
    }

    protected override void Dispose(bool disposing)
    {
        DiagnosticsRegistry.Current = _original;
        base.Dispose(disposing);
    }

    private void Drain() => _queue.Drain(() => _isLoading, () => _currentGame);

    private void EnqueueForCurrentGame(string name) =>
        _queue.EnqueueForGame(() => _ran.Add(name), _currentGame);

    [Fact]
    public void ActionsRunOnceInTheOrderTheyWereQueued()
    {
        EnqueueForCurrentGame("first");
        _queue.EnqueueAlways(() => _ran.Add("second"));
        EnqueueForCurrentGame("third");
        Assert.Empty(_ran);

        Drain();
        Drain();

        Assert.Equal(["first", "second", "third"], _ran);
    }

    [Fact]
    [ErrorsExpected(ActionFailedLog)]
    public void AnActionThatThrowsIsLoggedAndDoesNotStopTheOthers()
    {
        _queue.EnqueueAlways(() => throw new InvalidOperationException("expected"));
        EnqueueForCurrentGame("later");

        Drain();

        Assert.Equal(["later"], _ran);
    }

    private static void Throws() => throw new InvalidOperationException("expected");

    [Fact]
    [ErrorsExpected(ActionFailedLog)]
    public void AnActionThatThrowsIsRecordedForItsModEachTime()
    {
        _queue.EnqueueAlways(Throws);
        _queue.EnqueueAlways(Throws);

        Drain();

        var failure = Assert.IsType<FeatureFailedEvent>(Assert.Single(_registry.GetEvents()));
        Assert.Equal(
            "MainThreadQueueTests.Throws (queued to run on the main thread)",
            failure.Subject
        );
        Assert.Equal(2, failure.Count);
        Assert.Equal(HealthStatus.Broken, failure.Status);
        Assert.Equal(typeof(MainThreadQueueTests).Assembly, Assert.Single(failure.Sources));
    }

    [Fact]
    [ErrorsExpected(
        $"The action MainThreadQueueTests.{nameof(ALambdaThatThrowsIsNamedAfterTheMethodItIsIn)}, "
            + ActionFailedLog
    )]
    public void ALambdaThatThrowsIsNamedAfterTheMethodItIsIn()
    {
        _queue.EnqueueAlways(() => throw new InvalidOperationException("expected"));

        Drain();

        Assert.StartsWith(
            $"MainThreadQueueTests.{nameof(ALambdaThatThrowsIsNamedAfterTheMethodItIsIn)} (",
            Assert.Single(_registry.GetEvents()).Subject,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void AnActionQueuedByAnotherWaitsForTheNextTime()
    {
        void QueuesItself()
        {
            _ran.Add("run");
            _queue.EnqueueAlways(QueuesItself);
        }
        _queue.EnqueueAlways(QueuesItself);

        Drain();
        _ = Assert.Single(_ran);

        Drain();
        Assert.Equal(2, _ran.Count);
    }

    [Fact]
    public void ActionsWaitUntilLoadingIsDone()
    {
        EnqueueForCurrentGame("game");
        _queue.EnqueueAlways(() => _ran.Add("always"));

        _isLoading = true;
        Drain();
        Assert.Empty(_ran);

        _isLoading = false;
        Drain();
        Assert.Equal(["game", "always"], _ran);
    }

    [Fact]
    public void ActionsAfterOneThatStartsLoadingWaitUntilLoadingIsDone()
    {
        _queue.EnqueueAlways(() => _isLoading = true);
        EnqueueForCurrentGame("later");

        Drain();
        Assert.Empty(_ran);

        _isLoading = false;
        Drain();
        Assert.Equal(["later"], _ran);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void OnlyActionsThatAlwaysRunSurviveAChangeOfGame(bool hadGame, bool hasGame)
    {
        var oldGame = hadGame ? new object() : null;
        _currentGame = oldGame;
        EnqueueForCurrentGame("game");
        _queue.EnqueueAlways(() => _ran.Add("always"));

        _currentGame = hasGame ? new object() : null;
        Drain();
        Assert.Equal(["always"], _ran);

        // Dropped, not kept until the game is the current one again.
        _currentGame = oldGame;
        Drain();
        Assert.Equal(["always"], _ran);
    }

    [Fact]
    public void ActionsQueuedWithoutAGameRunWhileThereIsStillNone()
    {
        _currentGame = null;
        EnqueueForCurrentGame("menu");

        Drain();

        Assert.Equal(["menu"], _ran);
    }

    [Fact]
    public void ActionsAfterOneThatLeavesTheGameAreDropped()
    {
        _queue.EnqueueAlways(() => _currentGame = null);
        EnqueueForCurrentGame("later");

        Drain();

        Assert.Empty(_ran);
    }
}
