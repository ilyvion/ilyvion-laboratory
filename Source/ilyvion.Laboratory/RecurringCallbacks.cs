// RecurringCallbacks.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics.CodeAnalysis;

namespace ilyvion.Laboratory.Coroutines;

/// <summary>
/// The callbacks of one game that are called again and again, each at its own interval. There is one
/// coroutine for each interval that a mod uses, which divides its callbacks evenly over the ticks of
/// the interval. Uses no game types, so that it can be tested without the game.
/// </summary>
internal sealed class RecurringCallbacks
{
    /// <summary>
    /// How many times in a row a callback can throw an exception before it is no longer called.
    /// </summary>
    internal const int MaxFailuresInARow = 3;

    private readonly Dictionary<(Assembly Owner, int Interval), Group> _groups = [];

    /// <summary>
    /// Calls <paramref name="callback"/> every <paramref name="interval"/> ticks, until
    /// <paramref name="isOwnerGone"/> returns <see langword="true"/>. A callback that is already
    /// being called gets the new interval and owner.
    /// </summary>
    internal void Add(int interval, Action callback, Func<bool>? isOwnerGone)
    {
        var owner = CoroutineScheduler.GetOwner(callback);
        foreach (var group in _groups.Values)
        {
            if (group.TryGetRunning(callback, out var existing))
            {
                if (group.Interval == interval)
                {
                    existing.IsOwnerGone = isOwnerGone;
                    return;
                }
                group.Stop(existing);
                break;
            }
        }

        // A group's coroutine ends when the group is empty, when the player cancels it, and when the
        // game is being left.
        if (!_groups.TryGetValue((owner, interval), out var target) || target.HasEnded)
        {
            target = _groups[(owner, interval)] = new(owner, interval);
            target.Start();
        }
        target.Add(callback, isOwnerGone);
    }

    /// <summary>Stops calling <paramref name="callback"/>.</summary>
    /// <returns>whether it was being called</returns>
    internal bool Remove(Action callback)
    {
        foreach (var group in _groups.Values)
        {
            if (group.TryGetRunning(callback, out var entry))
            {
                group.Stop(entry);
                return true;
            }
        }
        return false;
    }

    private sealed class Entry(Action callback, Func<bool>? isOwnerGone, int slot)
    {
        internal Action Callback { get; } = callback;
        internal Func<bool>? IsOwnerGone { get; set; } = isOwnerGone;
        internal int Slot { get; } = slot;
        internal bool IsStopped { get; set; }
        internal int FailuresInARow { get; set; }
    }

    private sealed class Group(Assembly owner, int interval)
    {
        private readonly Dictionary<Action, Entry> _entries = [];

        // The callbacks for each tick of the interval. A callback keeps its slot, so the time between
        // two calls doesn't change when others are added or removed.
        private readonly List<Entry>?[] _slots = new List<Entry>?[interval];
        private int _nextSlot;
        private List<Entry>? _runningSlot;
        private CoroutineHandle? _handle;

        internal int Interval => interval;

        internal bool HasEnded => _handle is { IsCompleted: true };

        internal void Start() =>
            _handle = CoroutineScheduler.StartCoroutineInGame(
                Run(),
                $"Every {interval} ticks",
                owner
            );

        internal bool TryGetRunning(Action callback, [NotNullWhen(true)] out Entry? entry)
        {
            entry = null;
            return !HasEnded && _entries.TryGetValue(callback, out entry);
        }

        internal void Add(Action callback, Func<bool>? isOwnerGone)
        {
            var slot = FindEmptiestSlot();
            Entry entry = new(callback, isOwnerGone, slot);
            _entries.Add(callback, entry);
            (_slots[slot] ??= []).Add(entry);
        }

        internal void Stop(Entry entry)
        {
            entry.IsStopped = true;
            _ = _entries.Remove(entry.Callback);
            var slot = _slots[entry.Slot]!;
            // The slot being run removes its stopped entries itself.
            if (slot != _runningSlot)
            {
                _ = slot.Remove(entry);
            }
        }

        /// <summary>
        /// Finds the slot with the fewest callbacks, and of several the one that comes up first.
        /// </summary>
        private int FindEmptiestSlot()
        {
            var emptiest = _nextSlot;
            var fewest = int.MaxValue;
            for (var i = 0; i < interval && fewest > 0; i++)
            {
                var slot = (_nextSlot + i) % interval;
                var count = _slots[slot]?.Count ?? 0;
                if (count < fewest)
                {
                    emptiest = slot;
                    fewest = count;
                }
            }
            return emptiest;
        }

        private IEnumerable<IResumeCondition> Run()
        {
            while (_entries.Count > 0)
            {
                var slot = _slots[_nextSlot];
                _nextSlot = (_nextSlot + 1) % interval;
                if (slot is { Count: > 0 })
                {
                    RunSlot(slot);
                }
                yield return ResumeImmediately.Singleton;
            }
        }

        private void RunSlot(List<Entry> slot)
        {
            _runningSlot = slot;
            // Callbacks can add others to the slot, whose turn is an interval later.
            var count = slot.Count;
            for (var i = 0; i < count && !HasEnded; i++)
            {
                if (!slot[i].IsStopped)
                {
                    Call(slot[i]);
                }
            }
            _runningSlot = null;
            _ = slot.RemoveAll(entry => entry.IsStopped);
        }

        private void Call(Entry entry)
        {
#pragma warning disable CA1031 // One callback's exception must not stop the others.
            try
            {
                if (entry.IsOwnerGone?.Invoke() == true)
                {
                    Stop(entry);
                    return;
                }
                entry.Callback();
                entry.FailuresInARow = 0;
            }
            catch (Exception e)
            {
                Fail(entry, e);
            }
#pragma warning restore CA1031
        }

        private void Fail(Entry entry, Exception exception)
        {
            var name = CoroutineScheduler.GetSourceName(entry.Callback.Method);
            DiagnosticsRegistry.Current.Record(
                new CoroutineFailedEvent(name, CoroutinePart.Body, exception, [owner])
            );

            var consequence = "";
            // The callback can have stopped itself before it threw.
            if (++entry.FailuresInARow >= MaxFailuresInARow && !entry.IsStopped)
            {
                Stop(entry);
                consequence =
                    $" It is no longer called, since this happened {MaxFailuresInARow} times in a row.";
            }
            Logger.LogError(
                $"{name}, which is called every {interval} ticks, threw an exception.{consequence}\n"
                    + exception
            );
        }
    }
}
