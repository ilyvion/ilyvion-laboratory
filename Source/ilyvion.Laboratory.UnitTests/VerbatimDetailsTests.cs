// VerbatimDetailsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public class VerbatimDetailsTests
{
    private readonly VerbatimDetails _details = new();

    [Fact]
    public void DetailsTakeThePlaceOfTheirPlaceholdersInAnyOrder()
    {
        var first = _details.Add("first");
        var second = _details.Add("second");

        Assert.Equal("second: first, second", _details.InsertInto($"{second}: {first}, {second}"));
    }

    [Fact]
    public void PlaceholdersHaveNoLettersThatCouldBeCapitalized() =>
        Assert.DoesNotContain(_details.Add("detail"), char.IsLetter);

    // The game capitalizes the first letter or digit after a colon or line break.
    [Fact]
    public void PlaceholdersHaveADigitSoThatWhatFollowsIsNotCapitalized() =>
        Assert.Contains(_details.Add("detail"), char.IsDigit);

    [Fact]
    public void ADetailThatLooksLikeAPlaceholderStaysAsItIs()
    {
        var other = _details.Add("other");
        var lookalike = _details.Add($"$1 {{0}} {other}");

        Assert.Equal($"$1 {{0}} {other}", _details.InsertInto(lookalike));
    }

    [Fact]
    public void AnUnknownPlaceholderStaysAsItIs()
    {
        var unknown = new VerbatimDetails().Add("detail");

        Assert.Equal(unknown, _details.InsertInto(unknown));
    }

    [Fact]
    public void AMissingDetailIsEmpty() =>
        Assert.Equal("()", _details.InsertInto($"({_details.Add(null)})"));
}
