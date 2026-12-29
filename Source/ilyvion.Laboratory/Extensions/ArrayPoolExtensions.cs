// ArrayPoolExtensions.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

using System.Buffers;

namespace ilyvion.Laboratory.Extensions;

[SinceVersion(0, 5, 0)]
public static class ArrayPoolExtensions
{
    [SinceVersion(0, 5, 0)]
    public static SelfReturningRent<T> RentWithSelfReturn<T>(
        this ArrayPool<T> arrayPool,
        int minimumLength
    ) => new(arrayPool, minimumLength);
}

[SinceVersion(0, 5, 0)]
[method: SinceVersion(0, 5, 0)]
public readonly struct SelfReturningRent<T>(ArrayPool<T> arrayPool, int minimumLength)
    : IDisposable,
        IEquatable<SelfReturningRent<T>>
{
    // Holding the rented array behind a shared reference-type box (rather than
    // directly in a struct field) means every copy of this struct sees the same
    // disposal state, so returning the array through one copy correctly prevents
    // any other copy from also returning it. The box is also the rent's identity
    // for equality, since it stays the same when the rent is disposed.
    private sealed class Box(T[] arr)
    {
        public T[]? Arr = arr;
    }

    private readonly ArrayPool<T> arrayPool = arrayPool;

    // Null in a default rent.
    private readonly Box? box = new(arrayPool.Rent(minimumLength));

#pragma warning disable CA1819
    [SinceVersion(0, 5, 0)]
    public readonly T[] Arr => box!.Arr!;
#pragma warning restore CA1819

    [SinceVersion(0, 5, 0)]
    public readonly T this[int index]
    {
        get => box!.Arr![index];
        set => box!.Arr![index] = value;
    }

    [SinceVersion(0, 5, 0)]
    public readonly void Dispose()
    {
        if (box?.Arr is not { } arr)
        {
            return;
        }
        box.Arr = null;
        arrayPool.Return(arr);
    }

    public override readonly bool Equals(object? obj) =>
        obj is SelfReturningRent<T> safeRent && Equals(safeRent);

    public override readonly int GetHashCode() => box?.GetHashCode() ?? 0;

    [SinceVersion(0, 5, 0)]
    public static bool operator ==(SelfReturningRent<T> left, SelfReturningRent<T> right)
    {
        return left.Equals(right);
    }

    [SinceVersion(0, 5, 0)]
    public static bool operator !=(SelfReturningRent<T> left, SelfReturningRent<T> right)
    {
        return !(left == right);
    }

    [SinceVersion(0, 5, 0)]
    public readonly bool Equals(SelfReturningRent<T> other) => ReferenceEquals(box, other.box);
}
