// DoOnDisposeTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class DoOnDisposeTests
{
    [Fact]
    public static void RunsTheActionWhenTheScopeEnds()
    {
        var calls = 0;

        using (new DoOnDispose(() => calls++))
        {
            Assert.Equal(0, calls);
        }

        Assert.Equal(1, calls);
    }

    [Fact]
    public static void RunsTheActionWhenTheScopeThrows()
    {
        var calls = 0;

        _ = Assert.Throws<InvalidOperationException>(
            (Action)(
                () =>
                {
                    using var _ = new DoOnDispose(() => calls++);
                    throw new InvalidOperationException();
                }
            )
        );

        Assert.Equal(1, calls);
    }
}
