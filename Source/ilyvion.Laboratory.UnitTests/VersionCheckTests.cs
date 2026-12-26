// VersionCheckTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class VersionCheckTests
{
    // Regression guard: IsAtLeastVersion used > instead of >=, so checking a
    // dependency against the exact version currently loaded reported it as too old.
    [Fact]
    public static void IsAtLeastVersionIsTrueForExactVersionMatch()
    {
        var result = VersionCheck.IsAtLeastVersion(VersionCheck.OurVersion);

        Assert.True(result);
    }

    [Fact]
    public static void IsAtLeastVersionIsTrueForOlderRequiredVersion()
    {
        var older = new Version(0, 0, 0, 0);

        var result = VersionCheck.IsAtLeastVersion(older);

        Assert.True(result);
    }

    [Fact]
    public static void IsAtLeastVersionIsFalseForNewerRequiredVersion()
    {
        var newer = new Version(
            VersionCheck.OurVersion.Major,
            VersionCheck.OurVersion.Minor,
            VersionCheck.OurVersion.Build,
            VersionCheck.OurVersion.Revision + 1
        );

        var result = VersionCheck.IsAtLeastVersion(newer);

        Assert.False(result);
    }

    [Theory]
    [InlineData("1.2", "1.2", false)]
    [InlineData("1.2.9", "1.2", false)]
    [InlineData("1.3", "1.2", true)]
    [InlineData("2.0", "1.2", true)]
    [InlineData("1.2", "1.2.0", false)]
    [InlineData("1.2.3.4", "1.2.3", false)]
    [InlineData("1.2.4", "1.2.3", true)]
    [InlineData("1.2.3.5", "1.2.3.4", true)]
    public static void MaxVersionOnlyLimitsTheComponentsItHas(
        string version,
        string max,
        bool expected
    ) =>
        Assert.Equal(expected, VersionCheck.IsNewerThanMax(new Version(version), new Version(max)));

    private static Version? Parse(string? version) => version == null ? null : new Version(version);

    [Theory]
    [InlineData(null, null, null)]
    [InlineData("1.2", null, "1.2")]
    [InlineData("1.2", "1.3", "1.3")]
    [InlineData("1.2", "1.2.1", "1.2.1")]
    public static void TheHighestRequiredVersionIsTheStrictest(
        string? first,
        string? second,
        string? expected
    )
    {
        Assert.Equal(Parse(expected), VersionCheck.StrictestMin(Parse(first), Parse(second)));
        Assert.Equal(Parse(expected), VersionCheck.StrictestMin(Parse(second), Parse(first)));
    }

    // 1.2 accepts every 1.2.x, so it is less strict than 1.2.9.
    [Theory]
    [InlineData(null, null, null)]
    [InlineData("1.2", null, "1.2")]
    [InlineData("1.2", "1.3", "1.2")]
    [InlineData("1.2", "1.2.9", "1.2.9")]
    [InlineData("1.2.3", "1.2.3.4", "1.2.3.4")]
    public static void TheMaxVersionThatAcceptsTheFewestIsTheStrictest(
        string? first,
        string? second,
        string? expected
    )
    {
        Assert.Equal(Parse(expected), VersionCheck.StrictestMax(Parse(first), Parse(second)));
        Assert.Equal(Parse(expected), VersionCheck.StrictestMax(Parse(second), Parse(first)));
    }

    [Theory]
    [InlineData("1.2.3", "1.2.3")]
    [InlineData("1.2.0-beta.1", "1.2.0")]
    public static void ModVersionIsParsedAndKeptAsText(string modVersion, string expected)
    {
        var known = VersionCheck.TryResolveModVersion(
            "some.mod",
            modVersion,
            out var version,
            out var versionText
        );

        Assert.True(known);
        Assert.Equal(new Version(expected), version);
        Assert.Equal(modVersion, versionText);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-version")]
    public static void MissingOrUnparseableModVersionIsNotKnown(string? modVersion)
    {
        var known = VersionCheck.TryResolveModVersion(
            "some.mod",
            modVersion,
            out var version,
            out var versionText
        );

        Assert.False(known);
        Assert.Null(version);
        Assert.Equal(modVersion, versionText);
    }

    // The game doesn't give any mod's version on RimWorld 1.3.
    [Theory]
    [InlineData("ilyvion.laboratory")]
    [InlineData("ilyvion.Laboratory")]
    public static void OurOwnVersionIsKnownWhenTheGameDoesNotGiveIt(string packageId)
    {
        var known = VersionCheck.TryResolveModVersion(
            packageId,
            null,
            out var version,
            out var versionText
        );

        Assert.True(known);
        Assert.Equal(VersionCheck.OurVersion, version);
        Assert.Equal(VersionCheck.OurVersion.ToString(), versionText);
    }

    [Fact]
    public static void OurOwnVersionIsTheOneTheGameGives()
    {
        _ = VersionCheck.TryResolveModVersion(
            VersionCheck.OurModId,
            "0.1.0",
            out var version,
            out _
        );

        Assert.Equal(new Version(0, 1, 0), version);
    }
}
