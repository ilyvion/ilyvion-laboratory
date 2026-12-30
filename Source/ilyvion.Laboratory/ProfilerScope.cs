// ProfilerScope.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

#if v1_7_OR_GREATER
using Waylith.Profiling;
#endif

namespace ilyvion.Laboratory;

/// <summary>
/// Measures how long the code takes that runs until it is disposed. Get one from
/// <see cref="IlyvionMod.Profile"/>, in a <see langword="using"/> statement or declaration. The
/// default value measures nothing.
/// </summary>
[SinceVersion(0, 39, 0)]
public readonly ref struct ProfilerScope
{
    // Before 1.7, returning a struct of more than 16 bytes takes most of the time of a scope that
    // measures nothing, so these are the only fields there.
    private readonly ProfilerMeter.LabelTotal? _total;
    private readonly long _startTimestamp;

    internal ProfilerScope(ProfilerMeter.LabelTotal total, long startTimestamp)
    {
        _total = total;
        _startTimestamp = startTimestamp;
    }

#if v1_7_OR_GREATER
    private readonly bool _isInFrameProfiler;

    /// <summary>
    /// Makes <paramref name="scope"/> also end the scope that was begun in the game's frame profiler
    /// before it, if there is one.
    /// </summary>
    internal ProfilerScope(ProfilerScope scope, bool isInFrameProfiler)
    {
        this = scope;
        _isInFrameProfiler = isInFrameProfiler;
    }
#endif

    /// <summary>Ends the measuring. Call it only once, on the thread that the scope is from.</summary>
    [SinceVersion(0, 39, 0)]
    public void Dispose()
    {
        _total?.Meter.End(_total, _startTimestamp);
#if v1_7_OR_GREATER
        if (_isInFrameProfiler)
        {
            LeaveFrameProfiler();
        }
#endif
    }

#if v1_7_OR_GREATER
    // Not inlined, so that Dispose doesn't load the game's assemblies, which are missing in CI.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void LeaveFrameProfiler() => FrameProfiler.LeaveScope();
#endif
}
