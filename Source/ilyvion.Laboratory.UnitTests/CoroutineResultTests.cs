// CoroutineResultTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class CoroutineResultTests : CoroutineTestBase
{
    private const string CoroutineFailedLog = "MoveNext caused exception on coroutine";

    private static Coroutine Gives<T>(AnyBoxed<T> result, T value, Exception? failure = null)
    {
        result.Value = value;
        yield return ResumeImmediately.Singleton;
        if (failure != null)
        {
            throw failure;
        }
    }

    private static Coroutine GivesNothing()
    {
        yield return ResumeImmediately.Singleton;
    }

    private static void TickUntilCompleted(CoroutineScheduler scheduler, CoroutineHandle handle)
    {
        for (var i = 0; i < 100 && !handle.IsCompleted; i++)
        {
            scheduler.Tick();
        }
        Assert.True(handle.IsCompleted);
    }

    private static void AssertHasNoResult(CoroutineHandle<int> handle)
    {
        Assert.False(handle.HasResult);
        Assert.False(handle.TryGetResult(out var result));
        Assert.Equal(0, result);
    }

    [Fact]
    public void ResultIsOnlyAvailableOnceTheCoroutineHasFinished() =>
        WithScheduler(scheduler =>
        {
            var handle = CoroutineScheduler.StartCoroutine<int>(result => Gives(result, 5));
            _ = Assert.Throws<InvalidOperationException>(() => handle.Result);

            // The coroutine has set the value by now, but could still change it.
            scheduler.Tick();
            Assert.True(handle.IsStarted);
            _ = Assert.Throws<InvalidOperationException>(() => handle.Result);
            AssertHasNoResult(handle);

            TickUntilCompleted(scheduler, handle);
            Assert.True(handle.HasResult);
            Assert.Equal(5, handle.Result);
            Assert.True(handle.TryGetResult(out var result));
            Assert.Equal(5, result);
        });

    [Fact]
    public void ResultIsAvailableInTheFinishedCallback() =>
        WithScheduler(scheduler =>
        {
            CoroutineHandle<int>? handle = null;
            var resultInCallback = 0;
            handle = CoroutineScheduler.StartCoroutine<int>(
                result => Gives(result, 5),
                () => resultInCallback = handle!.Result
            );

            TickUntilCompleted(scheduler, handle);

            Assert.Equal(5, resultInCallback);
        });

    [Fact]
    public void ResultIsTheDefaultValueWhenTheCoroutineSetsNone() =>
        WithScheduler(scheduler =>
        {
            var number = CoroutineScheduler.StartCoroutine<int>(_ => GivesNothing());
            var text = CoroutineScheduler.StartCoroutine<string>(_ => GivesNothing());

            TickUntilCompleted(scheduler, number);
            TickUntilCompleted(scheduler, text);

            Assert.Equal(0, number.Result);
            Assert.Null(text.Result);
            Assert.True(text.HasResult);
            Assert.True(text.TryGetResult(out _));
        });

    [Fact]
    [WarningsExpected(CoroutineFailedLog)]
    public void ResultOfAFailedCoroutineThrowsItsException() =>
        WithScheduler(scheduler =>
        {
            InvalidOperationException failure = new("expected");
            CoroutineHandle<int>? handle = null;
            Exception? exceptionInCallback = null;
            handle = CoroutineScheduler.StartCoroutine<int>(
                result => Gives(result, 5, failure),
                () => exceptionInCallback = Record.Exception(() => handle!.Result)
            );

            TickUntilCompleted(scheduler, handle);

            Assert.Same(failure, Record.Exception(() => handle.Result));
            Assert.Same(failure, exceptionInCallback);
            AssertHasNoResult(handle);
        });

    [Fact]
    public void ResultOfACancelledCoroutineThrows() =>
        WithScheduler(scheduler =>
        {
            var handle = CoroutineScheduler.StartCoroutine<int>(result => Gives(result, 5));
            scheduler.Tick();
            handle.Cancel();

            _ = Assert.Throws<OperationCanceledException>(() => handle.Result);
            AssertHasNoResult(handle);
        });

    [Fact]
    public void ResultStaysAvailableWhenAFinishedCoroutineIsCancelled() =>
        WithScheduler(scheduler =>
        {
            var handle = CoroutineScheduler.StartCoroutine<int>(result => Gives(result, 5));
            TickUntilCompleted(scheduler, handle);

            handle.Cancel();

            Assert.Equal(5, handle.Result);
        });

    [Fact]
    public void ACoroutineCanUseTheResultsOfTheOnesItWaitsFor()
    {
        var sum = 0;

        Coroutine Root()
        {
            var first = CoroutineScheduler.StartCoroutine<int>(result => Gives(result, 2));
            var second = CoroutineScheduler.StartCoroutine<int>(result => Gives(result, 3));
            yield return new ResumeWhenAll(first, second);
            sum = first.Result + second.Result;

            var third = CoroutineScheduler.StartCoroutine<int>(result => Gives(result, 4));
            yield return third.ResumeWhenOtherCoroutineSucceeds();
            sum += third.Result;
        }

        Root().RunImmediatelyToCompletion(out var exceptions);

        Assert.Null(exceptions);
        Assert.Equal(9, sum);
    }

    [Fact]
    public void CancellingACoroutineCancelsTheOnesWithResultsItStarted() =>
        WithScheduler(scheduler =>
        {
            CoroutineHandle<int>? child = null;

            Coroutine Parent()
            {
                child = CoroutineScheduler.StartCoroutine<int>(result => Gives(result, 5));
                yield return child.ResumeWhenOtherCoroutineSucceeds();
            }

            var parent = CoroutineScheduler.StartCoroutine(Parent());
            scheduler.Tick();
            parent.Cancel();

            Assert.True(child is { IsCancelled: true });
        });

    [Fact]
    public void TheDefaultNameIsThatOfTheCoroutineMethod() =>
        WithScheduler(_ =>
        {
            var handle = CoroutineScheduler.StartCoroutine<int>(result => Gives(result, 5));

            Assert.StartsWith(
                $"{nameof(CoroutineResultTests)}.{nameof(Gives)}<Int32>(",
                handle.DebugHandle,
                StringComparison.Ordinal
            );
        });

    [Fact]
    public void FunctionsThatMakeNoCoroutineAreRejected()
    {
        _ = Assert.Throws<ArgumentNullException>(
            "coroutine",
            () =>
                CoroutineScheduler.StartCoroutine(
                    (Func<AnyBoxed<int>, IEnumerable<IResumeCondition>>)null!
                )
        );
        _ = Assert.Throws<ArgumentException>(
            "coroutine",
            () => CoroutineScheduler.StartCoroutine<int>(_ => null!)
        );
    }
}
