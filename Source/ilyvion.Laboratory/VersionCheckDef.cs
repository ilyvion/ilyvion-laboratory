// VersionCheckDef.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

[SinceVersion(0, 8, 0)]
public class VersionCheckDef : Def
{
    [SinceVersion(0, 8, 0)]
    public int majorVersion = -1;

    [SinceVersion(0, 8, 0)]
    public int minorVersion = -1;

    /// <summary>
    /// The build (third) component of the required version. Leave unset to only require a
    /// specific major/minor version.
    /// </summary>
    [SinceVersion(0, 23, 0)]
    public int? buildVersion;

    /// <summary>
    /// The revision (fourth) component of the required version. Only used when
    /// <see cref="buildVersion"/> is also set.
    /// </summary>
    [SinceVersion(0, 23, 0)]
    public int? revisionVersion;

    /// <summary>
    /// The newest version that works, such as 1.2 or 1.2.3. Components that are left out accept
    /// anything: 1.2 accepts every 1.2.x. Leave unset to accept every newer version. When this is
    /// set, <see cref="majorVersion"/> and <see cref="minorVersion"/> can both be left out to not
    /// require a minimum version.
    /// </summary>
    [SinceVersion(0, 34, 0)]
    public string? maxVersion;

    [SinceVersion(0, 8, 0)]
    public string? modName;

    /// <summary>
    /// The package ID of the mod whose version this def checks. Defaults to
    /// <see cref="VersionCheck.OurModId"/> (ilyvion's Laboratory itself). The player is also warned
    /// if that mod isn't active, unless the About.xml of the mod with this def lists it as a
    /// dependency with an alternative that is active. For a mod that is optional, set
    /// <see cref="optional"/>.
    /// </summary>
    [SinceVersion(0, 23, 0)]
    public string modId = VersionCheck.OurModId;

    /// <summary>
    /// Whether the mod with this def also works without the mod it checks. If so, the version is
    /// only checked while that mod is active, and this def doesn't warn the player when it isn't.
    /// </summary>
    [SinceVersion(0, 36, 0)]
    public bool optional;

    /// <summary>
    /// The minimum version required, built from <see cref="majorVersion"/>,
    /// <see cref="minorVersion"/>, and, if set, <see cref="buildVersion"/> and
    /// <see cref="revisionVersion"/>.
    /// </summary>
    internal Version RequiredVersion =>
        buildVersion is { } build
            ? revisionVersion is { } revision
                ? new Version(majorVersion, minorVersion, build, revision)
                : new Version(majorVersion, minorVersion, build)
            : new Version(majorVersion, minorVersion);

    internal bool HasRequiredVersion => majorVersion != -1 && minorVersion != -1;

    /// <summary>
    /// <see cref="maxVersion"/>, or <see langword="null"/> if it is unset or not a version.
    /// </summary>
    internal Version? ParsedMaxVersion =>
        Version.TryParse(maxVersion, out var version) ? version : null;

    public override IEnumerable<string> ConfigErrors()
    {
        foreach (var item in base.ConfigErrors())
        {
            yield return item;
        }

        var hasOnlyMaxVersion = maxVersion != null && majorVersion == -1 && minorVersion == -1;

        if (majorVersion == -1 && !hasOnlyMaxVersion)
        {
            yield return $"{nameof(majorVersion)} is not set";
        }

        if (minorVersion == -1 && !hasOnlyMaxVersion)
        {
            yield return $"{nameof(minorVersion)} is not set";
        }

        if (revisionVersion.HasValue && !buildVersion.HasValue)
        {
            yield return $"{nameof(revisionVersion)} is set without {nameof(buildVersion)}; "
                + $"{nameof(revisionVersion)} is ignored unless {nameof(buildVersion)} is also set";
        }

        if (maxVersion != null && ParsedMaxVersion == null)
        {
            yield return $"{nameof(maxVersion)} ('{maxVersion}') is not a version, such as 1.2 or "
                + "1.2.3; it is ignored";
        }

        if (
            HasRequiredVersion
            && ParsedMaxVersion is { } max
            && VersionCheck.IsNewerThanMax(RequiredVersion, max)
        )
        {
            yield return $"{nameof(maxVersion)} ({max}) is lower than the required version "
                + $"({RequiredVersion}), so no version is accepted";
        }

        if (modName == null)
        {
            yield return $"{nameof(modName)} is not set";
        }

        if (string.IsNullOrEmpty(modId))
        {
            yield return $"{nameof(modId)} is not set";
        }
    }
}
