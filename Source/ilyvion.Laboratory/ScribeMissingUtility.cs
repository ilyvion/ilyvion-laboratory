// ScribeMissingUtility.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;

namespace ilyvion.Laboratory;

/// <summary>
/// Helpers for loading saved data that refers to defs or classes that aren't loaded, such as those
/// of a mod that is no longer active, without Scribe logging errors about them.
/// </summary>
[SinceVersion(0, 33, 0)]
public static class ScribeMissingUtility
{
    /// <summary>
    /// Saves and loads a set of defs. While loading, defs that aren't loaded are left out of the
    /// set.
    /// </summary>
    /// <typeparam name="T">The type of the defs.</typeparam>
    /// <param name="defs">The set of defs to save or load.</param>
    /// <param name="label">The name of the XML element the set is saved in.</param>
    /// <param name="onMissing">
    /// Called once after loading with the saved names of the defs that were left out, if there are
    /// any. A saved null is left out too, but isn't among the names.
    /// </param>
    [SinceVersion(0, 33, 0)]
    public static void LookLoadedDefs<T>(
        ref HashSet<T> defs,
        string label,
        Action<IReadOnlyList<string>>? onMissing = null
    )
        where T : Def
    {
        ArgumentNullException.ThrowIfNull(label);

        var missing = RemoveMissingDefs<T>(label);
        Scribe_Collections.Look(ref defs, label, LookMode.Def);
        if (missing.Count > 0)
        {
            onMissing?.Invoke(missing);
        }
    }

    /// <summary>
    /// Saves and loads a list of defs. While loading, defs that aren't loaded are left out of the
    /// list.
    /// </summary>
    /// <inheritdoc cref="LookLoadedDefs{T}(ref HashSet{T}, string, Action{IReadOnlyList{string}})"/>
    /// <param name="defs">The list of defs to save or load.</param>
    /// <param name="label">The name of the XML element the list is saved in.</param>
    /// <param name="onMissing">
    /// Called once after loading with the saved names of the defs that were left out, if there are
    /// any. A saved null is left out too, but isn't among the names.
    /// </param>
    [SinceVersion(0, 33, 0)]
    public static void LookLoadedDefs<T>(
        ref List<T> defs,
        string label,
        Action<IReadOnlyList<string>>? onMissing = null
    )
        where T : Def
    {
        ArgumentNullException.ThrowIfNull(label);

        var missing = RemoveMissingDefs<T>(label);
        Scribe_Collections.Look(ref defs, label, LookMode.Def);
        if (missing.Count > 0)
        {
            onMissing?.Invoke(missing);
        }
    }

    private static List<string> RemoveMissingDefs<T>(string label)
        where T : Def
    {
        List<string> missing = [];
        if (
            Scribe.mode != LoadSaveMode.LoadingVars
            || Scribe.loader.curXmlParent?[label] is not { } list
        )
        {
            return missing;
        }

        foreach (var entry in list.ChildNodes.OfType<XmlElement>().ToList())
        {
            if (!IsMissingDef<T>(entry))
            {
                continue;
            }

            // Scribe saves a null def as "null", which names no def.
            if (entry.InnerText != "null")
            {
                missing.Add(entry.InnerText);
            }
            _ = list.RemoveChild(entry);
        }
        return missing;
    }

    /// <summary>
    /// Saves and loads a dictionary with defs as keys and values that are saved by value. While
    /// loading, the entries of defs that aren't loaded are left out of the dictionary.
    /// </summary>
    /// <typeparam name="TDef">The type of the defs.</typeparam>
    /// <typeparam name="TValue">The type of the values.</typeparam>
    /// <param name="values">The dictionary to save or load.</param>
    /// <param name="label">The name of the XML element the dictionary is saved in.</param>
    /// <param name="onMissing">
    /// Called once after loading with the saved names of the defs whose entries were left out, if
    /// there are any. The entry of a saved null is left out too, but isn't among the names.
    /// </param>
    [SinceVersion(0, 33, 0)]
    public static void LookValuesByDef<TDef, TValue>(
        ref Dictionary<TDef, TValue> values,
        string label,
        Action<IReadOnlyList<string>>? onMissing = null
    )
        where TDef : Def
    {
        ArgumentNullException.ThrowIfNull(label);

        var missing = TakeEntriesOfMissingDefs<TDef>(label);
        Scribe_Collections.Look(ref values, label, LookMode.Def, LookMode.Value);
        if (missing.Count > 0)
        {
            onMissing?.Invoke([.. missing.Select(entry => entry.DefName)]);
        }
    }

