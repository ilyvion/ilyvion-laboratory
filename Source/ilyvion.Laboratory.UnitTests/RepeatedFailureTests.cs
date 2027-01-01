// RepeatedFailureTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Runtime.CompilerServices;

namespace ilyvion.Laboratory.UnitTests;

public sealed class RepeatedFailureTests : CoroutineTestBase
{
    private const string BodyLog = "MoveNext caused exception on coroutine";
    private const string ResumeConditionLog = "The resume condition of coroutine";
    private const string UpdateLog = "MultiTickCachedValue's updater failed";

    private static readonly Assembly _testAssembly = typeof(RepeatedFailureTests).Assembly;

    private readonly DiagnosticsRegistry _original = DiagnosticsRegistry.Current;
    private readonly DiagnosticsRegistry _registry = new();

    public RepeatedFailureTests()
    {
        DiagnosticsRegistry.Current = _registry;
        // The default needs the game.
        InvolvedPatches.NameOfMod = _ => null;
    }

    protected override void Dispose(bool disposing)
    {
        DiagnosticsRegistry.Current = _original;
        InvolvedPatches.ResetNameOfMod();
        base.Dispose(disposing);
    }

    private static Coroutine Fails(string message = "expected")
    {
        yield return ResumeImmediately.Singleton;
        throw new InvalidOperationException(message);
    }

    private static Coroutine Ends()
    {
        yield break;
    }

    private string[] FirstLines() =>
        [.. _registry.GetEvents().Select(e => e.ReportText.Split('\n')[0])];

    // The default debug handle has a hash code, which is another one for each coroutine.
    [Fact]
    [WarningsExpected(BodyLog)]
    public void ACoroutineThatFailsAgainIsCountedWithItsLatestException()
    {
        Fails("first").RunImmediatelyToCompletion(out _);
        WithScheduler(scheduler =>
        {
            _ = CoroutineScheduler.StartCoroutine(Fails("second"));
            _ = CoroutineScheduler.StartCoroutine<int>(_ => Fails("third"));
            scheduler.Tick();
            scheduler.Tick();
        });

        var recorded = Assert.IsType<CoroutineFailedEvent>(Assert.Single(_registry.GetEvents()));
        Assert.Equal(3, recorded.Count);
        Assert.Equal(HealthStatus.Broken, recorded.Status);
        Assert.Equal(_testAssembly, Assert.Single(recorded.Sources));
        Assert.StartsWith(
            "Coroutine RepeatedFailureTests.Fails failed (3 times, this is the latest):\n"
                + "System.InvalidOperationException: third",
            recorded.ReportText,
            StringComparison.Ordinal
        );
    }

    [Fact]
    [WarningsExpected(BodyLog)]
    public void ACoroutineIsRecordedWithTheNameItWasStartedWith() =>
        WithScheduler(scheduler =>
        {
            _ = CoroutineScheduler.StartCoroutine(Fails(), debugHandle: "given name");
            scheduler.Tick();
            scheduler.Tick();

            Assert.Equal(["Coroutine given name failed:"], FirstLines());
        });

    [Fact]
    [WarningsExpected(ResumeConditionLog)]
    public void AFailedResumeConditionIsRecorded()
    {
        static Coroutine Waits()
        {
            yield return new ResumeWhenTrue(() => throw new InvalidOperationException("expected"));
        }

        Waits().RunImmediatelyToCompletion(out _);

        Assert.Equal(
            ["The resume condition of coroutine RepeatedFailureTests.Waits failed:"],
            FirstLines()
        );
    }

    [Fact]
    [WarningsExpected(BodyLog)]
    [ErrorsExpected("The failed callback of", "The finished callback of")]
    public void FailedCallbacksAreRecordedApartFromTheCoroutine() =>
        WithScheduler(scheduler =>
        {
            _ = CoroutineScheduler.StartCoroutine(
                Fails(),
                () => throw new InvalidOperationException("finished"),
                _ => throw new InvalidOperationException("failed"),
                "name"
            );
            scheduler.Tick();
            scheduler.Tick();

            Assert.Equal(
                [
                    "Coroutine name failed:",
                    "The failed callback of coroutine name failed:",
                    "The finished callback of coroutine name failed:",
                ],
                FirstLines()
            );
        });

