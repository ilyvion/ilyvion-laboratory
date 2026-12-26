// MigrationDef.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Lists defs and classes that a mod has renamed, so that saves that use the old names still load.
/// It needs no code, and applies to every save, whichever version of the game or the mod it is from.
/// </summary>
/// <example>
/// <code>
/// &lt;ilyvion.Laboratory.MigrationDef&gt;
///   &lt;defName&gt;MyMod_Migrations&lt;/defName&gt;
///   &lt;defRenames&gt;
///     &lt;li&gt;
///       &lt;defType&gt;ThingDef&lt;/defType&gt;
///       &lt;original&gt;MyMod_OldTable&lt;/original&gt;
///       &lt;replacement&gt;MyMod_NewTable&lt;/replacement&gt;
///     &lt;/li&gt;
///   &lt;/defRenames&gt;
///   &lt;classRenames&gt;
///     &lt;li&gt;
///       &lt;original&gt;MyMod.CompOld&lt;/original&gt;
///       &lt;replacement&gt;MyMod.CompNew&lt;/replacement&gt;
///     &lt;/li&gt;
///   &lt;/classRenames&gt;
/// &lt;/ilyvion.Laboratory.MigrationDef&gt;
/// </code>
/// </example>
[SinceVersion(0, 37, 0)]
public class MigrationDef : Def
{
    /// <summary>
    /// Which def is used when several rename the same thing: the one with the highest priority, or
    /// the one that is loaded last if they have the same.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public int priority;

    /// <summary>The defs that have been renamed.</summary>
    [SinceVersion(0, 37, 0)]
    public List<DefRename> defRenames = [];

    /// <summary>The classes that have been renamed or moved to another namespace.</summary>
    [SinceVersion(0, 37, 0)]
    public List<ClassRename> classRenames = [];

    public override void PostLoad()
    {
        base.PostLoad();
        MigrationTable.Invalidate();
    }

    // Runs once all defs are in the database.
    public override void ResolveReferences()
    {
        base.ResolveReferences();
        MigrationTable.Invalidate();
    }

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (var item in base.ConfigErrors())
        {
            yield return item;
        }

        if (defRenames.Count == 0 && classRenames.Count == 0)
        {
            yield return $"{nameof(defRenames)} and {nameof(classRenames)} are both empty";
        }

        foreach (
            var error in defRenames
                .SelectMany(rename => rename.ConfigErrors())
                .Concat(classRenames.SelectMany(rename => rename.ConfigErrors()))
                .Concat(DuplicatesWithin(defRenames, rename => rename.Key))
                .Concat(DuplicatesWithin(classRenames, rename => rename.Key))
        )
        {
            yield return error;
        }

        foreach (
            var other in DefDatabase<MigrationDef>.AllDefs.Where(other =>
                other != this && other.priority == priority
            )
        )
        {
            foreach (
                var name in SharedNames(defRenames, other.defRenames, rename => rename.Key)
                    .Concat(SharedNames(classRenames, other.classRenames, rename => rename.Key))
            )
            {
                yield return $"{name} is also renamed by {other.defName}, which has the same "
                    + $"{nameof(priority)}; the one that is loaded last is used";
            }
        }
    }

    private static IEnumerable<string> DuplicatesWithin<T>(
        IEnumerable<T> renames,
        Func<T, (string? Original, Type? Type)> keyOf
    ) =>
        renames
            .GroupBy(keyOf)
            .Where(group => group.Key.Original != null && group.Count() > 1)
            .Select(group => $"{NameOf(group.Key)} is renamed more than once; the last is used");

    private static IEnumerable<string> SharedNames<T>(
        IEnumerable<T> renames,
        IEnumerable<T> otherRenames,
        Func<T, (string? Original, Type? Type)> keyOf
    ) =>
        renames
            .Select(keyOf)
            .Intersect(otherRenames.Select(keyOf))
            .Where(key => key.Original != null)
            .Select(NameOf);

    private static string NameOf((string? Original, Type? Type) key) =>
        key.Type == null ? $"'{key.Original}'" : $"'{key.Original}' ({key.Type})";
}