    /// <summary>
    /// While loading, removes the entries of the dictionary <paramref name="label"/> whose defs
    /// aren't loaded from the XML, and returns them. The entry of a saved null is removed too, but
    /// isn't returned.
    /// </summary>
    internal static List<(string DefName, XmlElement Value)> TakeEntriesOfMissingDefs<TDef>(
        string label
    )
        where TDef : Def
    {
        List<(string, XmlElement)> missing = [];
        if (
            Scribe.mode != LoadSaveMode.LoadingVars
            || Scribe.loader.curXmlParent?[label] is not { } dictionary
            || dictionary["keys"] is not { } keysNode
            || dictionary["values"] is not { } valuesNode
        )
        {
            return missing;
        }

        var keys = keysNode.ChildNodes.OfType<XmlElement>().ToList();
        var values = valuesNode.ChildNodes.OfType<XmlElement>().ToList();
        for (var i = 0; i < Math.Min(keys.Count, values.Count); i++)
        {
            if (!IsMissingDef<TDef>(keys[i]))
            {
                continue;
            }

            // Scribe saves a null def as "null", which names no def.
            if (keys[i].InnerText != "null")
            {
                missing.Add((keys[i].InnerText, values[i]));
            }
            _ = keysNode.RemoveChild(keys[i]);
            _ = valuesNode.RemoveChild(values[i]);
        }
        return missing;
    }

    /// <summary>
    /// Saves and loads a def. While loading, a def that isn't loaded is loaded as null.
    /// </summary>
    /// <typeparam name="T">The type of the def.</typeparam>
    /// <param name="def">The def to save or load.</param>
    /// <param name="label">The name of the XML element the def is saved in.</param>
    /// <returns>
    /// While loading, the saved name of the def if it isn't loaded; null otherwise, or if no def
    /// was saved.
    /// </returns>
    [SinceVersion(0, 33, 0)]
    public static string? LookDefOrMissingName<T>(ref T? def, string label)
        where T : Def, new()
    {
        ArgumentNullException.ThrowIfNull(label);

        string? missing = null;
        if (
            Scribe.mode == LoadSaveMode.LoadingVars
            && Scribe.loader.curXmlParent?[label] is { } node
            && IsMissingDef<T>(node)
        )
        {
            // Scribe saves a null def as "null", which names no def.
            missing = node.InnerText == "null" ? null : node.InnerText;
            _ = Scribe.loader.curXmlParent.RemoveChild(node);
        }

        Scribe_Defs.Look(ref def, label);
        return missing;
    }

    /// <summary>
    /// While loading, removes the entries of the deep-saved collection <paramref name="label"/>
    /// whose <c>Class</c> no loaded assembly defines, so Scribe skips them instead of logging
    /// errors. Call it before the <see cref="Scribe_Collections"/> call that loads the collection.
    /// </summary>
    /// <typeparam name="T">The type the entries are loaded as.</typeparam>
    /// <param name="label">The name of the XML element the collection is saved in.</param>
    /// <param name="onRemoved">
    /// Called once with the saved class name of each removed entry, if there are any.
    /// </param>
    [SinceVersion(0, 33, 0)]
    public static void RemoveEntriesOfUnknownClass<T>(
        string label,
        Action<IReadOnlyList<string>>? onRemoved = null
    )
    {
        ArgumentNullException.ThrowIfNull(label);

        if (
            Scribe.mode != LoadSaveMode.LoadingVars
            || Scribe.loader.curXmlParent?[label] is not { } list
        )
        {
            return;
        }

        List<string> removed = [];
        foreach (var entry in list.ChildNodes.OfType<XmlElement>().ToList())
        {
            if (!IsOfUnknownClass<T>(entry))
            {
                continue;
            }

            removed.Add(entry.GetAttribute("Class"));
            _ = list.RemoveChild(entry);
        }
        if (removed.Count > 0)
        {
            onRemoved?.Invoke(removed);
        }
    }

