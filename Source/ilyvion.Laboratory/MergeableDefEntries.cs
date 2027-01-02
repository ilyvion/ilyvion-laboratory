// MergeableDefEntries.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory;

/// <summary>
/// Merges the entries of a def that implement <see cref="IMergeableDefEntry"/>. Uses no game types,
/// so that it can be tested without the game.
/// </summary>
internal static class MergeableDefEntries
{
    /// <summary>
    /// Merges the entries in <paramref name="entries"/> that are of the same class and agree to it,
    /// and removes those that were merged into another.
    /// </summary>
    /// <param name="entries">A def's comp properties or mod extensions.</param>
    /// <param name="owner">The def, for the log.</param>
    internal static void Merge(System.Collections.IList? entries, object owner)
    {
        // Runs for every def, and nearly all of them end here.
        if (entries == null || entries.Count < 2)
        {
            return;
        }

        List<IMergeableDefEntry>? mergeable = null;
        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i] is IMergeableDefEntry entry)
            {
                (mergeable ??= []).Add(entry);
            }
        }
        if (mergeable == null || mergeable.Count < 2)
        {
            return;
        }

        foreach (var sameClass in mergeable.GroupBy(entry => entry.GetType()))
        {
            try
            {
                MergeSameClass(entries, sameClass);
            }
#pragma warning disable CA1031 // Do not catch general exception types - one mod's entries must not stop the loading of others
            catch (Exception e)
#pragma warning restore CA1031
            {
                var type = sameClass.Key;
                CodeName name = new(
                    $"Merging {ReadableNameExtensions.GetFullTypeName(type, showArguments: false)}",
                    $"Merging {ReadableNameExtensions.GetFullTypeName(type)}"
                );
                DiagnosticsRegistry.Current.Record(
                    new FeatureFailedEvent(name, e, isTurnedOff: false, [type.Assembly])
                );
                Logger.LogError($"{name.WithTypes} on {owner} failed:\n{ExceptionText.ForLog(e)}");
            }
        }
    }

    private static void MergeSameClass(
        System.Collections.IList entries,
        IEnumerable<IMergeableDefEntry> sameClass
    )
    {
        // The same object can be on a def twice, and must not be merged into itself.
        List<IMergeableDefEntry> remaining =
        [
            .. sameClass.Distinct(ReferenceComparer.Instance).OrderByDescending(e => e.Priority),
        ];
        for (var i = 0; i < remaining.Count; i++)
        {
            var target = remaining[i];
            for (var j = i + 1; j < remaining.Count; )
            {
                var other = remaining[j];
                if (target.CanMerge(other))
                {
                    target.Merge(other);
                    remaining.RemoveAt(j);
                    Remove(entries, other);
                }
                else
                {
                    j++;
                }
            }
        }
    }

    // IList.Remove would use Equals, which a mod's class can override.
    private static void Remove(System.Collections.IList entries, IMergeableDefEntry entry)
    {
        for (var i = entries.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(entries[i], entry))
            {
                entries.RemoveAt(i);
            }
        }
    }

    private sealed class ReferenceComparer : IEqualityComparer<IMergeableDefEntry>
    {
        internal static readonly ReferenceComparer Instance = new();

        public bool Equals(IMergeableDefEntry? x, IMergeableDefEntry? y) => ReferenceEquals(x, y);

        public int GetHashCode(IMergeableDefEntry obj) => RuntimeHelpers.GetHashCode(obj);
    }
}
