// ProfilerScope.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Measures how long the code takes that runs until it is disposed. Get one from
/// <see cref="IlyvionMod.Profile"/>, in a <see langword="using"/> statement or declaration. The
/// default value measures nothing.
/// </summary>
[SinceVersion(0, 39, 0)]
public readonly ref struct ProfilerScope
{
    private readonly ProfilerMeter? _meter;
    private readonly ProfilerMeter.LabelTotal? _total;
    private readonly long _startTimestamp;

    internal ProfilerScope(ProfilerMeter meter, ProfilerMeter.LabelTotal total, long startTimestamp)
    {
        _meter = meter;
        _total = total;
        _startTimestamp = startTimestamp;
    }

    /// <summary>Ends the measuring. Call it only once, on the thread that the scope is from.</summary>
    [SinceVersion(0, 39, 0)]
    public void Dispose()
    {
        if (_total != null)
        {
            _meter?.End(_total, _startTimestamp);
        }
    }
}