    // The coroutine is a list, which no mod's assembly has the type of.
    [Fact]
    [ErrorsExpected("The finished callback of")]
    public void AFailedCallbackComesFromTheAssemblyOfTheCallback() =>
        WithScheduler(scheduler =>
        {
            List<IResumeCondition> conditions = [];
            _ = CoroutineScheduler.StartCoroutine(
                conditions,
                () => throw new InvalidOperationException("expected")
            );
            scheduler.Tick();

            Assert.Equal(_testAssembly, _registry.GetEvents().Single().Sources[0]);
        });

    [Fact]
    [ErrorsExpected("Disposing coroutine")]
    public void AFailedFinallyBlockIsRecorded()
    {
        static Coroutine CleansUp()
        {
            try
            {
                yield return ResumeImmediately.Singleton;
            }
            finally
            {
                ThrowExpected();
            }
        }

        WithScheduler(scheduler =>
        {
            var handle = CoroutineScheduler.StartCoroutine(CleansUp(), debugHandle: "name");
            scheduler.Tick();
            handle.Cancel();
        });

        Assert.Equal(["Disposing coroutine name failed:"], FirstLines());
    }

    private static void ThrowExpected() => throw new InvalidOperationException("expected");

    [Fact]
    [ErrorsExpected("threw an exception after it was cancelled")]
    public void AnExceptionAfterTheCoroutineWasCancelledIsRecorded()
    {
        CoroutineHandle? handle = null;

        Coroutine CancelsItself()
        {
            handle!.Cancel();
            ThrowExpected();
            yield break;
        }

        WithScheduler(scheduler =>
        {
            handle = CoroutineScheduler.StartCoroutine(CancelsItself(), debugHandle: "name");
            scheduler.Tick();
        });

        Assert.Equal(["Coroutine name failed:"], FirstLines());
    }

    [Fact]
    public void CoroutinesThatEndOrAreCancelledAreNotRecorded()
    {
        WithScheduler(scheduler =>
        {
            _ = CoroutineScheduler.StartCoroutine(Ends());
            CoroutineScheduler.StartCoroutine(Fails()).Cancel();
            scheduler.Tick();
        });

        Assert.Empty(_registry.GetEvents());
    }

    private static Coroutine WaitsFor(CoroutineHandle awaited)
    {
        yield return awaited.ResumeWhenOtherCoroutineSucceeds();
    }

    private static Coroutine WaitsForever()
    {
        yield return new ResumeWhenTrue(() => false);
    }

    /// <summary>
    /// Cancels a coroutine by cancelling the one that started it, while others wait for it directly
    /// and through each other. Returns the coroutines that waited.
    /// </summary>
    private static CoroutineHandle[] CancelAwaitedCoroutine(Action<CoroutineHandle> cancel)
    {
        CoroutineHandle[] waiting = [];
        WithScheduler(scheduler =>
        {
            CoroutineHandle? child = null;
            Coroutine StartsChild()
            {
                child = CoroutineScheduler.StartCoroutine(WaitsForever());
                yield return new ResumeWhenTrue(() => false);
            }

            var parent = CoroutineScheduler.StartCoroutine(StartsChild());
            scheduler.Tick();
            var direct = CoroutineScheduler.StartCoroutine(WaitsFor(child!), debugHandle: "direct");
            var indirect = CoroutineScheduler.StartCoroutine(WaitsFor(direct));
            waiting = [direct, indirect];
            scheduler.Tick();
            Assert.Equal([direct], CoroutineScheduler.GetCoroutinesWaitingFor([parent, child!]));

            cancel(parent);
            scheduler.Tick();
            scheduler.Tick();
        });
        return waiting;
    }

