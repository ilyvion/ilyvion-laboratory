// MainThreadQueueTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class MainThreadQueueTests : CoroutineTestBase
{
    private const string ActionFailedLog = "queued to run on the main thread, failed:\n.*expected";

    private readonly MainThreadQueue _queue = new();
    private readonly List<string> _ran = [];
    private object? _currentGame = new();
    private bool _isLoading;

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