/// <summary>A def that has been renamed. See <see cref="MigrationDef"/>.</summary>
[SinceVersion(0, 37, 0)]
public class DefRename
{
    /// <summary>
    /// The type of the def, e.g. ThingDef. The type of a mod's own def needs its namespace.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public Type? defType;

    /// <summary>
    /// The old defName. It is only replaced while no def of the type has that name. The defs that
    /// the game generates for a def, such as Blueprint_MyTable and Corpse_MyAnimal, are separate
    /// defs, and each needs a rename of its own.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public string? original;

    /// <summary>
    /// The new defName. It can be the <see cref="original"/> of another rename, for a def that has
    /// been renamed more than once.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public string? replacement;

    /// <summary>
    /// Whether to load nothing in place of the def, without an error, when
    /// <see cref="replacement"/> doesn't exist either, e.g. because it is only added while another
    /// mod is active.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public bool removeIfMissing;

    /// <summary>What the rename applies to. Two with the same key replace each other.</summary>
    internal (string? Original, Type? Type) Key =>
        (original, defType == null ? null : MigrationTable.DatabaseTypeOf(defType));

    internal bool IsValid =>
        defType != null
        && typeof(Def).IsAssignableFrom(defType)
        && !string.IsNullOrEmpty(original)
        && !string.IsNullOrEmpty(replacement);

    internal IEnumerable<string> ConfigErrors()
    {
        var description = $"The rename of def '{original}' to '{replacement}'";
        if (defType == null)
        {
            yield return $"{description} has no {nameof(defType)}; it is ignored";
        }
        else if (!typeof(Def).IsAssignableFrom(defType))
        {
            yield return $"{description} has a {nameof(defType)} that is not a def ({defType}); "
                + "it is ignored";
        }

        foreach (
            var (field, value) in new[]
            {
                (nameof(original), original),
                (nameof(replacement), replacement),
            }
        )
        {
            if (value is not { Length: > 0 })
            {
                yield return $"{description} has no {field}; it is ignored";
            }
            else if (!value.All(IsAllowedInDefName))
            {
                yield return $"{description} has a {field} that is not a valid defName, which only "
                    + "has letters, numbers, underscores and dashes";
            }
        }

        if (!string.IsNullOrEmpty(original) && original == replacement)
        {
            yield return $"{description} doesn't change the name";
        }
    }

    // The same characters as the game allows in Def.ConfigErrors.
    private static bool IsAllowedInDefName(char c) =>
        c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-' or '_';
}

/// <summary>
/// A class that has been renamed or moved to another namespace. See <see cref="MigrationDef"/>.
/// </summary>
[SinceVersion(0, 37, 0)]
public class ClassRename
{
    /// <summary>
    /// The old class name exactly as it is in the save's <c>Class</c> attribute, with its namespace
    /// unless it is one of the game's own. It is replaced even if there still is such a class.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public string? original;

    /// <summary>The class to load instead, with its namespace. It has to exist.</summary>
    [SinceVersion(0, 37, 0)]
    public Type? replacement;

    /// <summary>
    /// The exact type that objects have to be loaded as for the rename to apply, e.g. that of the
    /// field they are for. Leave unset to apply it to all objects. A rename with a matching type is
    /// used before one without a type, whatever their <see cref="MigrationDef.priority"/>.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public Type? baseType;

    /// <summary>What the rename applies to. Two with the same key replace each other.</summary>
    internal (string? Original, Type? Type) Key => (original, baseType);

    internal bool IsValid => !string.IsNullOrEmpty(original) && replacement != null;

    internal IEnumerable<string> ConfigErrors()
    {
        var description = $"The rename of class '{original}' to '{replacement}'";
        if (string.IsNullOrEmpty(original))
        {
            yield return $"{description} has no {nameof(original)}; it is ignored";
        }
        if (replacement == null)
        {
            yield return $"{description} has no {nameof(replacement)} that exists; it is ignored";
        }
        else if (baseType != null && !baseType.IsAssignableFrom(replacement))
        {
            yield return $"{description} has a {nameof(replacement)} that can't be loaded as its "
                + $"{nameof(baseType)} ({baseType})";
        }
    }
}
