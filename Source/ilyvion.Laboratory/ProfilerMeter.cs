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
        internal long Time { get; private set; }

        /// <summary>
        /// Counts a scope that took <paramref name="time"/>. That includes the time of the scopes
        /// inside it, which have been added since <paramref name="timeAtStart"/>, the value of
        /// <see cref="Time"/> when it began.
        /// </summary>
        internal void End(long timeAtStart, long time) => Time = Math.Max(Time, timeAtStart + time);
    }

    private sealed class OwnerTotal : Total
    {
        internal readonly Dictionary<string, LabelTotal> Labels = [];
    }

    internal sealed class LabelTotal(ProfilerMeter meter, Total owner) : Total
    {
        internal readonly ProfilerMeter Meter = meter;
        internal readonly Total Owner = owner;

        internal long LongestTime { get; private set; }

        internal int Calls { get; private set; }

        /// <summary>Whether a scope was given up because it was never disposed.</summary>
        internal bool HasUndisposedScope { get; set; }

        internal void CountCall(long time)
        {
            Calls++;
            LongestTime = Math.Max(LongestTime, time);
        }
    }

    /// <summary>A scope that hasn't ended.</summary>
    private struct OpenScope
    {
        internal LabelTotal Total;
        internal long StartTimestamp;
        internal long LabelTimeAtStart;
        internal long OwnerTimeAtStart;
        internal int Frame;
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

    // In the order in which they began.
    private OpenScope[] _openScopes = new OpenScope[16];
    private int _openScopeCount;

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
        GiveUpUndisposedScopes();
    }

    // A scope from before the last frame can't be one around the code that adds this frame, and
    // can't be kept from one frame to the next either, so it will never end.
    private void GiveUpUndisposedScopes()
    {
        var count = 0;
        while (count < _openScopeCount && Frames - _openScopes[count].Frame > 1)
        {
            _openScopes[count].Total.HasUndisposedScope = true;
            count++;
        }
        if (count > 0)
        {
            RemoveOpenScopes(0, count);
        }
    }

    private void RemoveOpenScopes(int index, int count)
    {
        _openScopeCount -= count;
        Array.Copy(_openScopes, index + count, _openScopes, index, _openScopeCount - index);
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
        if (_openScopeCount == _openScopes.Length)
        {
            Array.Resize(ref _openScopes, _openScopeCount * 2);
        }
        ref var scope = ref _openScopes[_openScopeCount++];
        scope.Total = total;
        scope.StartTimestamp = start;
        scope.LabelTimeAtStart = total.Time;
        scope.OwnerTimeAtStart = ownerTotal.Time;
        scope.Frame = Frames;
        return new ProfilerScope(total, start);
    }

    internal void End(LabelTotal total, long startTimestamp)
    {
        var time = getTimestamp() - startTimestamp;
        // The last one, unless scopes inside it weren't disposed, or not before it.
        for (var i = _openScopeCount - 1; i >= 0; i--)
        {
            ref var scope = ref _openScopes[i];
            if (scope.StartTimestamp != startTimestamp || scope.Total != total)
            {
                continue;
            }
            total.CountCall(time);
            total.End(scope.LabelTimeAtStart, time);
            total.Owner.End(scope.OwnerTimeAtStart, time);
            if (i == _openScopeCount - 1)
            {
                _openScopeCount = i;
            }
            else
            {
                RemoveOpenScopes(i, 1);
            }
            return;
        }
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
    /// The labels with a scope that was never disposed. No total includes the time of such a scope.
    /// </summary>
    internal List<ProfiledLabel> GetUndisposedLabels() =>
        [
            .. _owners.SelectMany(owner =>
                owner
                    .Value.Labels.Where(label => label.Value.HasUndisposedScope)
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