    /// <summary>
    /// While loading, removes the entries of the deep-saved collection <paramref name="label"/>
    /// that have a child element <paramref name="defLabel"/> naming a <typeparamref name="TDef"/>
    /// that isn't loaded, so Scribe skips them instead of loading them without their def. Call it
    /// before the <see cref="Scribe_Collections"/> call that loads the collection.
    /// </summary>
    /// <typeparam name="TDef">The type of the def.</typeparam>
    /// <param name="label">The name of the XML element the collection is saved in.</param>
    /// <param name="defLabel">
    /// The name of the child element of an entry its def is saved in. An entry without it is kept.
    /// </param>
    /// <param name="onRemoved">
    /// Called once with the saved def name of each removed entry, if there are any. The name of a
    /// saved null is "null".
    /// </param>
    [SinceVersion(0, 33, 0)]
    public static void RemoveEntriesOfMissingDef<TDef>(
        string label,
        string defLabel = "def",
        Action<IReadOnlyList<string>>? onRemoved = null
    )
        where TDef : Def
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(defLabel);

        if (
            Scribe.mode != LoadSaveMode.LoadingVars
            || Scribe.loader.curXmlParent?[label] is not { } list
        )
        {
            return;
        }

        List<string> removed = [];
        foreach (var entry in list.ChildNodes.OfType<XmlElement>().ToList())
        {
            if (!HasMissingDef<TDef>(entry, defLabel) || entry[defLabel] is not { } defNode)
            {
                continue;
            }

            removed.Add(defNode.InnerText);
            _ = list.RemoveChild(entry);
        }
        if (removed.Count > 0)
        {
            onRemoved?.Invoke(removed);
        }
    }

    /// <summary>
    /// Gets whether <paramref name="node"/>, a saved reference to a <typeparamref name="T"/>,
    /// names a def that isn't loaded. A saved null counts as missing.
    /// </summary>
    /// <typeparam name="T">The type of the def.</typeparam>
    /// <param name="node">The node whose text is the def's name.</param>
    [SinceVersion(0, 33, 0)]
    public static bool IsMissingDef<T>(XmlNode node)
        where T : Def
    {
        ArgumentNullException.ThrowIfNull(node);

        // The def isn't loaded here, so a rename of it must not be counted.
        var wasOnlyLookingUp = BackCompatConversions.IsOnlyLookingUp;
        BackCompatConversions.IsOnlyLookingUp = true;
        try
        {
            return DefDatabase<T>.GetNamedSilentFail(
                    BackCompatibility.BackCompatibleDefName(
                        typeof(T),
                        node.InnerText,
                        forDefInjections: false,
                        node
                    )
                ) == null;
        }
        finally
        {
            BackCompatConversions.IsOnlyLookingUp = wasOnlyLookingUp;
        }
    }

    /// <summary>
    /// Gets whether <paramref name="node"/>, a deep-saved object, has a child element
    /// <paramref name="label"/> that names a <typeparamref name="T"/> that isn't loaded.
    /// </summary>
    /// <typeparam name="T">The type of the def.</typeparam>
    /// <param name="node">The node the object is saved in.</param>
    /// <param name="label">The name of the child element the def is saved in.</param>
    /// <returns>
    /// True if the def isn't loaded; false if it is, or if there is no such child element.
    /// </returns>
    [SinceVersion(0, 33, 0)]
    public static bool HasMissingDef<T>(XmlNode node, string label = "def")
        where T : Def
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(label);

        return node[label] is { } defNode && IsMissingDef<T>(defNode);
    }

    /// <summary>
    /// Gets whether <paramref name="node"/>, a deep-saved <typeparamref name="T"/>, has a
    /// <c>Class</c> that no loaded assembly defines.
    /// </summary>
    /// <typeparam name="T">The type the object is loaded as.</typeparam>
    /// <param name="node">The node the object is saved in.</param>
    [SinceVersion(0, 33, 0)]
    public static bool IsOfUnknownClass<T>(XmlElement node)
    {
        ArgumentNullException.ThrowIfNull(node);

        var className = node.GetAttribute("Class");
        if (className.NullOrEmpty())
        {
            return false;
        }

        // The object isn't loaded here, so a replacement of its class must not be counted.
        var wasOnlyLookingUp = BackCompatConversions.IsOnlyLookingUp;
        BackCompatConversions.IsOnlyLookingUp = true;
        try
        {
            return BackCompatibility.GetBackCompatibleType(typeof(T), className, node) == null;
        }
        finally
        {
            BackCompatConversions.IsOnlyLookingUp = wasOnlyLookingUp;
        }
    }
}
