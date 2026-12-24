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
}
