// MainThreadQueueTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class MainThreadQueueTests : CoroutineTestBase
{
    private const string ActionFailedLog = "queued to run on the main thread, failed:\n.*expected";

    private readonly DiagnosticsRegistry _original = DiagnosticsRegistry.Current;
    private readonly DiagnosticsRegistry _registry = new();
    private readonly MainThreadQueue _queue = new();
    private readonly List<string> _ran = [];
    private readonly CancellationTokenSource _cancellation = new();
    private object? _currentGame = new();
    private bool _isLoading;

    public MainThreadQueueTests()
    {
        DiagnosticsRegistry.Current = _registry;
    }

    protected override void Dispose(bool disposing)
    {
        DiagnosticsRegistry.Current = _original;
        _cancellation.Dispose();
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
    [ErrorsExpected(
        $"The action MainThreadQueueTests.{nameof(TheLogTellsLambdasOfTheSameMethodApart)}, queued to run on the main thread, failed:\n.*first",
        $"The action MainThreadQueueTests.{nameof(TheLogTellsLambdasOfTheSameMethodApart)} #2, queued to run on the main thread, failed:\n.*second"
    )]
    public void TheLogTellsLambdasOfTheSameMethodApart()
    {
        _queue.EnqueueAlways(() => throw new InvalidOperationException("first"));
        _queue.EnqueueAlways(() => throw new InvalidOperationException("second"));

        Drain();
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

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    // Runs the queue on this thread until the other one is done, as the game does every frame.
    private void DrainUntilDone(Task task)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (!task.IsCompleted)
        {
            Assert.True(stopwatch.Elapsed < Timeout, "The other thread is still waiting.");
            Drain();
            _ = Thread.Yield();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AWaitingThreadGetsTheResultFromTheThreadThatRunsTheQueue(bool always)
    {
        var game = _currentGame;
        var waiting = Task.Run(() =>
            always
                ? _queue.RunAndWaitAlways(() => Environment.CurrentManagedThreadId, default)
                : _queue.RunAndWaitForGame(() => Environment.CurrentManagedThreadId, game, default)
        );
        var drainingThread = Environment.CurrentManagedThreadId;

        DrainUntilDone(waiting);

        Assert.Equal(drainingThread, await waiting.ConfigureAwait(true));
    }

    [Fact]
    public async Task AWaitingThreadGetsTheExceptionAndItIsNotReported()
    {
        static int ThrowsForCaller()
        {
            throw new InvalidOperationException("expected");
        }
        var waiting = Task.Run(() => _queue.RunAndWaitAlways(ThrowsForCaller, default));

        DrainUntilDone(waiting);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => waiting);
        Assert.Contains(nameof(ThrowsForCaller), exception.StackTrace, StringComparison.Ordinal);
        Assert.Empty(_registry.GetEvents());
    }

    [Fact]
    public async Task AThreadThatWaitsForAGameThatWasLeftIsReleased()
    {
        var oldGame = _currentGame;
        _currentGame = new();
        var waiting = Task.Run(() =>
            _queue.RunAndWaitForGame(
                () =>
                {
                    _ran.Add("old game");
                    return 0;
                },
                oldGame,
                default
            )
        );

        DrainUntilDone(waiting);

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        Assert.Empty(_ran);
    }

    [Fact]
    public async Task CancellingReleasesTheThreadAndKeepsTheFunctionFromRunning()
    {
        var waiting = Task.Run(() =>
            _queue.RunAndWaitAlways(
                () =>
                {
                    _ran.Add("cancelled");
                    return 0;
                },
                _cancellation.Token
            )
        );

        // Usually long enough for the function to be queued. If not, it never is.
        _cancellation.CancelAfter(50);
        Assert.Same(waiting, await Task.WhenAny(waiting, Task.Delay(Timeout)));
        Drain();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        Assert.Empty(_ran);
    }

    [Fact]
    public void NothingIsQueuedWithATokenThatIsAlreadyCancelled()
    {
        _ = Assert.ThrowsAny<OperationCanceledException>(() =>
            _queue.RunAndWaitAlways(
                () =>
                {
                    _ran.Add("cancelled");
                    return 0;
                },
                new CancellationToken(canceled: true)
            )
        );

        Drain();

        Assert.Empty(_ran);
    }

    [Fact]
    public async Task CancellingAFunctionThatHasStartedStillReturnsItsResult()
    {
        Task<int>? waiting = null;
        var wasReleasedEarly = false;
        waiting = Task.Run(() =>
            _queue.RunAndWaitAlways(
                () =>
                {
                    _cancellation.Cancel();
                    // Enough time for the waiting thread to notice.
                    Thread.Sleep(50);
                    wasReleasedEarly = Volatile.Read(ref waiting)?.IsCompleted ?? false;
                    return 7;
                },
                _cancellation.Token
            )
        );

        DrainUntilDone(waiting);

        Assert.Equal(7, await waiting.ConfigureAwait(true));
        Assert.False(wasReleasedEarly);
    }
}
