// VersionCheck.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

using System.Diagnostics.CodeAnalysis;

namespace ilyvion.Laboratory;

[SinceVersion(0, 5, 0)]
public static class VersionCheck
{
    /// <summary>
    /// Parses a mod's version, ignoring a pre-release suffix: 1.2.0-beta.1 counts as 1.2.0.
    /// </summary>
    internal static bool TryParseModVersion(
        string? modVersion,
        [NotNullWhen(true)] out Version? version
    ) => Version.TryParse(modVersion?.Split('-')[0], out version);

    /// <summary>
    /// Gets the version of an installed mod.
    /// </summary>
    /// <param name="mod">The mod to get the version of.</param>
    /// <param name="version">The version, without a pre-release suffix.</param>
    /// <param name="versionText">
    /// The version as the mod gives it, even if it can't be parsed; <see langword="null"/> if it
    /// isn't known.
    /// </param>
    /// <returns>Whether the version is known and can be parsed.</returns>
    internal static bool TryGetVersionOf(
        ModMetaData mod,
        [NotNullWhen(true)] out Version? version,
        [NotNullWhen(true)] out string? versionText
    ) => TryResolveModVersion(mod.PackageIdNonUnique,
#if v1_3
            // ModMetaData.ModVersion doesn't exist prior to 1.4.
            null,
#else
            mod.ModVersion,
#endif
            out version, out versionText);

    /// <summary>
    /// <see cref="TryGetVersionOf"/> for a mod with the given package id and version, where a
    /// <paramref name="modVersion"/> of <see langword="null"/> means that the game doesn't know the
    /// version. ilyvion's Laboratory's own version is known even then.
    /// </summary>
    internal static bool TryResolveModVersion(
        string packageId,
        string? modVersion,
        [NotNullWhen(true)] out Version? version,
        [NotNullWhen(true)] out string? versionText
    )
    {
        if (
            modVersion == null
            && string.Equals(packageId, OurModId, StringComparison.OrdinalIgnoreCase)
        )
        {
            version = OurVersion;
            versionText = version.ToString();
            return true;
        }

        versionText = modVersion;
        return TryParseModVersion(modVersion, out version) && versionText != null;
    }

    /// <summary>
    /// Whether <paramref name="version"/> is older than <paramref name="requiredVersion"/>, with
    /// the components <paramref name="version"/> lacks counting as 0: 1.2 isn't older than 1.2.0.
    /// </summary>
    internal static bool IsOlderThanRequired(Version version, Version requiredVersion) =>
        new Version(
            version.Major,
            version.Minor,
            Math.Max(version.Build, 0),
            Math.Max(version.Revision, 0)
        ) < requiredVersion;

    /// <summary>
    /// Whether <paramref name="version"/> is newer than <paramref name="maxVersion"/>, comparing
    /// only the components <paramref name="maxVersion"/> has: 1.2.3 isn't newer than 1.2.
    /// </summary>
    internal static bool IsNewerThanMax(Version version, Version maxVersion)
    {
        var comparable =
            maxVersion.Build < 0 ? new Version(version.Major, version.Minor)
            : maxVersion.Revision < 0
                ? new Version(version.Major, version.Minor, Math.Max(version.Build, 0))
            : new Version(
                version.Major,
                version.Minor,
                Math.Max(version.Build, 0),
                Math.Max(version.Revision, 0)
            );
        return comparable > maxVersion;
    }

    /// <summary>
    /// The one of two required versions that accepts the fewest versions, where
    /// <see langword="null"/> accepts all of them.
    /// </summary>
    internal static Version? StrictestMin(Version? first, Version? second) =>
        first == null || (second != null && second > first) ? second : first;

    /// <summary>
    /// The one of two maximum versions that accepts the fewest versions, where
    /// <see langword="null"/> accepts all of them. 1.2.0 is stricter than 1.2, which accepts every
    /// 1.2.x.
    /// </summary>
    internal static Version? StrictestMax(Version? first, Version? second)
    {
        return first == null || (second != null && NewestAccepted(second) < NewestAccepted(first))
            ? second
            : first;

        static Version NewestAccepted(Version max)
        {
            return new Version(
                max.Major,
                max.Minor,
                max.Build < 0 ? int.MaxValue : max.Build,
                max.Revision < 0 ? int.MaxValue : max.Revision
            );
        }
    }

    [SinceVersion(0, 5, 0)]
    public static bool IsAtLeastVersion(Version requiredVersion) => OurVersion >= requiredVersion;

    [SinceVersion(0, 5, 0)]
    public static Version OurVersion =>
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0);

    /// <summary>
    /// The package ID ilyvion's Laboratory itself is published under, i.e. the default a
    /// <see cref="VersionCheckDef"/> checks against when no other mod is specified.
    /// </summary>
    [SinceVersion(0, 23, 0)]
    public const string OurModId = "ilyvion.laboratory";
}
