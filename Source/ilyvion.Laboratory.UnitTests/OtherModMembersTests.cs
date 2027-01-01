// OtherModMembersTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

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
            $"Other mod: {TraderName} has no method named Trade(int, List<string>)",
            Assert
                .Throws<MissingMethodException>(() =>
                    _members.RequireMethod(
                        typeof(Trader),
                        "Trade",
                        [typeof(int), typeof(List<string>)]
                    )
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

    [Fact]
    public void ExpectedMembersThatExistAreReturned() =>
        _members.Bind(members =>
        {
            var type = members.ExpectType("Other.Missing", TraderName);
            Assert.Equal(typeof(Trader), type);
            Assert.Equal(
                typeof(string),
                members
                    .ExpectMethod(type, "Trade", [typeof(string)])
                    ?.GetParameters()
                    .Single()
                    .ParameterType
            );
            Assert.Equal("_sold", members.ExpectField(type, "_sold")?.Name);
            Assert.Equal("BasePrice", members.ExpectProperty(type, "BasePrice")?.Name);
        });

    [Fact]
    public void AllMissingExpectedMembersAreReportedTogether()
    {
        var reachedEnd = false;

        var exception = Assert.Throws<MissingMemberException>(() =>
            _members.Bind(members =>
            {
                Assert.Null(members.ExpectType("Other.Trader", "Other.OldTrader"));
                Assert.Null(members.ExpectMethod(typeof(Trader), "Sell"));
                Assert.Null(members.ExpectMethod(typeof(Trader), "Trade"));
                Assert.Null(members.ExpectField(typeof(Trader), "stock"));
                Assert.NotNull(members.ExpectField(typeof(Trader), "_sold"));
                Assert.Null(members.ExpectProperty(typeof(Trader), "Stock"));
                Assert.Null(members.ExpectProperty(typeof(Trader), "Stock"));
                reachedEnd = true;
            })
        );

        Assert.True(reachedEnd);
        Assert.Null(exception.InnerException);
        Assert.Equal(
            [
                "Other mod has no type named Other.Trader or Other.OldTrader",
                $"Other mod: {TraderName} has no method named Sell",
                $"Other mod: {TraderName} has more than one method named Trade",
                $"Other mod: {TraderName} has no field named stock",
                $"Other mod: {TraderName} has no property named Stock",
            ],
            exception.Message.Split('\n')
        );
    }

    [Fact]
    public void OfAMissingTypeOnlyTheTypeIsReported()
    {
        var exception = Assert.Throws<MissingMemberException>(() =>
            _members.Bind(members =>
            {
                var type = members.ExpectType("Other.Trader");
                Assert.Null(members.ExpectMethod(type, "Sell"));
                Assert.Null(members.ExpectField(type, "stock"));
                Assert.Null(members.ExpectProperty(type, "Stock"));
            })
        );

        Assert.Equal("Other mod has no type named Other.Trader", exception.Message);
    }

    // The integration would otherwise be active without the member.
    [Fact]
    public void ANullTypeThatNoLookupReturnedIsAnError() =>
        Assert.Throws<ArgumentNullException>(() =>
            _members.Bind(members => _ = members.ExpectMethod(null, "Sell"))
        );

    [Fact]
    public void AnExceptionAfterAMissingMemberDoesNotHideTheMember()
    {
        var thrown = new InvalidOperationException("Failed later");

        var exception = Assert.Throws<MissingMemberException>(() =>
            _members.Bind(members =>
            {
                _ = members.ExpectField(typeof(Trader), "stock");
                throw thrown;
            })
        );

        Assert.Equal($"Other mod: {TraderName} has no field named stock", exception.Message);
        Assert.Same(thrown, exception.InnerException);
    }

    [Fact]
    public void AnExceptionWithNothingMissingIsPassedOnAsItIs()
    {
        var thrown = new InvalidOperationException("Failed");

        Assert.Same(
            thrown,
            Assert.Throws<InvalidOperationException>(() => _members.Bind(_ => throw thrown))
        );
    }
}
