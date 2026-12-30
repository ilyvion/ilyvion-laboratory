// DebouncerTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;

namespace ilyvion.Laboratory.UnitTests;

public sealed class DebouncerTests : CoroutineTestBase
{
    private readonly DiagnosticsRegistry _original = DiagnosticsRegistry.Current;
    private readonly DiagnosticsRegistry _registry = new();
    private readonly DebounceQueue _queue;
    private readonly List<string> _ran = [];

    // In seconds.
    private int _now;
    private object? _currentGame = new();
    private bool _isLoading;

    public DebouncerTests()
    {
        DiagnosticsRegistry.Current = _registry;
        _queue = new(() => _now * Stopwatch.Frequency, () => _currentGame, () => _isLoading);
    }

    protected override void Dispose(bool disposing)
    {
        DiagnosticsRegistry.Current = _original;
        base.Dispose(disposing);
    }

    private Debouncer Create(Action action, float delay = 10f, bool runsInAnyGame = false) =>
        new(action, delay, runsInAnyGame, _queue);

    private Debouncer Create(string name, bool runsInAnyGame = false) =>
        Create(() => _ran.Add(name), runsInAnyGame: runsInAnyGame);

    private void UpdateAt(int now)
    {
        _now = now;
        _queue.Update();
    }

    [Fact]
    public void TheActionRunsOnceWhenTheDelayHasPassedSinceTheLastRequest()
    {
        var debouncer = Create("action");
        UpdateAt(0);
        Assert.False(debouncer.IsWaiting);

        debouncer.Request();
        UpdateAt(8);
        debouncer.Request();
        UpdateAt(17);
        Assert.Empty(_ran);
        Assert.True(debouncer.IsWaiting);

        UpdateAt(18);
        Assert.False(debouncer.IsWaiting);
        UpdateAt(100);
        Assert.Equal(["action"], _ran);

        debouncer.Request();
        UpdateAt(110);
        Assert.Equal(["action", "action"], _ran);
    }

    // Requests the action at every second from one time to another, both included.
    private void KeepRequesting(Debouncer debouncer, int from, int to)
    {
        for (var now = from; now <= to; now++)
        {
            _now = now;
            debouncer.Request();
            _queue.Update();
        }
    }

    [Fact]
    public void ByDefaultTheActionWaitsForAsLongAsRequestsKeepComing()
    {
        var debouncer = Create("action");

        KeepRequesting(debouncer, 0, 1000);

        Assert.Empty(_ran);
        Assert.True(debouncer.IsWaiting);
    }

    [Fact]
    public void ContinuousRequestsRunTheActionEachTimeTheLongestWaitHasPassed()
    {
        var debouncer = Create("action");
        debouncer.MaxWaitSeconds = 30f;

        KeepRequesting(debouncer, 0, 29);
        Assert.Empty(_ran);
        KeepRequesting(debouncer, 30, 30);
        Assert.Equal(["action"], _ran);
        Assert.False(debouncer.IsWaiting);

        // The next wait starts with the request at 31.
        KeepRequesting(debouncer, 31, 60);
        Assert.Equal(["action"], _ran);
        KeepRequesting(debouncer, 61, 61);
        Assert.Equal(["action", "action"], _ran);
    }

    [Fact]
    public void TheDelayStillRunsTheActionBeforeTheLongestWait()
    {
        var debouncer = Create("action");
        debouncer.MaxWaitSeconds = 30f;
        debouncer.Request();

        UpdateAt(9);
        Assert.Empty(_ran);
        UpdateAt(10);
        Assert.Equal(["action"], _ran);
        UpdateAt(30);
        Assert.Equal(["action"], _ran);
    }

