// DoOnDispose.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

#pragma warning disable CA1815
[SinceVersion(0, 10, 0)]
[method: SinceVersion(0, 10, 0)]
public struct DoOnDispose(Action action) : IDisposable
#pragma warning restore CA1815
{
    [SinceVersion(0, 10, 0)]
    public readonly void Dispose() => action();
}
