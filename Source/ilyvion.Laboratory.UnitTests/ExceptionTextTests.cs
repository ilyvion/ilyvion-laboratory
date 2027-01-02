// ExceptionTextTests.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class ExceptionTextTests : IDisposable
{
    private const string Frames = "at Radar.Draw ()\nat Radar.Update ()";
    private const string InnerFrames = "at Radar.Scan ()";

    public ExceptionTextTests()
    {
        HarmonyTraceException.ForgetTraces();
    }

    public void Dispose() => HarmonyTraceException.ForgetTraces();

    private static HarmonyTraceException Failure(Exception? inner = null) =>
        new("failed", Frames, inner);

    private static int CountOf(string part, string text) =>
        text.Split([part], StringSplitOptions.None).Length - 1;

    [Fact]
    public void OtherTextsStayAsTheyAre()
    {
        var exception = new InvalidOperationException("expected");

        Assert.Equal(exception.ToString(), ExceptionText.Of(exception));
        Assert.Equal(exception.ToString(), ExceptionText.ForLog(exception));
    }

    [Fact]
    public void TheTextIsAlwaysCompleteOutsideOfTheLog()
    {
        var first = ExceptionText.Of(Failure());

        Assert.Contains(Frames, first, StringComparison.Ordinal);
        Assert.Equal(first, ExceptionText.Of(Failure()));
    }

    [Fact]
    public void TheLogGetsAStackTraceOnceAlsoWhenItWasAskedForBefore()
    {
        _ = ExceptionText.Of(Failure());

        Assert.Contains(Frames, ExceptionText.ForLog(Failure()), StringComparison.Ordinal);

        var later = ExceptionText.ForLog(Failure());
        Assert.DoesNotContain(Frames, later, StringComparison.Ordinal);
        Assert.Contains(HarmonyTraceException.ReferenceTo(Frames), later, StringComparison.Ordinal);
    }

    [Fact]
    public void AStackTraceThatTheLogGotFirstIsNotRepeatedThere()
    {
        Assert.Contains(Frames, ExceptionText.ForLog(Failure()), StringComparison.Ordinal);

        Assert.Contains(Frames, ExceptionText.Of(Failure()), StringComparison.Ordinal);
        Assert.DoesNotContain(Frames, ExceptionText.ForLog(Failure()), StringComparison.Ordinal);
    }

    [Fact]
    public void InnerExceptionsKeepTheirOwnStackTraces()
    {
        static HarmonyTraceException Nested()
        {
            return Failure(new HarmonyTraceException("inner", InnerFrames));
        }

        var first = ExceptionText.Of(Nested());

        Assert.Equal(1, CountOf(Frames, first));
        Assert.Equal(1, CountOf(InnerFrames, first));
        Assert.Equal(first, ExceptionText.Of(Nested()));
        Assert.Equal(first, ExceptionText.ForLog(Nested()));
    }

    [Fact]
    public void AStackTraceThatSomethingElseGotIsWrittenAsTheRuntimeDoes()
    {
        _ = Failure().ToString();
        HarmonyTraceException? thrown = null;
        try
        {
            ThrowFailure();
        }
        catch (HarmonyTraceException e)
        {
            thrown = e;
        }

        Assert.Contains(nameof(ThrowFailure), ExceptionText.Of(thrown!), StringComparison.Ordinal);
        Assert.DoesNotContain(
            nameof(ThrowFailure),
            ExceptionText.ForLog(thrown!),
            StringComparison.Ordinal
        );
    }

    [System.Runtime.CompilerServices.MethodImpl(
        System.Runtime.CompilerServices.MethodImplOptions.NoInlining
    )]
    private static void ThrowFailure() => throw Failure();
}
