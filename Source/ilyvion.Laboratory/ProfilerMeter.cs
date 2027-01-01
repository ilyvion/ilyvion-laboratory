// ProfilerMeter.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Collections.Concurrent;
using System.Diagnostics;

namespace ilyvion.Laboratory;

/// <summary>The scopes with one label.</summary>
/// <param name="Owner">The assembly of the mod that the scopes belong to.</param>
/// <param name="Label">The label of the scopes.</param>
internal readonly record struct ProfiledLabel(Assembly Owner, string Label);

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
/// it is created on, and only keeps the labels of scopes on other threads.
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

        // The value of Frames when the outermost open scope began.
        private int _openedInFrame;

        internal long Time { get; private set; }

        internal long LongestTime { get; private set; }

        internal int Calls { get; private set; }

        internal void Begin(int frame)
        {
            if (_openScopes++ == 0)
            {
                _openedInFrame = frame;
            }
        }

        /// <summary>
        /// Whether a scope has been open for more than one frame, so that it can't be one around the
        /// code that asks. A scope can't be kept from one frame to the next, so it will never end.
        /// </summary>
        internal bool HasUndisposedScope(int frame) =>
            _openScopes > 0 && frame - _openedInFrame > 1;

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

    // Used as a set. The only field that other threads may use.
    private readonly ConcurrentDictionary<ProfiledLabel, bool> _otherThreadLabels = new();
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
            var key = new ProfiledLabel(owner, label);
            // Checked first, since adding takes a lock even if the label is already there.
            if (!_otherThreadLabels.ContainsKey(key))
            {
                _ = _otherThreadLabels.TryAdd(key, true);
            }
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
        ownerTotal.Begin(Frames);
        total.Begin(Frames);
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

    /// <summary>The labels of scopes that began on other threads, which aren't measured.</summary>
    internal List<ProfiledLabel> GetOtherThreadLabels() => [.. _otherThreadLabels.Keys];

    /// <summary>
    /// The labels with a scope that was never disposed. Their times no longer change, and neither
    /// does the total of their assembly.
    /// </summary>
    internal List<ProfiledLabel> GetUndisposedLabels() =>
        [
            .. _owners.SelectMany(owner =>
                owner
                    .Value.Labels.Where(label => label.Value.HasUndisposedScope(Frames))
                    .Select(label => new ProfiledLabel(owner.Key, label.Key))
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
