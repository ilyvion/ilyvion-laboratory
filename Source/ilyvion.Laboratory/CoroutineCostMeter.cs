// CoroutineCostMeter.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;

namespace ilyvion.Laboratory.Coroutines;

/// <summary>
/// Measures how long the coroutines of one <see cref="CoroutineScheduler"/> run, from when it is
/// created. The time a coroutine takes includes its callbacks and the coroutines that it runs
/// immediately to completion, but not the checking of its resume condition.
/// </summary>
/// <param name="getTimestamp">
/// Gives the current time, in the unit of <see cref="Stopwatch.GetTimestamp"/>.
/// </param>
internal sealed class CoroutineCostMeter(Func<long> getTimestamp)
{
    private sealed class Cost
    {
        internal long Time;
        internal int Runs;
    }

    // Doesn't keep the handles of ended coroutines alive.
    private readonly WeakTable<CoroutineHandle, Cost> _costs = [];
    private readonly Dictionary<Assembly, long> _timeByOwner = [];

    /// <summary>
    /// How many ticks have been measured. The times that coroutines are run while the game is paused
    /// count as ticks too.
    /// </summary>
    internal int Ticks { get; private set; }

    /// <summary>
    /// The assemblies whose coroutines have run since the measuring started, including the ones whose
    /// coroutines have all ended.
    /// </summary>
    internal IReadOnlyCollection<Assembly> Owners => _timeByOwner.Keys;

    internal long GetTimestamp() => getTimestamp();

    internal void AddTick() => Ticks++;

    /// <summary>Adds a run of a coroutine that began at <paramref name="startTimestamp"/>.</summary>
    internal void AddRun(CoroutineHandle handle, long startTimestamp)
    {
        var time = getTimestamp() - startTimestamp;
        var cost = _costs.GetValue(handle, _ => new Cost());
        cost.Time += time;
        cost.Runs++;
        _ = _timeByOwner.TryGetValue(handle.OwnerAssembly, out var ownerTime);
        _timeByOwner[handle.OwnerAssembly] = ownerTime + time;
    }

    /// <summary>
    /// The average time a run of the coroutine took, in milliseconds, or <see langword="null"/> if
    /// it hasn't run since the measuring started.
    /// </summary>
    internal double? GetAverageMilliseconds(CoroutineHandle handle) =>
        _costs.TryGetValue(handle, out var cost) ? ToMilliseconds(cost.Time) / cost.Runs : null;

    /// <summary>
    /// The average time that all coroutines of <paramref name="owner"/> together took in a tick, in
    /// milliseconds, including the ones that have ended.
    /// </summary>
    internal double GetMillisecondsPerTick(Assembly owner) =>
        Ticks > 0 && _timeByOwner.TryGetValue(owner, out var time)
            ? ToMilliseconds(time) / Ticks
            : 0d;

    private static double ToMilliseconds(long time) => time * 1000d / Stopwatch.Frequency;
}
