// OtherModMembersTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UnitTests;

public sealed class OtherModMembersTests
{
    private const string TraderName = "ilyvion.Laboratory.UnitTests.OtherModMembersTests+Trader";

    private class TraderBase
    {
        private static int _sold;

        protected static int BasePrice => 1;

        protected static int PriceOf(int count) => BasePrice * (_sold += count);
    }

    private sealed class Trader : TraderBase
    {
        internal static void Trade(int count) => _ = count;

        internal static void Trade(string name) => _ = name;
    }

    private readonly OtherModMembers _members = new(
        "Other mod",
        [typeof(OtherModMembers).Assembly, typeof(OtherModMembersTests).Assembly]
    );

    [Fact]
    public void ATypeIsFoundInAnyOfTheModsAssemblies()
    {
        Assert.Equal(typeof(Trader), _members.RequireType(TraderName));
        Assert.Equal(
            typeof(OtherModMembers),
            _members.RequireType("ilyvion.Laboratory.OtherModMembers")
        );
    }

    [Fact]
    public void ATypeOutsideOfTheModsAssembliesIsNotFound() =>
        Assert.Throws<TypeLoadException>(() => _members.RequireType("System.String"));

    [Fact]
    public void TheFirstNameThatExistsIsUsed() =>
        Assert.Equal(
            typeof(Trader),
            _members.RequireType("Other.Missing", TraderName, TraderName + "Base")
        );

    [Fact]
    public void AMissingTypeIsReportedWithAllOfItsNames()
    {
        var exception = Assert.Throws<TypeLoadException>(() =>
            _members.RequireType("Other.Trader", "Other.OldTrader")
        );

        Assert.Equal(
            "Other mod has no type named Other.Trader or Other.OldTrader",
            exception.Message
        );
    }

    [Fact]
    public void NonPublicMembersOfABaseTypeAreFound()
    {
        Assert.Equal("PriceOf", _members.RequireMethod(typeof(Trader), "PriceOf").Name);
        Assert.Equal("_sold", _members.RequireField(typeof(Trader), "_sold").Name);
        Assert.Equal("BasePrice", _members.RequireProperty(typeof(Trader), "BasePrice").Name);
    }

    [Fact]
    public void TheParametersTellOverloadsApart()
    {
        var method = _members.RequireMethod(typeof(Trader), "Trade", [typeof(string)]);

        Assert.Equal(typeof(string), Assert.Single(method.GetParameters()).ParameterType);
        _ = Assert.Throws<AmbiguousMatchException>(() =>
            _members.RequireMethod(typeof(Trader), "Trade")
        );
    }

    [Fact]
    public void AMissingMemberIsReportedWithTheModAndTheType()
    {
        Assert.Equal(
            $"Other mod: {TraderName} has no method named Sell",
            Assert
                .Throws<MissingMethodException>(() =>
                    _members.RequireMethod(typeof(Trader), "Sell")
                )
                .Message
        );
        Assert.Equal(
            $"Other mod: {TraderName} has no method named Trade(Int32, String)",
            Assert
                .Throws<MissingMethodException>(() =>
                    _members.RequireMethod(typeof(Trader), "Trade", [typeof(int), typeof(string)])
                )
                .Message
        );
        Assert.Equal(
            $"Other mod: {TraderName} has no field named stock",
            Assert
                .Throws<MissingFieldException>(() => _members.RequireField(typeof(Trader), "stock"))
                .Message
        );
        Assert.Equal(
            $"Other mod: {TraderName} has no property named Stock",
            Assert
                .Throws<MissingMemberException>(() =>
                    _members.RequireProperty(typeof(Trader), "Stock")
                )
                .Message
        );
    }
}
