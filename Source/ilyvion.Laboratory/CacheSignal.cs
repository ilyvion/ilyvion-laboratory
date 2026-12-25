// CacheSignal.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Makes every <see cref="CachedValue{T}"/> that has it as its
/// <see cref="CachedValue{T}.InvalidatedBy"/> stale when it is raised, so that the code that makes a
/// change doesn't have to know which values depend on it.
/// </summary>
/// <remarks>
/// A signal holds no references to the values that follow it, so there is nothing to unsubscribe.
/// </remarks>
[SinceVersion(0, 35, 0)]
[method: SinceVersion(0, 35, 0)]
public sealed class CacheSignal()
{
    // Values compare this with the count at their last update.
    internal int RaiseCount { get; private set; }

    /// <summary>
    /// Makes the values that follow this signal stale. Those with an updater are updated the next
    /// time they are read, however many times the signal was raised before that.
    /// </summary>
    [SinceVersion(0, 35, 0)]
#pragma warning disable CA1030 // An event would hold references to the values that follow it
    public void Raise() => RaiseCount = unchecked(RaiseCount + 1);
#pragma warning restore CA1030
}
