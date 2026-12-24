// MissingDefEntries.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;

namespace ilyvion.Laboratory;

/// <summary>
/// The entries of a saved collection whose defs aren't loaded, such as those of a mod that isn't
/// active in the current mod list. They are left out of the collection when it's loaded and saved
/// with it again, so they are back once their defs are loaded. Each saved collection needs an
/// instance of its own, kept as long as the collection. The saved XML is the same as that of
/// <see cref="Scribe_Collections"/>.
/// </summary>
/// <remarks>
/// Use <see cref="ScribeMissingUtility"/> instead to drop such entries for good.
/// </remarks>
[SinceVersion(0, 33, 0)]
public sealed class MissingDefEntries
{
    // The value is null for the entries of a set.
    private readonly List<(string DefName, XmlElement? Value)> _entries = [];

    /// <summary>The saved names of the defs that aren't loaded.</summary>
    [SinceVersion(0, 33, 0)]
    public IEnumerable<string> DefNames => _entries.Select(entry => entry.DefName);

    /// <summary>
    /// Replaces the entries with those of <paramref name="other"/>, for when the collection is
    /// copied from the one <paramref name="other"/> belongs to.
    /// </summary>
    /// <param name="other">The entries to copy.</param>
    [SinceVersion(0, 33, 0)]
    public void CopyFrom(MissingDefEntries other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (other == this)
        {
            return;
        }
        _entries.Clear();
        _entries.AddRange(other._entries);
    }

    /// <summary>
    /// Saves and loads a set of defs. While loading, defs that aren't loaded are left out of the
    /// set and kept here.
    /// </summary>
    /// <typeparam name="T">The type of the defs.</typeparam>
    /// <param name="defs">The set of defs to save or load.</param>
    /// <param name="label">The name of the XML element the set is saved in.</param>
    /// <param name="onMissing">
    /// Called once after loading with the saved names of the defs that were left out, if there are
    /// any. A saved null is dropped, and isn't among the names.
    /// </param>
    [SinceVersion(0, 33, 0)]
    public void Look<T>(
        ref HashSet<T> defs,
        string label,
        Action<IReadOnlyList<string>>? onMissing = null
    )
        where T : Def
    {
        ArgumentNullException.ThrowIfNull(label);

        if (Scribe.mode == LoadSaveMode.Saving && _entries.Count > 0)
        {
            var defNames = DefNamesWithMissing(defs);
            Scribe_Collections.Look(ref defNames, label, LookMode.Value);
            return;
        }

        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            _entries.Clear();
        }
        ScribeMissingUtility.LookLoadedDefs(
            ref defs,
            label,
            missing =>
            {
                _entries.AddRange(missing.Select(defName => (defName, (XmlElement?)null)));
                onMissing?.Invoke(missing);
            }
        );
    }

    /// <summary>
    /// Saves and loads a dictionary with defs as keys. While loading, the entries of defs that
    /// aren't loaded are left out of the dictionary and kept here.
    /// </summary>
    /// <typeparam name="TDef">The type of the defs.</typeparam>
    /// <typeparam name="TValue">The type of the values.</typeparam>
    /// <param name="values">The dictionary to save or load.</param>
    /// <param name="label">The name of the XML element the dictionary is saved in.</param>
    /// <param name="valueLookMode">
    /// How the values are saved: <see cref="LookMode.Value"/> or <see cref="LookMode.Deep"/>.
    /// </param>
    /// <param name="onMissing">
    /// Called once after loading with the saved names of the defs whose entries were left out, if
    /// there are any. The entry of a saved null is dropped, and isn't among the names.
    /// </param>
    [SinceVersion(0, 33, 0)]
    public void Look<TDef, TValue>(
        ref Dictionary<TDef, TValue> values,
        string label,
        LookMode valueLookMode,
        Action<IReadOnlyList<string>>? onMissing = null
    )
        where TDef : Def
    {
        ArgumentNullException.ThrowIfNull(label);
        if (valueLookMode is not (LookMode.Value or LookMode.Deep))
        {
            throw new ArgumentOutOfRangeException(nameof(valueLookMode), valueLookMode, null);
        }

        if (Scribe.mode == LoadSaveMode.Saving && _entries.Count > 0)
        {
            SaveWithMissing(values, label, valueLookMode);
            return;
        }

        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            _entries.Clear();
            foreach (
                var (defName, value) in ScribeMissingUtility.TakeEntriesOfMissingDefs<TDef>(label)
            )
            {
                // A copy in a document of its own doesn't keep the loaded document in memory.
                var document = new XmlDocument { XmlResolver = null };
                _entries.Add((defName, (XmlElement)document.ImportNode(value, deep: true)));
            }
        }
        Scribe_Collections.Look(ref values, label, LookMode.Def, valueLookMode);
        if (Scribe.mode == LoadSaveMode.LoadingVars && _entries.Count > 0)
        {
            onMissing?.Invoke([.. DefNames]);
        }
    }

    private List<string> DefNamesWithMissing(IEnumerable<Def>? defs) =>
        [.. (defs ?? []).Select(def => def.defName), .. DefNames];

    private void SaveWithMissing<TDef, TValue>(
        Dictionary<TDef, TValue>? values,
        string label,
        LookMode valueLookMode
    )
        where TDef : Def
    {
        if (!Scribe.EnterNode(label))
        {
            return;
        }
        try
        {
            var defNames = DefNamesWithMissing(values?.Keys);
            Scribe_Collections.Look(ref defNames, "keys", LookMode.Value);

            if (!Scribe.EnterNode("values"))
            {
                return;
            }
            try
            {
                foreach (var item in values?.Values.ToList() ?? [])
                {
                    var value = item;
                    if (valueLookMode == LookMode.Deep)
                    {
                        Scribe_Deep.Look(ref value, "li");
                    }
                    else
                    {
                        Scribe_Values.Look(ref value, "li", forceSave: true);
                    }
                }
                foreach (var (_, value) in _entries)
                {
                    value?.WriteTo(Scribe.saver.writer);
                }
            }
            finally
            {
                Scribe.ExitNode();
            }
        }
        finally
        {
            Scribe.ExitNode();
        }
    }
}
