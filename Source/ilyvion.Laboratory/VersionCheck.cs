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
