using System.Diagnostics.CodeAnalysis;
using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// An active mod whose version is older or newer than another mod's
/// <see cref="VersionCheckDef"/> accepts.
/// </summary>
/// <remarks>
/// <see cref="RequiringMod"/> is <see langword="null"/> if it isn't known which mod the def is from.
/// <see cref="Limit"/> is the oldest or, if <see cref="IsTooNew"/>, the newest accepted version.
/// </remarks>
internal sealed record VersionMismatch(
    string RequiringModName,
    ModMetaData? RequiringMod,
    ModMetaData TargetMod,
    Version Limit,
    string ActualVersion,
    bool IsTooNew
)
{
    /// <summary>
    /// Identifies this mismatch in the settings. It is different once either version changes.
    /// </summary>
    internal string AcknowledgementKey =>
        string.Join(
            "|",
            RequiringModName,
            TargetMod.PackageIdNonUnique,
            IsTooNew ? "max" : "min",
            Limit.ToString(),
            ActualVersion
        );

    /// <summary>
    /// The mismatches of <paramref name="defs"/>, with only the strictest limit for each pair of
    /// mods.
    /// </summary>
    internal static List<VersionMismatch> FindAll(IEnumerable<VersionCheckDef> defs)
    {
        var mismatches =
            new Dictionary<(string ModName, string TargetModId, bool IsTooNew), VersionMismatch>();

        foreach (var def in defs)
        {
            var maxVersion = def.ParsedMaxVersion;
            if (def.modName == null || (!def.HasRequiredVersion && maxVersion == null))
            {
                continue;
            }

            var targetMod = FindActiveMod(def.modId);
            if (
                targetMod == null
                || !TryGetVersion(def, targetMod, out var version, out var versionText)
            )
            {
                continue;
            }

            if (def.HasRequiredVersion && version < def.RequiredVersion)
            {
                Add(def.RequiredVersion, isTooNew: false);
            }
            if (maxVersion != null && VersionCheck.IsNewerThanMax(version, maxVersion))
            {
                Add(maxVersion, isTooNew: true);
            }

            void Add(Version limit, bool isTooNew)
            {
                var key = (def.modName, targetMod.PackageIdNonUnique, isTooNew);
                if (mismatches.TryGetValue(key, out var existing))
                {
                    Laboratory.Logger.LogWarning(
                        $"Multiple VersionCheckDefs present for mod '{def.modName}' that check the "
                            + $"version of mod '{def.modId}'; keeping the "
                            + (isTooNew ? "lowest maximum version." : "highest requested version.")
                    );
                    if (isTooNew ? existing.Limit <= limit : existing.Limit >= limit)
                    {
                        return;
                    }
                }
                mismatches[key] = new VersionMismatch(
                    def.modName,
                    def.modContentPack?.ModMetaData,
                    targetMod,
                    limit,
                    versionText,
                    isTooNew
                );
            }
        }

        return [.. mismatches.Values];
    }

    /// <summary>
    /// Matches on <see cref="ModMetaData.PackageIdNonUnique"/>, which lacks the <c>_steam</c>
    /// postfix a Workshop copy's package id gets when a local copy of the mod is also installed.
    /// </summary>
    private static ModMetaData? FindActiveMod(string modId) =>
        ModsConfig.ActiveModsInLoadOrder.FirstOrDefault(mod =>
            string.Equals(mod.PackageIdNonUnique, modId, StringComparison.OrdinalIgnoreCase)
        );

    // Verse.ModMetaData.ModVersion doesn't exist prior to 1.4, so under 1.3 only our own version
    // is known.
    private static bool TryGetVersion(
        VersionCheckDef def,
        ModMetaData targetMod,
        [NotNullWhen(true)] out Version? version,
        [NotNullWhen(true)] out string? versionText
    )
    {
#if v1_3
        if (targetMod.PackageIdNonUnique == VersionCheck.OurModId)
        {
            version = VersionCheck.OurVersion;
            versionText = version.ToString();
            return true;
        }

        Laboratory.Logger.LogWarning(
            $"VersionCheckDef '{def.defName}' (from '{def.modName}') checks the version of "
                + $"mod '{def.modId}', but checking the version of another mod isn't supported "
                + "on RimWorld 1.3; skipping this version check."
        );
        version = null;
        versionText = null;
        return false;
#else
        versionText = targetMod.ModVersion;
        if (VersionCheck.TryParseModVersion(versionText, out version))
        {
            return true;
        }

        Laboratory.Logger.LogWarning(
            $"VersionCheckDef '{def.defName}' (from '{def.modName}') checks the version "
                + $"of mod '{def.modId}', but that mod's version ('{versionText}') "
                + "isn't a parseable version; skipping this version check."
        );
        return false;
#endif
    }
}
