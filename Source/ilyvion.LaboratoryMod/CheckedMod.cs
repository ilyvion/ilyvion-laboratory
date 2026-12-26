// CheckedMod.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// A mod whose version another mod's <see cref="VersionCheckDef"/> checks.
/// </summary>
/// <param name="PackageId">The package id, in lower case and without a postfix.</param>
/// <param name="Name">The mod's name, or its package id if the name isn't known.</param>
/// <param name="Installed">The mod, or <see langword="null"/> if it isn't installed.</param>
/// <param name="IsActive">Whether the mod is active.</param>
/// <param name="Dependency">
/// What the mod with the version check says about the mod in its About.xml, if anything.
/// </param>
internal sealed record CheckedMod(
    string PackageId,
    string Name,
    ModMetaData? Installed,
    bool IsActive,
    ModDependency? Dependency
)
{
    internal static CheckedMod Active(ModMetaData mod) =>
        new(mod.PackageIdNonUnique, mod.Name, mod, IsActive: true, Dependency: null);

    /// <summary>
    /// Finds the mod that <paramref name="def"/> checks, whether it is active or not. Returns
    /// <see langword="null"/> if the def names no mod, or if the mod isn't active but an alternative
    /// to it is, according to the About.xml of the mod that has the def.
    /// </summary>
    internal static CheckedMod? Find(VersionCheckDef def)
    {
        if (def.modId.NullOrEmpty())
        {
            return null;
        }
        if (Utils.FindActiveMod(def.modId) is { } activeMod)
        {
            return Active(activeMod);
        }

        var dependency = def.modContentPack?.ModMetaData?.Dependencies?.FirstOrDefault(d =>
            IsCheckedMod(d.packageId)
        );
        if (dependency is { IsSatisfied: true })
        {
            return null;
        }

        var installed = ModLister.AllInstalledMods.FirstOrDefault(mod =>
            IsCheckedMod(mod.PackageIdNonUnique)
        );
        var name = installed?.Name ?? dependency?.displayName;
        return new CheckedMod(
#pragma warning disable CA1308 // The game's own package ids are in lower case.
            def.modId.ToLowerInvariant(),
#pragma warning restore CA1308
            name.NullOrEmpty() ? def.modId : name!,
            installed,
            IsActive: false,
            dependency
        );

        bool IsCheckedMod(string? packageId)
        {
            return string.Equals(packageId, def.modId, StringComparison.OrdinalIgnoreCase);
        }
    }
}
