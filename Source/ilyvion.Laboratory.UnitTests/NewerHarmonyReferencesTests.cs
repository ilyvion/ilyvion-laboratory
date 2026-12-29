// NewerHarmonyReferencesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class NewerHarmonyReferencesTests
{
    private static readonly ReportedMod _mod = new("Some mod", "author.some", "1.0");

    private static HealthReportSection CreateSection(params string[] references) =>
        NewerHarmonyReferences.CreateSection(
            new Version(2, 4, 3, 0),
            [(_mod, references.Select(reference => new AssemblyName(reference)))]
        );

    [Theory]
    [InlineData("0Harmony, Version=2.4.3.0")]
    [InlineData("0Harmony, Version=2.3.6.0")]
    [InlineData("0Harmony, Version=1.2.0.1")]
    [InlineData("0Harmony")]
    [InlineData("OtherLibrary, Version=9.0.0.0")]
    public void AModWithoutAReferenceToANewerHarmonyIsNotListed(string reference) =>
        Assert.Empty(CreateSection(reference).Items);

    [Fact]
    public void AModWithoutReferencesIsNotListed() => Assert.Empty(CreateSection().Items);

    [Fact]
    public void AModIsListedOnceWithTheNewestHarmonyOfItsAssemblies()
    {
        var section = CreateSection(
            "0Harmony, Version=2.4.4.0",
            "0Harmony, Version=3.0.0.0",
            "OtherLibrary, Version=9.0.0.0",
            "0Harmony, Version=2.2.2.0"
        );

        Assert.Equal(["Some mod [author.some]: Harmony 3.0.0.0"], section.Items);
        Assert.Contains("newer Harmony than 2.4.3.0", section.Title, StringComparison.Ordinal);
    }
}