    [Fact]
    [WarningsExpected(ResumeConditionLog)]
    public void WaitingForACoroutineThatThePlayerCancelledIsNotRecorded()
    {
        var waiting = CancelAwaitedCoroutine(handle => handle.CancelByPlayer());

        Assert.All(
            waiting,
            handle => Assert.IsAssignableFrom<OperationCanceledException>(handle.Exception)
        );
        Assert.Empty(_registry.GetEvents());
    }

    // A mod that cancels a coroutine another one still waits for has a mistake in it.
    [Fact]
    [WarningsExpected(ResumeConditionLog)]
    public void WaitingForACoroutineThatItsModCancelledIsRecorded()
    {
        _ = CancelAwaitedCoroutine(handle => handle.Cancel());

        Assert.Contains("The resume condition of coroutine direct failed:", FirstLines());
    }

    [Fact]
    [WarningsExpected(
        $"Updating the value from RepeatedFailureTests.{nameof(AnUpdateThatWaitedForACoroutineThePlayerCancelledIsNotRecorded)} failed;"
    )]
    public void AnUpdateThatWaitedForACoroutineThePlayerCancelledIsNotRecorded() =>
        WithScheduler(scheduler =>
        {
            var awaited = CoroutineScheduler.StartCoroutine(WaitsForever());
            MultiTickCachedValue<int> cached = new(42, _ => WaitsFor(awaited));
            _ = cached.ForceUpdate();
            scheduler.Tick();
            scheduler.Tick();

            awaited.CancelByPlayer();
            scheduler.Tick();
            scheduler.Tick();

            Assert.True(cached.IsFailed);
            Assert.Equal(42, cached.Value);
            Assert.Empty(_registry.GetEvents());
        });

    private static class Outer
    {
        internal static class RepeatedFailureTests
        {
            internal static Coroutine Fails()
            {
                yield return ResumeImmediately.Singleton;
                throw new InvalidOperationException("other");
            }
        }
    }

    // They used to be shown as one problem with only the latest error.
    [Fact]
    [WarningsExpected(
        $@"{BodyLog} Immediate RepeatedFailureTests\.Fails\(-?\d+\):",
        $@"{BodyLog} Immediate RepeatedFailureTests\.Fails\(-?\d+\) #2:"
    )]
    public void CoroutinesOfClassesWithTheSameNameAreDifferentProblems()
    {
        Fails().RunImmediatelyToCompletion(out _);
        Outer.RepeatedFailureTests.Fails().RunImmediatelyToCompletion(out _);
        Outer.RepeatedFailureTests.Fails().RunImmediatelyToCompletion(out _);

        Assert.Equal(
            [
                "Coroutine RepeatedFailureTests.Fails failed:",
                "Coroutine RepeatedFailureTests.Fails #2 failed (2 times, this is the latest):",
            ],
            FirstLines()
        );
    }

    private static Coroutine FailsGeneric<T>()
    {
        yield return ResumeImmediately.Singleton;
        throw new InvalidOperationException(typeof(T).Name);
    }

    [Fact]
    [WarningsExpected(
        $@"{BodyLog} Immediate RepeatedFailureTests\.FailsGeneric<Int32>\(-?\d+\):",
        $@"{BodyLog} Immediate RepeatedFailureTests\.FailsGeneric<String>\(-?\d+\):"
    )]
    public void AGenericCoroutineIsOneProblemForAllItsTypes()
    {
        FailsGeneric<int>().RunImmediatelyToCompletion(out _);
        FailsGeneric<string>().RunImmediatelyToCompletion(out _);

        Assert.Equal(
            [
                "Coroutine RepeatedFailureTests.FailsGeneric<String> failed (2 times, this is the latest):",
            ],
            FirstLines()
        );
    }

    private sealed class Generic<T>
    {
        internal void Throws() => throw new InvalidOperationException(typeof(T).Name);

        internal Coroutine Update(AnyBoxed<int> box) =>
            throw new InvalidOperationException(typeof(T).Name);
    }

