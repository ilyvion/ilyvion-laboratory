// SettingType.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Collections.ObjectModel;
using System.Xml;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory;

/// <summary>Chooses the <see cref="SettingType{T}"/> of a type.</summary>
internal static class SettingType
{
    /// <summary>Creates the <see cref="SettingType{T}"/> for <paramref name="type"/>.</summary>
    /// <exception cref="NotSupportedException">
    /// A setting can't hold a <paramref name="type"/>.
    /// </exception>
    public static object Create(Type type)
    {
        if (type.IsGenericType)
        {
            var definition = type.GetGenericTypeDefinition();
            var arguments = type.GetGenericArguments();
            if (definition == typeof(DefReference<>))
            {
                return Create(typeof(DefReferenceSettingType<>), arguments);
            }
            if (definition == typeof(IReadOnlyList<>))
            {
                ThrowIfCollection(arguments);
                return Create(typeof(ListSettingType<>), arguments);
            }
            if (definition == typeof(IReadOnlyDictionary<,>))
            {
                ThrowIfCollection(arguments);
                return Create(typeof(DictionarySettingType<,>), arguments);
            }
        }

        return TypeToUseInstead(type) is { } alternative
            ? throw new NotSupportedException($"A setting can't hold a {type}. Use {alternative}.")
            : Create(typeof(PlainSettingType<>), type);
    }

    private static string? TypeToUseInstead(Type type) =>
        // Settings can be loaded before defs.
        typeof(Def).IsAssignableFrom(type)
            ? $"DefReference<{type.Name}>"
        : IsCollection(type) ? "IReadOnlyList<T> or IReadOnlyDictionary<TKey, TValue>"
        : null;

    private static object Create(Type definition, params Type[] arguments) =>
        Activator.CreateInstance(definition.MakeGenericType(arguments))
        ?? throw new InvalidOperationException($"{definition} can't be created.");

    private static bool IsCollection(Type type) =>
        !type.IsValueType && type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type);

    private static void ThrowIfCollection(Type[] types)
    {
        if (types.FirstOrDefault(IsCollection) is { } type)
        {
            throw new NotSupportedException(
                $"A setting can't hold a list or dictionary of {type}, which is itself a collection."
            );
        }
    }
}

/// <summary>
/// How <see cref="Setting{T}"/> compares, copies, saves and draws values of a type.
/// </summary>
internal abstract class SettingType<T>
    where T : notnull
{
    // Not a static initializer, which would hide the exception for a type that isn't supported in a
    // TypeInitializationException.
    public static SettingType<T> Instance =>
        field ??= (SettingType<T>)SettingType.Create(typeof(T));

    /// <summary>Whether the type is a list or dictionary, which has no default row.</summary>
    public virtual bool IsCollection => false;

    /// <summary>
    /// Returns a value that is equal to <paramref name="value"/> and that nothing can change.
    /// </summary>
    public virtual T Copy(T value) => value;

    public virtual bool AreEqual(T a, T b) => EqualityComparer<T>.Default.Equals(a, b);

    /// <summary>
    /// Whether all defs that <paramref name="value"/> refers to are loaded, so that a validator can
    /// check it.
    /// </summary>
    public virtual bool IsLoaded(T value) => true;

    /// <summary>Whether values can refer to defs.</summary>
    public virtual bool HasDefs => false;

    /// <summary>
    /// Returns <paramref name="value"/> with the names of defs that have been renamed, by the game or
    /// a <see cref="MigrationDef"/>, replaced with the new ones. A name without a loaded def to
    /// replace it stays as it is. All defs have to be loaded.
    /// </summary>
    public virtual T FollowRenames(T value) => value;

    public virtual string ToText(T value) => value.ToString() ?? "";

    /// <summary>Saves <paramref name="value"/> as an element with the given name.</summary>
    public abstract void Save(T value, string name);

    /// <summary>Reads a value from the element it was saved as.</summary>
    /// <param name="node">The element.</param>
    /// <param name="onUnreadable">
    /// Called with the text of each part of a collection that can't be read and is left out.
    /// </param>
    /// <exception cref="Exception">
    /// The value can't be read. The type of the exception depends on the type of the value.
    /// </exception>
    public abstract T Load(XmlNode node, Action<string, Exception> onUnreadable);

    /// <summary>
    /// Returns what draws the default row of <paramref name="setting"/>, or <see langword="null"/>
    /// if this type has none of its own.
    /// </summary>
    public virtual Action<Listing_Standard>? DefaultRow(Setting<T> setting) => null;
}

