// RenameChainTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class RenameChainTests
{
    private static string Follow(string name, string[] existing, params string[] renames)
    {
        var newNames = renames
            .Select(rename => rename.Split('>'))
            .ToDictionary(parts => parts[0], parts => parts[1]);
        return string.Join(
            ",",
            RenameChain.Follow(
                name,
                old => newNames.TryGetValue(old, out var newName) ? newName : null,
                newName => newName,
                existing.Contains
            )
        );
    }

    [Fact]
    public void ANameThatExistsIsKept() => Assert.Equal("", Follow("A", ["A", "B"], "A>B"));

    [Fact]
    public void ANameWithoutARenameIsKept() => Assert.Equal("", Follow("X", ["B"], "A>B"));

    [Fact]
    public void RenamesAreFollowedToTheFirstNameThatExists()
    {
        Assert.Equal("B,C", Follow("A", ["C", "D"], "A>B", "B>C", "C>D"));
        Assert.Equal("B", Follow("A", ["B", "C"], "A>B", "B>C"));
    }

    [Fact]
    public void WithoutANameThatExistsAllRenamesAreFollowed() =>
        Assert.Equal("B,C", Follow("A", [], "A>B", "B>C"));

    [Fact]
    public void RenamesInACircleEnd()
    {
        Assert.Equal("B", Follow("A", [], "A>B", "B>A"));
        Assert.Equal("", Follow("A", [], "A>A"));
    }
}