    [Fact]
    [WarningsExpected(
        @"A delayed call of Generic<Int32>\.Throws threw an exception:",
        @"A delayed call of Generic<String>\.Throws threw an exception:"
    )]
    public void AGenericCallbackThatRunsLaterIsOneProblemForAllItsTypes() =>
        WithScheduler(scheduler =>
        {
            _ = CoroutineScheduler.RunAfter(1, new Generic<int>().Throws, null, null, false);
            _ = CoroutineScheduler.RunAfter(1, new Generic<string>().Throws, null, null, false);
            scheduler.Tick();
            scheduler.Tick();

            Assert.Equal(
                ["A delayed call of Generic<String>.Throws failed (2 times, this is the latest):"],
                FirstLines()
            );
        });

    [Fact]
    [ErrorsExpected(
        @"Generic<Int32>\.Throws, which is called every",
        @"Generic<String>\.Throws, which is called every"
    )]
    public void AGenericCallbackThatRunsRegularlyIsOneProblemForAllItsTypes() =>
        WithScheduler(scheduler =>
        {
            CoroutineScheduler.RunEvery(1, new Generic<int>().Throws, null, null);
            CoroutineScheduler.RunEvery(1, new Generic<string>().Throws, null, null);
            var handle = Assert.Single(CoroutineScheduler.GetCoroutineSnapshots()).Handle;

            Assert.Equal([("Generic<>.Throws", 2)], CoroutineScheduler.GetCallbackNames(handle));

            scheduler.Tick();

            Assert.Equal(
                ["A regular call of Generic<String>.Throws failed (2 times, this is the latest):"],
                FirstLines()
            );
        });

    [Fact]
    [ErrorsExpected(
        @"The action Generic<Int32>\.Throws, for a test, failed",
        @"The action Generic<String>\.Throws, for a test, failed",
        @"The callback Generic<Int32>\.Throws \(Test\) failed"
    )]
    public void AGenericActionIsOneProblemForAllItsTypes()
    {
        MainThreadQueue.RunAndLogFailure(new Generic<int>().Throws, "for a test");
        MainThreadQueue.RunAndLogFailure(new Generic<string>().Throws, "for a test");
        LifecycleCallbacks.Run<Action>("Test", [new Generic<int>().Throws], run => run());

        Assert.Equal(
            [
                "Generic<String>.Throws (for a test) failed (2 times, this is the latest):",
                "Generic<Int32>.Throws (Test) failed:",
            ],
            FirstLines()
        );
    }

    [Fact]
    [WarningsExpected(
        @"Updating the value from Generic<Int32>\.Update failed;",
        @"Updating the value from Generic<String>\.Update failed;",
        UpdateLog
    )]
    public void AGenericUpdaterIsOneProblemForAllItsTypes()
    {
        MultiTickCachedValue<int> first = new(1, new Generic<int>().Update);
        MultiTickCachedValue<int> second = new(1, new Generic<string>().Update);
        Update(first);
        Update(second);

        Assert.Equal(
            [
                "Updating the value from Generic<String>.Update fails, its previous value is kept "
                    + "(2 times, this is the latest):",
            ],
            FirstLines()
        );
        // Caches that were garbage collected no longer count as failing.
        GC.KeepAlive(first);
        GC.KeepAlive(second);
    }

    /// <summary>
    /// Records a problem with other code in the same part of a coroutine called 'name', so that the
    /// next one is the second with that name.
    /// </summary>
    private void RecordOtherFailure(CoroutinePart part) =>
        _registry.Record(
            new CoroutineFailedEvent(
                "name",
                part,
                new InvalidOperationException("other"),
                [_testAssembly]
            )
        );

