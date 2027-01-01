// TickDurationTests.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

using System.Xml;

namespace ilyvion.Laboratory.UnitTests;

public sealed class TickDurationTests : IDisposable
{
    private readonly List<string> _errors = [];

    public TickDurationTests()
    {
        Logger.ErrorOutput = _errors.Add;
    }

    public void Dispose() => Logger.ResetOutputs();

    private static XmlNode Parse(string xml)
    {
        var defs = new XmlDocument().CreateElement("Defs");
        defs.InnerXml = xml;
        return defs.FirstChild!;
    }

    private static TickDuration Load(XmlNode node)
    {
        var duration = new TickDuration();
        duration.LoadDataFromXmlCustom(node);
        return duration;
    }

    [Theory]
    [InlineData("1y", 3600000)]
    [InlineData("1d", 60000)]
    [InlineData("1h", 2500)]
    [InlineData("1s", 60)]
    [InlineData("2d 6h", 135000)]
    [InlineData("2d6h", 135000)]
    [InlineData("6h 2d", 135000)]
    [InlineData(" 2 D\n 6 H ", 135000)]
    [InlineData("1y 2d 3h 4s", 3727740)]
    [InlineData("1.5d", 90000)]
    [InlineData("0.1h 0.5s", 280)]
    [InlineData("0.001h", 3)]
    public void UnitsAreAddedUpToWholeTicks(string text, int expected)
    {
        Assert.True(TickDuration.TryParse(text, out var ticks));
        Assert.Equal(expected, ticks);
    }

    [Theory]
    [InlineData("135000", 135000)]
    [InlineData(" 135000 ", 135000)]
    [InlineData("0", 0)]
    [InlineData("-1", -1)]
    [InlineData("60,000", 60000)]
    [InlineData("6e4", 60000)]
    [InlineData("2500.9", 2500)]
    [InlineData("-2500.9", -2500)]
    public void ANumberWithoutAUnitIsReadLikeAnIntField(string text, int expected)
    {
        Assert.True(TickDuration.TryParse(text, out var ticks));
        Assert.Equal(expected, ticks);
    }

    [Theory]
    [InlineData("")]
    [InlineData("d")]
    [InlineData("2x")]
    [InlineData("30m")]
    [InlineData("2d 6")]
    [InlineData("6 2d")]
    [InlineData("2d 3d")]
    [InlineData("2d, 6h")]
    [InlineData("-2d")]
    [InlineData("1,5d")]
    [InlineData(".d")]
    [InlineData("NaN")]
    [InlineData("3000000000")]
    [InlineData("597y")]
    public void OtherTextIsRefused(string text)
    {
        Assert.False(TickDuration.TryParse(text, out var ticks));
        Assert.Equal(0, ticks);
    }

    [Fact]
    public void TheDecimalSeparatorDoesNotDependOnTheCulture()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("nb-NO");
        try
        {
            Assert.True(TickDuration.TryParse("1.5d", out var ticks));
            Assert.Equal(90000, ticks);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void ACommentBesideTheTextIsIgnored()
    {
        Assert.Equal(135000, Load(Parse("<interval>2d <!-- and --> 6h</interval>")).Ticks);
        Assert.Empty(_errors);
    }

    [Fact]
    public void TextThatCannotBeReadIsReportedWithTheDefAndTheField()
    {
        var def = Parse(
            "<ThingDef><defName>MyMod_Vat</defName>"
                + "<comps><li><interval>2x</interval></li></comps></ThingDef>"
        );

        var duration = Load(def.SelectSingleNode("comps/li/interval")!);

        Assert.Equal(0, duration.Ticks);
        Assert.Contains(
            "'2x' in comps/li/interval of ThingDef MyMod_Vat is not a duration",
            Assert.Single(_errors),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void TextOutsideOfADefIsReportedWithItsPath()
    {
        _ = Load(Parse("<Settings><interval>2x</interval></Settings>").FirstChild!);

        Assert.Contains(
            "'2x' in Defs/Settings/interval is not a duration",
            Assert.Single(_errors),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void ItCanBeUsedLikeAnInt()
    {
        TickDuration duration = 2500;
        int ticks = duration;

        Assert.Equal(2500, ticks);
        Assert.True(duration > 0);
        Assert.Equal(2600, duration + 100);
        Assert.Equal("2500", $"{duration}");
    }

    [Fact]
    public void AMissingDurationIsZeroTicks()
    {
        TickDuration? duration = null;
        int ticks = duration;

        Assert.Equal(0, ticks);
    }

    [Fact]
    public void DurationsWithTheSameTicksAreEqual()
    {
        TickDuration duration = 2500;

        Assert.True(duration == new TickDuration(2500));
        Assert.True(duration == 2500);
        Assert.False(duration == 2501);
    }
}