/// <summary>
/// Values that <see cref="Scribe_Values.Look{T}(ref T, string, T, bool)"/> can save.
/// </summary>
internal sealed class PlainSettingType<T> : SettingType<T>
    where T : notnull
{
    public override void Save(T value, string name)
    {
        var saved = value;
        Scribe_Values.Look(ref saved, name, defaultValue: value, forceSave: true);
    }

    // Scribe_Values.Look gives 0 or false and not an exception for a text that isn't a value.
    public override T Load(XmlNode node, Action<string, Exception> onUnreadable) =>
        ParseHelper.FromString<T>(node.InnerText);
}

/// <summary>References to defs, saved like <see cref="Scribe_Defs"/> saves the defs.</summary>
internal sealed class DefReferenceSettingType<TDef> : SettingType<DefReference<TDef>>
    where TDef : Def
{
    private const string NoDef = "null";

    public override bool IsLoaded(DefReference<TDef> value) =>
        value.DefName == null || value.Def != null;

    public override bool HasDefs => true;

    public override DefReference<TDef> FollowRenames(DefReference<TDef> value)
    {
        if (IsLoaded(value))
        {
            return value;
        }

        DefReference<TDef> renamed = BackCompatibility.BackCompatibleDefName(
            typeof(TDef),
            value.DefName
        );
        return renamed.Def != null ? renamed : value;
    }

    public override void Save(DefReference<TDef> value, string name)
    {
        var defName = value.DefName ?? NoDef;
        Scribe_Values.Look(ref defName, name, forceSave: true);
    }

    public override DefReference<TDef> Load(XmlNode node, Action<string, Exception> onUnreadable) =>
        node.InnerText is var defName && defName == NoDef ? default : new(defName);

    public override Action<Listing_Standard> DefaultRow(Setting<DefReference<TDef>> setting) =>
        listing => SettingRows.DefButton(listing, setting);
}

/// <summary>Lists, saved like <see cref="Scribe_Collections"/> saves them.</summary>
internal sealed class ListSettingType<TItem> : SettingType<IReadOnlyList<TItem>>
    where TItem : notnull
{
    private static SettingType<TItem> Items => SettingType<TItem>.Instance;

    public override bool IsCollection => true;

    public override IReadOnlyList<TItem> Copy(IReadOnlyList<TItem> value)
    {
        TItem[] items = [.. value];
        return items.Any(item => item is null)
            ? throw new ArgumentException("A setting can't hold a list with a null.", nameof(value))
            : Array.AsReadOnly(items);
    }

    public override bool AreEqual(IReadOnlyList<TItem> a, IReadOnlyList<TItem> b) =>
        ReferenceEquals(a, b)
        || (a.Count == b.Count && a.Zip(b, (itemA, itemB) => (itemA, itemB)).All(ItemsAreEqual));

    private static bool ItemsAreEqual((TItem A, TItem B) items) => Items.AreEqual(items.A, items.B);

    public override bool IsLoaded(IReadOnlyList<TItem> value) => value.All(Items.IsLoaded);

    public override bool HasDefs => Items.HasDefs;

    public override IReadOnlyList<TItem> FollowRenames(IReadOnlyList<TItem> value) =>
        Array.AsReadOnly([.. value.Select(Items.FollowRenames)]);

    public override string ToText(IReadOnlyList<TItem> value) =>
        string.Join(", ", value.Select(Items.ToText));

    public override void Save(IReadOnlyList<TItem> value, string name) =>
        SaveItems(value, Items, name);

    public override IReadOnlyList<TItem> Load(XmlNode node, Action<string, Exception> onUnreadable)
    {
        var items = new List<TItem>();
        foreach (var itemNode in node.ChildNodes.OfType<XmlElement>())
        {
            try
            {
                items.Add(Items.Load(itemNode, onUnreadable));
            }
#pragma warning disable CA1031 // Do not catch general exception types - what parsing throws depends on the type, and one bad item must not lose the others
            catch (Exception e)
            {
                onUnreadable(itemNode.InnerText, e);
            }
#pragma warning restore CA1031
        }
        return items.AsReadOnly();
    }

    /// <summary>Saves an element with the given name that has an element for each item.</summary>
    internal static void SaveItems(IEnumerable<TItem> items, SettingType<TItem> type, string name)
    {
        if (!Scribe.EnterNode(name))
        {
            return;
        }
        try
        {
            foreach (var item in items)
            {
                type.Save(item, "li");
            }
        }
        finally
        {
            Scribe.ExitNode();
        }
    }
}