    // The log used to have the same name for both, unlike the mod health window.
    [Fact]
    [WarningsExpected("The resume condition of coroutine name #2 threw an exception:")]
    [ErrorsExpected(
        "The failed callback of coroutine name #2 threw an exception:",
        "Disposing coroutine name #2 threw an exception:",
        "Coroutine name #2 threw an exception after it was cancelled:"
    )]
    public void TheLogNumbersFailuresInAllPartsOfCoroutinesWithTheSameName()
    {
        CoroutineHandle? cancelled = null;

        static Coroutine Waits()
        {
            yield return new ResumeWhenTrue(() => throw new InvalidOperationException("expected"));
        }
        static Coroutine CleansUp()
        {
            try
            {
                yield return new ResumeWhenTrue(() => false);
            }
            finally
            {
                ThrowExpected();
            }
        }
        Coroutine CancelsItself()
        {
            cancelled!.Cancel();
            ThrowExpected();
            yield break;
        }

        RecordOtherFailure(CoroutinePart.ResumeCondition);
        RecordOtherFailure(CoroutinePart.FailedCallback);
        RecordOtherFailure(CoroutinePart.Cleanup);
        RecordOtherFailure(CoroutinePart.Body);
        WithScheduler(scheduler =>
        {
            _ = CoroutineScheduler.StartCoroutine(
                Waits(),
                coroutineFailedCallback: _ => throw new InvalidOperationException("failed"),
                debugHandle: "name"
            );
            var cleansUp = CoroutineScheduler.StartCoroutine(CleansUp(), debugHandle: "name");
            cancelled = CoroutineScheduler.StartCoroutine(CancelsItself(), debugHandle: "name");
            scheduler.Tick();
            scheduler.Tick();
            cleansUp.Cancel();
        });
    }

    [Fact]
    [ErrorsExpected(
        "The finished callback of coroutine name threw an exception:",
        "The finished callback of coroutine name #2 threw an exception:"
    )]
    public void DifferentCallbacksOfACoroutineAreDifferentProblems() =>
        WithScheduler(scheduler =>
        {
            _ = CoroutineScheduler.StartCoroutine(
                Ends(),
                () => throw new InvalidOperationException("first"),
                debugHandle: "name"
            );
            _ = CoroutineScheduler.StartCoroutine(
                Ends(),
                () => throw new InvalidOperationException("second"),
                debugHandle: "name"
            );
            scheduler.Tick();

            Assert.Equal(
                [
                    "The finished callback of coroutine name failed:",
                    "The finished callback of coroutine name #2 failed:",
                ],
                FirstLines()
            );
        });

    [Fact]
    [WarningsExpected(
        $@"A delayed call of RepeatedFailureTests\.{nameof(LambdasOfTheSameMethodThatRunLaterAreDifferentProblems)} threw",
        $@"A delayed call of RepeatedFailureTests\.{nameof(LambdasOfTheSameMethodThatRunLaterAreDifferentProblems)} #2 threw"
    )]
    public void LambdasOfTheSameMethodThatRunLaterAreDifferentProblems() =>
        WithScheduler(scheduler =>
        {
            _ = CoroutineScheduler.RunAfter(
                1,
                () => throw new InvalidOperationException("first"),
                null,
                null,
                false
            );
            _ = CoroutineScheduler.RunAfter(
                1,
                () => throw new InvalidOperationException("second"),
                null,
                null,
                false
            );
            scheduler.Tick();
            scheduler.Tick();

            Assert.Equal(2, _registry.GetEvents().Count);
        });

    [Fact]
    [ErrorsExpected(
        "RepeatedFailureTests.ThrowExpected, which is called every",
        "The failed callback of RepeatedFailureTests.ThrowExpected threw an exception:",
        "The failed callback of RepeatedFailureTests.ThrowExpected #2 threw an exception:"
    )]
    public void FailedCallbacksOfTheSameRegularCallAreDifferentProblems() =>
        WithScheduler(scheduler =>
        {
            CoroutineScheduler.RunEvery(
                1,
                ThrowExpected,
                null,
                _ => throw new InvalidOperationException("first")
            );
            scheduler.Tick();
            // Replaces the failed callback.
            CoroutineScheduler.RunEvery(
                1,
                ThrowExpected,
                null,
                _ => throw new InvalidOperationException("second")
            );
            scheduler.Tick();

            Assert.Equal(3, _registry.GetEvents().Count);
        });

