// RecurringCallbacks.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Diagnostics.CodeAnalysis;
using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory.Coroutines;

/// <summary>
/// The callbacks of one game that are called again and again, each at its own interval. There is one
/// coroutine for each interval that a mod uses, which divides its callbacks evenly over the ticks of
/// the interval. Uses no game types, so that it can be tested without the game.
/// </summary>
internal sealed class RecurringCallbacks
{
    /// <summary>
    /// How many times in a row a callback can throw an exception before it is no longer called,
    /// unless it has a failed callback to decide that.
    /// </summary>
    internal const int MaxFailuresInARow = 3;

    private readonly Dictionary<(Assembly Owner, int Interval), Group> _groups = [];

    /// <summary>
    /// Calls <paramref name="callback"/> every <paramref name="interval"/> ticks, until
    /// <paramref name="isOwnerGone"/> returns <see langword="true"/>. A callback that is already
    /// being called gets the new interval, owner and <paramref name="failedCallback"/>.
    /// </summary>
    internal void Add(
        int interval,
        Action callback,
        Func<bool>? isOwnerGone,
        Func<Exception, FailureResponse>? failedCallback
    )
    {
        var owner = CoroutineScheduler.GetOwner(callback);
        foreach (var group in _groups.Values)
        {
            if (group.TryGetRunning(callback, out var existing))
            {
                if (group.Interval == interval)
                {
                    existing.IsOwnerGone = isOwnerGone;
                    existing.FailedCallback = failedCallback;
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
        target.Add(callback, isOwnerGone, failedCallback);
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

    /// <summary>
    /// Gets the readable names of the callbacks that <paramref name="coroutine"/> calls, sorted, with
    /// how many callbacks have each name. Empty for a coroutine that has ended or calls none.
    /// </summary>
    internal List<(string Name, int Count)> GetNamesCalledBy(CoroutineHandle coroutine)
    {
        foreach (var group in _groups.Values)
        {
            if (group.IsRunBy(coroutine))
            {
                return group.GetNames();
            }
        }
        return [];
    }

    private sealed class Entry(
        Action callback,
        Func<bool>? isOwnerGone,
        Func<Exception, FailureResponse>? failedCallback,
        int slot
    )
    {
        internal Action Callback { get; } = callback;
        internal Func<bool>? IsOwnerGone { get; set; } = isOwnerGone;
        internal Func<Exception, FailureResponse>? FailedCallback { get; set; } = failedCallback;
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

        internal bool IsRunBy(CoroutineHandle coroutine) => !HasEnded && _handle == coroutine;

        // Many callbacks can share a method, such as one for each thing of a kind, and several
        // methods can share a name, such as the lambdas in a method.
        internal List<(string Name, int Count)> GetNames() =>
            [
                .. _entries
                    .Keys.GroupBy(callback => callback.Method)
                    .GroupBy(
                        callbacks => ReadableNameExtensions.GetNameForAllTypes(callbacks.Key),
                        callbacks => callbacks.Count()
                    )
                    .Select(counts => (counts.Key, counts.Sum()))
                    .OrderBy(name => name.Key, StringComparer.Ordinal),
            ];

        internal bool TryGetRunning(Action callback, [NotNullWhen(true)] out Entry? entry)
        {
            entry = null;
            return !HasEnded && _entries.TryGetValue(callback, out entry);
        }

        internal void Add(
            Action callback,
            Func<bool>? isOwnerGone,
            Func<Exception, FailureResponse>? failedCallback
        )
        {
            var slot = FindEmptiestSlot();
            Entry entry = new(callback, isOwnerGone, failedCallback, slot);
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
            var name = CodeName.Of(entry.Callback);
            entry.FailuresInARow++;
            var response = GetResponse(entry, name, exception, out var reason);
            RecurringCallbackFailedEvent failure = new(
                name,
                response == FailureResponse.Stop
                    ? RecurringCallbackFailure.Stopped
                    : RecurringCallbackFailure.Failed,
                exception,
                [owner],
                entry.Callback.Method
            );
            DiagnosticsRegistry.Current.Record(failure);
            // Either callback can have stopped the calls already.
            var isStopping = response == FailureResponse.Stop && !entry.IsStopped;
            if (isStopping)
            {
                Stop(entry);
            }

            // A callback that is kept although it always fails must not fill the log.
            if (isStopping || entry.FailuresInARow == 1)
            {
                var consequence = isStopping ? $" It is no longer called, {reason}." : "";
                Logger.LogError(
                    $"{failure.Numbered(name.WithTypes)}, which is called every {interval} ticks, threw an "
                        + $"exception.{consequence}\n{ExceptionText.ForLog(exception)}"
                );
            }
        }

        /// <summary>
        /// Asks the failed callback what to do. Without one, or if it throws an exception itself, the
        /// number of failures in a row decides.
        /// </summary>
        private FailureResponse GetResponse(
            Entry entry,
            CodeName name,
            Exception exception,
            out string reason
        )
        {
            if (entry.FailedCallback is { } failedCallback)
            {
#pragma warning disable CA1031 // One callback's exception must not stop the others.
                try
                {
                    reason = "as its failed callback decided";
                    return failedCallback(exception);
                }
                catch (Exception e)
                {
                    RecurringCallbackFailedEvent failure = new(
                        name,
                        RecurringCallbackFailure.FailedCallback,
                        e,
                        DiagnosticEvent.SourcesOf(failedCallback).Append(owner),
                        failedCallback.Method
                    );
                    DiagnosticsRegistry.Current.Record(failure);
                    Logger.LogError(
                        $"The failed callback of {failure.Numbered(name.WithTypes)} threw an exception:\n{ExceptionText.ForLog(e)}"
                    );
                }
#pragma warning restore CA1031
            }

            reason = $"since this happened {MaxFailuresInARow} times in a row";
            return entry.FailuresInARow >= MaxFailuresInARow
                ? FailureResponse.Stop
                : FailureResponse.Continue;
        }
    }
}