/// <summary>Dictionaries, saved like <see cref="Scribe_Collections"/> saves them.</summary>
internal sealed class DictionarySettingType<TKey, TValue>
    : SettingType<IReadOnlyDictionary<TKey, TValue>>
    where TKey : notnull
    where TValue : notnull
{
    private static SettingType<TKey> Keys => SettingType<TKey>.Instance;

    private static SettingType<TValue> Values => SettingType<TValue>.Instance;

    public override bool IsCollection => true;

    public override IReadOnlyDictionary<TKey, TValue> Copy(IReadOnlyDictionary<TKey, TValue> value)
    {
        var entries = new Dictionary<TKey, TValue>();
        foreach (var entry in value)
        {
            entries[entry.Key] =
                entry.Value
                ?? throw new ArgumentException(
                    "A setting can't hold a dictionary with a null.",
                    nameof(value)
                );
        }
        return new ReadOnlyDictionary<TKey, TValue>(entries);
    }

    public override bool AreEqual(
        IReadOnlyDictionary<TKey, TValue> a,
        IReadOnlyDictionary<TKey, TValue> b
    ) =>
        ReferenceEquals(a, b)
        || (
            a.Count == b.Count
            && a.All(entry =>
                b.TryGetValue(entry.Key, out var other) && Values.AreEqual(entry.Value, other)
            )
        );

    public override bool IsLoaded(IReadOnlyDictionary<TKey, TValue> value) =>
        value.All(entry => Keys.IsLoaded(entry.Key) && Values.IsLoaded(entry.Value));

    public override bool HasDefs => Keys.HasDefs || Values.HasDefs;

    /// <summary>
    /// <inheritdoc/> If there are entries for both the old and the new name of a def, the one for the
    /// new name is kept.
    /// </summary>
    public override IReadOnlyDictionary<TKey, TValue> FollowRenames(
        IReadOnlyDictionary<TKey, TValue> value
    )
    {
        var entries = new Dictionary<TKey, TValue>();
        foreach (var entry in value)
        {
            var key = Keys.FollowRenames(entry.Key);
            var isRenamed = !Keys.AreEqual(key, entry.Key);
            // Of several old names for the same def, the first is kept.
            if (!isRenamed || (!value.ContainsKey(key) && !entries.ContainsKey(key)))
            {
                entries[key] = Values.FollowRenames(entry.Value);
            }
        }
        return new ReadOnlyDictionary<TKey, TValue>(entries);
    }

    public override string ToText(IReadOnlyDictionary<TKey, TValue> value) =>
        string.Join(
            ", ",
            value.Select(entry => $"{Keys.ToText(entry.Key)}: {Values.ToText(entry.Value)}")
        );

    public override void Save(IReadOnlyDictionary<TKey, TValue> value, string name)
    {
        if (!Scribe.EnterNode(name))
        {
            return;
        }
        try
        {
            ListSettingType<TKey>.SaveItems(value.Select(entry => entry.Key), Keys, "keys");
            ListSettingType<TValue>.SaveItems(value.Select(entry => entry.Value), Values, "values");
        }
        finally
        {
            Scribe.ExitNode();
        }
    }

    public override IReadOnlyDictionary<TKey, TValue> Load(
        XmlNode node,
        Action<string, Exception> onUnreadable
    )
    {
        var keys = ItemNodes(node, "keys");
        var values = ItemNodes(node, "values");
        if (keys.Count != values.Count)
        {
            throw new FormatException($"It has {keys.Count} keys, but {values.Count} values.");
        }

        var entries = new Dictionary<TKey, TValue>();
        for (var i = 0; i < keys.Count; i++)
        {
            try
            {
                var key = Keys.Load(keys[i], onUnreadable);
                entries[key] = Values.Load(values[i], onUnreadable);
            }
#pragma warning disable CA1031 // Do not catch general exception types - what parsing throws depends on the type, and one bad entry must not lose the others
            catch (Exception e)
            {
                onUnreadable($"{keys[i].InnerText}: {values[i].InnerText}", e);
            }
#pragma warning restore CA1031
        }
        return new ReadOnlyDictionary<TKey, TValue>(entries);
    }

    private static List<XmlElement> ItemNodes(XmlNode node, string name) =>
        [.. node[name]?.ChildNodes.OfType<XmlElement>() ?? []];
}