    [Fact]
    [ErrorsExpected(
        $"RepeatedFailureTests.{nameof(LambdasOfTheSameMethodThatRunRegularlyAreDifferentProblems)}, which is called every",
        $"RepeatedFailureTests.{nameof(LambdasOfTheSameMethodThatRunRegularlyAreDifferentProblems)} #2, which is called every"
    )]
    public void LambdasOfTheSameMethodThatRunRegularlyAreDifferentProblems() =>
        WithScheduler(scheduler =>
        {
            const string name =
                $"{nameof(RepeatedFailureTests)}.{nameof(LambdasOfTheSameMethodThatRunRegularlyAreDifferentProblems)}";
            CoroutineScheduler.RunEvery(
                1,
                () => throw new InvalidOperationException("first"),
                null,
                null
            );
            CoroutineScheduler.RunEvery(
                1,
                () => throw new InvalidOperationException("second"),
                null,
                null
            );
            scheduler.Tick();

            Assert.Equal(
                [$"A regular call of {name} failed:", $"A regular call of {name} #2 failed:"],
                FirstLines()
            );
        });

    private static CoroutineFailedEvent Failure(string name, params Assembly[] sources) =>
        new(name, CoroutinePart.Body, new InvalidOperationException("expected"), sources);

    [Fact]
    public void OnlyTheLatestCoroutineFailuresOfEachModAreKept()
    {
        _registry.Record(new SkippedPatchEvent("patch Target", [], [_testAssembly]));
        _registry.Record(Failure("other mod's", typeof(Harmony).Assembly));
        for (var i = 0; i < DiagnosticsRegistry.MaxCoroutineFailures; i++)
        {
            _registry.Record(Failure($"job {i}", _testAssembly));
        }
        // Makes the second one the one that failed the longest ago.
        _registry.Record(Failure("job 0", _testAssembly));

        _registry.Record(Failure("new", _testAssembly));

        var events = _registry.GetEvents();
        Assert.Equal(DiagnosticsRegistry.MaxCoroutineFailures + 2, events.Count);
        var texts = FirstLines();
        Assert.Contains("Coroutine job 0 failed (2 times, this is the latest):", texts);
        Assert.DoesNotContain("Coroutine job 1 failed:", texts);
        Assert.Contains("Coroutine job 2 failed:", texts);
        Assert.Contains("Coroutine new failed:", texts);
        Assert.Contains("Coroutine other mod's failed:", texts);
    }

    private bool _updatesFail = true;

    private Coroutine Updater(AnyBoxed<int> box)
    {
        yield return ResumeImmediately.Singleton;
        if (_updatesFail)
        {
            throw new InvalidOperationException("expected");
        }
        box.Value = 1;
    }

    private static void Update(MultiTickCachedValue<int> cached)
    {
        Coroutine Root()
        {
            yield return cached.ForceUpdate().ResumeWhenOtherCoroutineIsCompleted();
        }

        Root().RunImmediatelyToCompletion(out _);
    }

    [Fact]
    [WarningsExpected(UpdateLog)]
    public void FailedCacheUpdatesAreCountedAndRecoverOnceAnUpdateSucceeds()
    {
        MultiTickCachedValue<int> cached = new(42, Updater);

        Update(cached);
        Update(cached);

        // The coroutines of the update aren't recorded as well.
        var recorded = Assert.IsType<CacheUpdateFailedEvent>(Assert.Single(_registry.GetEvents()));
        Assert.Equal(2, recorded.Count);
        Assert.Equal(HealthStatus.Degraded, recorded.Status);
        Assert.Equal(_testAssembly, Assert.Single(recorded.Sources));
        Assert.Equal(
            "Updating the value from RepeatedFailureTests.Updater fails, its previous value is "
                + "kept (2 times, this is the latest):",
            FirstLines()[0]
        );

        _updatesFail = false;
        Update(cached);

        Assert.Same(recorded, Assert.Single(_registry.GetEvents()));
        Assert.Equal(HealthStatus.Healthy, recorded.Status);
        Assert.Equal(
            "Updating the value from RepeatedFailureTests.Updater failed, but no longer does "
                + "(2 times, this is the latest):",
            FirstLines()[0]
        );

        _updatesFail = true;
        Update(cached);

        recorded = Assert.IsType<CacheUpdateFailedEvent>(Assert.Single(_registry.GetEvents()));
        Assert.Equal(3, recorded.Count);
        Assert.Equal(HealthStatus.Degraded, recorded.Status);
    }

