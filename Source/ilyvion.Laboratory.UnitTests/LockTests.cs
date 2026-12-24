// LockTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class LockTests
{
    private static bool IsFreeOnAnotherThread(Lock @lock)
    {
        var free = false;
        var thread = new Thread(() =>
        {
            free = @lock.TryEnter();
            if (free)
            {
                @lock.Exit();
            }
        });
        thread.Start();
        thread.Join();
        return free;
    }

    [Fact]
    public static void ALockStatementHoldsTheLock()
    {
        var @lock = new Lock();

        lock (@lock)
        {
            Assert.True(@lock.IsHeldByCurrentThread);
            Assert.False(IsFreeOnAnotherThread(@lock));
        }

        Assert.False(@lock.IsHeldByCurrentThread);
        Assert.True(IsFreeOnAnotherThread(@lock));
    }

    [Fact]
    public static void EnterAndExitTakeAndReleaseTheLock()
    {
        var @lock = new Lock();

        @lock.Enter();
        Assert.True(@lock.IsHeldByCurrentThread);
        Assert.False(IsFreeOnAnotherThread(@lock));
        @lock.Exit();

        Assert.False(@lock.IsHeldByCurrentThread);
        Assert.True(IsFreeOnAnotherThread(@lock));
    }

    [Fact]
    public static void TryEnterTakesAFreeLock()
    {
        var @lock = new Lock();

        Assert.True(@lock.TryEnter());
        Assert.True(@lock.IsHeldByCurrentThread);
        @lock.Exit();

        Assert.True(@lock.TryEnter(0));
        @lock.Exit();

        Assert.True(@lock.TryEnter(TimeSpan.Zero));
        @lock.Exit();
    }

    [Fact]
    public static void AScopeReleasesTheLockWhenDisposed()
    {
        var @lock = new Lock();

        using (@lock.EnterScope())
        {
            Assert.True(@lock.IsHeldByCurrentThread);
            Assert.False(IsFreeOnAnotherThread(@lock));
        }

        Assert.False(@lock.IsHeldByCurrentThread);
        Assert.True(IsFreeOnAnotherThread(@lock));
    }
}
