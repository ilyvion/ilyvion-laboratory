// MigrationTable.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>What became of a def name in a save that a <see cref="MigrationDef"/> renames.</summary>
/// <param name="NewName">The name that is used now, or the last one if no such def exists.</param>
/// <param name="Exists">Whether there is a def named <paramref name="NewName"/>.</param>
/// <param name="IsRemoved">
/// Whether to load nothing, without an error, since there is no such def.
/// </param>
/// <param name="ModPackageId">The mod with the first of the renames, if known.</param>
internal sealed record DefMigration(
    string NewName,
    bool Exists,
    bool IsRemoved,
    string? ModPackageId
);

/// <summary>The renames of all <see cref="MigrationDef"/>s, for fast lookups.</summary>
internal sealed class MigrationTable
{
    private sealed record OwnedDefRename(DefRename Rename, string? ModPackageId);

    /// <summary>The renames of the loaded defs, which are collected when first needed.</summary>
    internal static MigrationTable Current
    {
        get => field ??= new MigrationTable(DefDatabase<MigrationDef>.AllDefs);
        private set;
    }

    /// <summary>Has the renames collected again, because the defs have changed.</summary>
    internal static void Invalidate() => Current = null!;

    // By name first, since most names in a save have no rename.
    private readonly Dictionary<string, Dictionary<Type, OwnedDefRename>> _defRenames = [];
    private readonly Dictionary<
        string,
        List<(Type? BaseType, TypeReplacement Replacement)>
    > _classRenames = [];

    internal MigrationTable(IEnumerable<MigrationDef> defs)
    {
        // The sort is stable, so of those with the same priority, the last one overwrites the others.
        foreach (var def in defs.OrderBy(def => def.priority))
        {
            var modPackageId = def.modContentPack?.PackageId;
            foreach (var rename in def.defRenames.Where(rename => rename.IsValid))
            {
                if (!_defRenames.TryGetValue(rename.original!, out var byType))
                {
                    _defRenames[rename.original!] = byType = [];
                }
                byType[DatabaseTypeOf(rename.defType!)] = new OwnedDefRename(rename, modPackageId);
            }
            foreach (var rename in def.classRenames.Where(rename => rename.IsValid))
            {
                if (!_classRenames.TryGetValue(rename.original!, out var byBaseType))
                {
                    _classRenames[rename.original!] = byBaseType = [];
                }
                _ = byBaseType.RemoveAll(entry => entry.BaseType == rename.baseType);
                byBaseType.Add(
                    (rename.baseType, new TypeReplacement(rename.replacement!, modPackageId))
                );
            }
        }
    }

    /// <summary>
    /// The type whose <see cref="DefDatabase{T}"/> has the defs of <paramref name="defType"/>: its
    /// topmost base type that isn't abstract.
    /// </summary>
    internal static Type DatabaseTypeOf(Type defType)
    {
        var databaseType = defType;
        for (var type = defType.BaseType; type != null && type != typeof(Def); type = type.BaseType)
        {
            if (!type.IsAbstract)
            {
                databaseType = type;
            }
        }
        return databaseType;
    }

    /// <summary>
    /// Finds out what became of a def, or returns <see langword="null"/> if it still exists or isn't
    /// renamed.
    /// </summary>
    internal DefMigration? MigrateDef(Type defType, string defName)
    {
        if (!_defRenames.ContainsKey(defName))
        {
            return null;
        }

        var databaseType = DatabaseTypeOf(defType);
        bool Exists(string name)
        {
            return GenDefDatabase.GetDefSilentFail(
                    databaseType,
                    name,
                    specialCaseForSoundDefs: false
                ) != null;
        }
        var renames = RenameChain.Follow(
            defName,
            name =>
                _defRenames.TryGetValue(name, out var byType)
                && byType.TryGetValue(databaseType, out var rename)
                    ? rename
                    : null,
            rename => rename.Rename.replacement!,
            Exists
        );
        if (renames.Count == 0)
        {
            return null;
        }

        var newName = renames[^1].Rename.replacement!;
        var exists = Exists(newName);
        return new DefMigration(
            newName,
            exists,
            !exists && renames.Any(rename => rename.Rename.removeIfMissing),
            renames[0].ModPackageId
        );
    }

    /// <summary>
    /// The replacement of a class that is loaded as a <paramref name="baseType"/>, if it is renamed.
    /// </summary>
    internal TypeReplacement? FindClass(Type baseType, string className)
    {
        if (!_classRenames.TryGetValue(className, out var byBaseType))
        {
            return null;
        }

        TypeReplacement? forAnyType = null;
        foreach (var (type, replacement) in byBaseType)
        {
            if (type == baseType)
            {
                return replacement;
            }
            if (type == null)
            {
                forAnyType = replacement;
            }
        }
        return forAnyType;
    }
}
