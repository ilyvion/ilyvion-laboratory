// ProfilerMeter.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Diagnostics;

namespace ilyvion.Laboratory;

/// <summary>How long the scopes with one label have taken.</summary>
/// <param name="Owner">The assembly of the mod that the scopes belong to.</param>
/// <param name="Label">The label of the scopes.</param>
/// <param name="Calls">How many scopes have ended.</param>
/// <param name="MillisecondsPerCall">The average time of a scope.</param>
/// <param name="MillisecondsPerFrame">The average time of all of the scopes in a frame.</param>
/// <param name="LongestMilliseconds">The time of the scope that took the longest.</param>
internal sealed record ProfiledCode(
    Assembly Owner,
    string Label,
    int Calls,
    double MillisecondsPerCall,
    double MillisecondsPerFrame,
    double LongestMilliseconds
);

/// <summary>
/// Measures how long the code in each <see cref="ProfilerScope"/> takes, from when it is created.
/// Scopes of the same assembly with the same label are counted together. It only measures the thread
/// it is created on, and ignores scopes on other threads.
/// </summary>
/// <remarks>
/// The time of a scope includes the scopes inside it. Time is counted once in each total, however
/// many of the total's scopes are open: a label that is measured inside itself, such as in a
/// recursive method, only counts the outermost scope's time, and so does the total of an assembly.
/// </remarks>
/// <param name="getTimestamp">
/// Gives the current time, in the unit of <see cref="Stopwatch.GetTimestamp"/>.
/// </param>
internal sealed class ProfilerMeter(Func<long> getTimestamp)
{
    /// <summary>
    /// How long the meter measures after the last <see cref="AddFrame"/>, in seconds.
    /// </summary>
    internal const int Timeout = 10;

    internal class Total
    {
        private int _openScopes;

        internal long Time { get; private set; }

        internal long LongestTime { get; private set; }

        internal int Calls { get; private set; }

        internal void Begin() => _openScopes++;

        internal void End(long time)
        {
            Calls++;
            if (--_openScopes == 0)
            {
                Time += time;
                LongestTime = Math.Max(LongestTime, time);
            }
        }
    }

    private sealed class OwnerTotal : Total
    {
        internal readonly Dictionary<string, LabelTotal> Labels = [];
    }

    internal sealed class LabelTotal(ProfilerMeter meter, Total owner) : Total
    {
        internal readonly ProfilerMeter Meter = meter;
        internal readonly Total Owner = owner;
    }

    /// <summary>
    /// The meter that scopes report to, or <see langword="null"/> while nothing is measured, which
    /// has to stay cheap to check.
    /// </summary>
    internal static ProfilerMeter? Current { get; private set; }

    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private readonly Dictionary<Assembly, OwnerTotal> _owners = [];
    private long _lastFrame;

    /// <summary>How many frames have been measured.</summary>
    internal int Frames { get; private set; }

    /// <summary>
    /// The assemblies whose code has been measured.
    /// </summary>
    internal IReadOnlyCollection<Assembly> Owners => _owners.Keys;

    /// <summary>
    /// Makes this the <see cref="Current"/> meter, and counts a frame. It has to be called in every
    /// frame for as long as the times are wanted: a window isn't told when the game throws it away
    /// on leaving a save.
    /// </summary>
    internal void AddFrame()
    {
        Frames++;
        _lastFrame = getTimestamp();
        Current = this;
    }

    /// <summary>Stops the measuring, unless another meter has taken over.</summary>
    internal void Stop()
    {
        if (Current == this)
        {
            Current = null;
        }
    }

    /// <summary>Starts to measure a scope, which has to be disposed on the same thread.</summary>
    internal ProfilerScope Begin(Assembly owner, string label)
    {
        if (Environment.CurrentManagedThreadId != _threadId)
        {
            return default;
        }
        if (!_owners.TryGetValue(owner, out var ownerTotal))
        {
            _owners[owner] = ownerTotal = new OwnerTotal();
        }
        if (!ownerTotal.Labels.TryGetValue(label, out var total))
        {
            ownerTotal.Labels[label] = total = new LabelTotal(this, ownerTotal);
        }
        // After the lookups, so that they aren't measured. It is read only once, since reading it
        // takes a large part of a scope's cost.
        var start = getTimestamp();
        if (start - _lastFrame > Timeout * Stopwatch.Frequency)
        {
            Stop();
            return default;
        }
        ownerTotal.Begin();
        total.Begin();
        return new ProfilerScope(total, start);
    }

    internal void End(LabelTotal total, long startTimestamp)
    {
        var time = getTimestamp() - startTimestamp;
        total.End(time);
        total.Owner.End(time);
    }

    /// <summary>The times so far, for each label that has a scope which has ended.</summary>
    internal List<ProfiledCode> GetTimes() =>
        [
            .. _owners.SelectMany(owner =>
                owner
                    .Value.Labels.Where(label => label.Value.Calls > 0)
                    .Select(label => new ProfiledCode(
                        owner.Key,
                        label.Key,
                        label.Value.Calls,
                        ToMilliseconds(label.Value.Time) / label.Value.Calls,
                        PerFrame(label.Value),
                        ToMilliseconds(label.Value.LongestTime)
                    ))
            ),
        ];

    /// <summary>
    /// The average time that all scopes of <paramref name="owner"/> together took in a frame, in
    /// milliseconds.
    /// </summary>
    internal double GetMillisecondsPerFrame(Assembly owner) =>
        _owners.TryGetValue(owner, out var total) ? PerFrame(total) : 0d;

    private double PerFrame(Total total) => Frames > 0 ? ToMilliseconds(total.Time) / Frames : 0d;

    private static double ToMilliseconds(long time) => time * 1000d / Stopwatch.Frequency;
}