    [Fact]
    public void ALongestWaitBelowTheDelayReplacesIt()
    {
        var debouncer = Create("action");
        debouncer.MaxWaitSeconds = 5f;
        debouncer.Request();

        UpdateAt(4);
        Assert.Empty(_ran);
        UpdateAt(5);
        Assert.Equal(["action"], _ran);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheLongestWaitStartsAgainAfterCancelAndRunNow(bool cancel)
    {
        var debouncer = Create("action");
        debouncer.MaxWaitSeconds = 30f;
        KeepRequesting(debouncer, 0, 20);
        if (cancel)
        {
            debouncer.Cancel();
        }
        else
        {
            debouncer.RunNow();
        }
        _ran.Clear();

        KeepRequesting(debouncer, 21, 50);
        Assert.Empty(_ran);
        KeepRequesting(debouncer, 51, 51);
        Assert.Equal(["action"], _ran);
    }

    [Theory]
    [InlineData(false, 45)]
    [InlineData(true, 30)]
    public void TheLongestWaitStartsAgainInAnotherGameUnlessTheActionRunsInAny(
        bool runsInAnyGame,
        int runsAt
    )
    {
        var debouncer = Create("action", runsInAnyGame);
        debouncer.MaxWaitSeconds = 30f;
        KeepRequesting(debouncer, 0, 14);

        // No update between the change of game and the next request, which would drop the old one.
        _currentGame = new();
        KeepRequesting(debouncer, 15, runsAt - 1);
        Assert.Empty(_ran);
        KeepRequesting(debouncer, runsAt, runsAt);
        Assert.Equal(["action"], _ran);
    }

    [Fact]
    public void TheLongestWaitDoesNotRunTheActionDuringLoading()
    {
        var debouncer = Create("action");
        debouncer.MaxWaitSeconds = 30f;
        _isLoading = true;
        KeepRequesting(debouncer, 0, 40);
        Assert.Empty(_ran);

        _isLoading = false;
        KeepRequesting(debouncer, 41, 41);
        Assert.Equal(["action"], _ran);
    }

    [Fact]
    public void DebouncersDoNotAffectEachOther()
    {
        var first = Create("first");
        var second = Create("second");
        first.Request();
        _now = 5;
        second.Request();

        UpdateAt(10);
        Assert.Equal(["first"], _ran);
        UpdateAt(15);
        Assert.Equal(["first", "second"], _ran);
    }

    [Fact]
    public void ACancelledActionDoesNotRun()
    {
        var debouncer = Create("action");
        debouncer.Cancel();
        debouncer.Request();
        debouncer.Cancel();

        Assert.False(debouncer.IsWaiting);
        UpdateAt(10);
        Assert.Empty(_ran);
    }

    [Fact]
    public void RunNowRunsOnlyAWaitingActionAndOnlyOnce()
    {
        var debouncer = Create("action");
        debouncer.RunNow();
        Assert.Empty(_ran);

        debouncer.Request();
        debouncer.RunNow();
        Assert.Equal(["action"], _ran);

        debouncer.RunNow();
        UpdateAt(10);
        Assert.Equal(["action"], _ran);
    }

    private static void Throws() => throw new InvalidOperationException("expected");

    [Fact]
    public void AnExceptionReachesTheCallerOfRunNowAndIsNotRecorded()
    {
        var debouncer = Create(Throws);
        debouncer.Request();

        _ = Assert.Throws<InvalidOperationException>(debouncer.RunNow);
        Assert.False(debouncer.IsWaiting);
        Assert.Empty(_registry.GetEvents());
    }

    [Fact]
    [ErrorsExpected("run by a Debouncer, failed:\n.*expected")]
    public void AnActionThatThrowsIsRecordedForItsModEachTime()
    {
        var debouncer = Create(Throws);
        debouncer.Request();
        UpdateAt(10);
        debouncer.Request();
        UpdateAt(20);

        var failure = Assert.IsType<FeatureFailedEvent>(Assert.Single(_registry.GetEvents()));
        Assert.Equal("DebouncerTests.Throws (run by a Debouncer)", failure.Subject);
        Assert.Equal(2, failure.Count);
        Assert.Equal(HealthStatus.Broken, failure.Status);
        Assert.Equal(typeof(DebouncerTests).Assembly, Assert.Single(failure.Sources));
    }

    [Fact]
    [ErrorsExpected("run by a Debouncer, failed:\n.*expected")]
    public void AnActionThatThrowsIsLoggedAndDoesNotStopTheOthers()
    {
        var failing = Create(() => throw new InvalidOperationException("expected"));
        failing.Request();
        Create("later").Request();

        UpdateAt(10);

        Assert.Equal(["later"], _ran);
        Assert.False(failing.IsWaiting);
    }

    [Fact]
    public void AnActionThatRequestsItselfWaitsForTheNextUpdate()
    {
        Debouncer? debouncer = null;
        debouncer = Create(
            () =>
            {
                _ran.Add("run");
                debouncer!.Request();
            },
            delay: 0f
        );
        debouncer.Request();

        UpdateAt(0);
        _ = Assert.Single(_ran);
        UpdateAt(0);
        Assert.Equal(2, _ran.Count);
    }

    [Fact]
    public void ActionsWaitUntilLoadingIsDone()
    {
        Create(() => _isLoading = true).Request();
        Create("later").Request();

        UpdateAt(10);
        Assert.Empty(_ran);
        UpdateAt(20);
        Assert.Empty(_ran);

        _isLoading = false;
        UpdateAt(20);
        Assert.Equal(["later"], _ran);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void OnlyActionsThatRunInAnyGameSurviveAChangeOfGame(bool hadGame, bool hasGame)
    {
        var oldGame = hadGame ? new object() : null;
        _currentGame = oldGame;
        var ofGame = Create("game");
        var ofAnyGame = Create("any", runsInAnyGame: true);
        ofGame.Request();
        ofAnyGame.Request();

        _currentGame = hasGame ? new object() : null;
        Assert.False(ofGame.IsWaiting);
        Assert.True(ofAnyGame.IsWaiting);
        UpdateAt(5);

        // Dropped, not kept until the game is the current one again.
        _currentGame = oldGame;
        UpdateAt(10);
        Assert.Equal(["any"], _ran);
    }

    [Fact]
    public void RunNowDoesNotRunAnActionOfAGameThatWasLeft()
    {
        var debouncer = Create("game");
        debouncer.Request();
        _currentGame = null;

        debouncer.RunNow();

        Assert.Empty(_ran);
    }

    [Fact]
    public void ARequestInTheNextGameBelongsToThatGame()
    {
        var debouncer = Create("game");
        debouncer.Request();
        _currentGame = new();
        debouncer.Request();

        UpdateAt(10);

        Assert.Equal(["game"], _ran);
    }

    private void RequestWhenQuitting(Action action, bool runsInAnyGame = false)
    {
        var debouncer = Create(action, runsInAnyGame: runsInAnyGame);
        debouncer.RunsWhenQuitting = true;
        debouncer.Request();
    }

    [Fact]
    public void QuittingRunsOnlyWaitingActionsThatAskForIt()
    {
        RequestWhenQuitting(() => _ran.Add("opted in"));
        Create("default").Request();
        Create(() => _ran.Add("not requested")).RunsWhenQuitting = true;

        _queue.RunWhenQuitting();
        Assert.Equal(["opted in"], _ran);

        _queue.RunWhenQuitting();
        Assert.Equal(["opted in"], _ran);
    }

    [Fact]
    [ErrorsExpected("run by a Debouncer, failed:\n.*expected")]
    public void AnActionThatThrowsWhenQuittingIsLoggedAndDoesNotStopTheOthers()
    {
        RequestWhenQuitting(() => throw new InvalidOperationException("expected"));
        RequestWhenQuitting(() => _ran.Add("later"));

        _queue.RunWhenQuitting();

        Assert.Equal(["later"], _ran);
    }

    [Fact]
    public void QuittingDoesNotRunActionsOfAGameThatWasLeft()
    {
        RequestWhenQuitting(() => _ran.Add("game"));
        RequestWhenQuitting(() => _ran.Add("any"), runsInAnyGame: true);
        _currentGame = null;

        _queue.RunWhenQuitting();

        Assert.Equal(["any"], _ran);
    }

    [Fact]
    public void QuittingDuringLoadingRunsNothing()
    {
        RequestWhenQuitting(() => _ran.Add("action"), runsInAnyGame: true);
        _isLoading = true;

        _queue.RunWhenQuitting();

        Assert.Empty(_ran);
    }

    [Fact]
    public void AnActionThatRequestsItselfWhenQuittingRunsOnce()
    {
        Debouncer? debouncer = null;
        debouncer = Create(() =>
        {
            _ran.Add("run");
            debouncer!.Request();
        });
        debouncer.RunsWhenQuitting = true;
        debouncer.Request();

        _queue.RunWhenQuitting();

        _ = Assert.Single(_ran);
    }

    [Fact]
    public void QuittingFromAnActionRunsTheOthersOnce()
    {
        Create(_queue.RunWhenQuitting).Request();
        RequestWhenQuitting(() => _ran.Add("other"));

        UpdateAt(10);

        Assert.Equal(["other"], _ran);
    }

    [Fact]
    public void CreatingOneWithoutAnActionThrows() =>
        _ = Assert.Throws<ArgumentNullException>(() => Create((Action)null!));
}