    private static Coroutine ThrowingUpdater(AnyBoxed<int> box) =>
        throw new InvalidOperationException("expected");

    [Fact]
    [WarningsExpected(UpdateLog)]
    public void AnUpdaterThatThrowsWhenCalledIsRecorded()
    {
        MultiTickCachedValue<int> cached = new(42, ThrowingUpdater);
        Update(cached);

        var recorded = Assert.IsType<CacheUpdateFailedEvent>(Assert.Single(_registry.GetEvents()));
        Assert.Equal(HealthStatus.Degraded, recorded.Status);
        // A cache that was garbage collected no longer counts as failing.
        GC.KeepAlive(cached);
    }

    [Fact]
    [WarningsExpected(
        $"Updating the value from RepeatedFailureTests.{nameof(CachesWithDifferentUpdatersInTheSameMethodAreDifferentProblems)} failed;",
        $"Updating the value from RepeatedFailureTests.{nameof(CachesWithDifferentUpdatersInTheSameMethodAreDifferentProblems)} #2 failed;",
        UpdateLog
    )]
    public void CachesWithDifferentUpdatersInTheSameMethodAreDifferentProblems()
    {
        const string name =
            $"{nameof(RepeatedFailureTests)}.{nameof(CachesWithDifferentUpdatersInTheSameMethodAreDifferentProblems)}";

        MultiTickCachedValue<int> first = new(1, _ => throw new InvalidOperationException("first"));
        MultiTickCachedValue<int> second = new(
            1,
            _ => throw new InvalidOperationException("second")
        );
        Update(first);
        Update(second);

        Assert.Equal(
            [
                $"Updating the value from {name} fails, its previous value is kept:",
                $"Updating the value from {name} #2 fails, its previous value is kept:",
            ],
            FirstLines()
        );
        // Caches that were garbage collected no longer count as failing.
        GC.KeepAlive(first);
        GC.KeepAlive(second);
    }

    [Fact]
    [WarningsExpected(UpdateLog)]
    public void CachesWithTheSameUpdaterRecoverOnceAllOfThemAreUpdated()
    {
        MultiTickCachedValue<int> first = new(42, Updater);
        MultiTickCachedValue<int> second = new(42, Updater);
        Update(first);
        Update(second);
        var recorded = Assert.Single(_registry.GetEvents());

        _updatesFail = false;
        Update(second);
        Assert.Equal(HealthStatus.Degraded, recorded.Status);

        Update(first);
        Assert.Equal(HealthStatus.Healthy, recorded.Status);
    }

    private sealed class FailingCache : IFailableCache
    {
        public bool IsFailed => true;
    }

    // Not inlined, so that nothing on the test's stack keeps the caches alive.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void RecordAndDropCaches(List<WeakReference> references, int count)
    {
        for (var i = 0; i < count; i++)
        {
            FailingCache cache = new();
            _registry.Record(
                new CacheUpdateFailedEvent(
                    cache,
                    "name",
                    new InvalidOperationException("expected"),
                    [_testAssembly]
                )
            );
            references.Add(new WeakReference(cache));
        }
    }

    // Many caches, since the garbage collector can keep a few alive for reasons of its own.
    [Fact]
    public void FailedCachesCanBeGarbageCollected()
    {
        List<WeakReference> references = [];
        RecordAndDropCaches(references, 100);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.True(references.Count(reference => reference.IsAlive) < 10);
        _ = Assert.Single(_registry.GetEvents());
    }
}
