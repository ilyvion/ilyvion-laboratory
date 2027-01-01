// TickDurationTests.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

using System.Xml;
using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

/// <summary>A def with durations, as a mod would declare it.</summary>
internal sealed class TickDurationTestDef : Def
{
    public TickDuration interval = 250;
#pragma warning disable CS0649 // Set by reflection
    public TickDuration? unset;
#pragma warning restore CS0649
    public List<TickDuration> steps = [];
}

/// <summary>Loads durations with the game's own XML loaders.</summary>
[TestFixture(TestType.MainMenu)]
internal sealed class TickDurationTests
{
    private static XmlElement DefNode(string fields)
    {
        var def = new XmlDocument().CreateElement(typeof(TickDurationTestDef).FullName!);
        def.InnerXml = $"<defName>DurationTest</defName>{fields}";
        return def;
    }

    /// <summary>Loads the def with each of the loaders that the running version has.</summary>
    private static List<TickDurationTestDef> Load(string fields) =>
        [
            DirectXmlToObject.ObjectFromXml<TickDurationTestDef>(
                DefNode(fields),
                doPostLoad: false
            ),
#if v1_6_OR_GREATER
            (TickDurationTestDef)DirectXmlToObjectNew.DefFromNodeNew(DefNode(fields), null),
#endif
        ];

    [Test]
    public static void AFieldIsLoadedFromADuration()
    {
        foreach (var def in Load("<interval>2d 6h</interval>"))
        {
            Expect.AreEqual(135000, def.interval.Ticks);
        }
    }

    [Test]
    public static void AFieldIsLoadedFromANumberOfTicks()
    {
        foreach (var def in Load("<interval>135000</interval>"))
        {
            Expect.AreEqual(135000, def.interval.Ticks);
        }
    }

    [Test]
    public static void AFieldThatIsNotInTheDefKeepsItsDefault()
    {
        foreach (var def in Load(""))
        {
            Expect.AreEqual(250, def.interval.Ticks);
            Expect.IsNull(def.unset);
        }
    }

    [Test]
    public static void AListOfDurationsIsLoaded()
    {
        foreach (var def in Load("<steps><li>1h</li><li>60</li></steps>"))
        {
            Expect.AreEqual("2500,60", string.Join(",", def.steps));
        }
    }

    [Test]
    [ErrorsAllowed("is not a duration")]
    public static void TextThatCannotBeReadDoesNotKeepTheDefFromLoading()
    {
        foreach (var def in Load("<interval>2x</interval><steps><li>1h</li></steps>"))
        {
            Expect.AreEqual("DurationTest", def.defName);
            Expect.AreEqual(0, def.interval.Ticks);
            Expect.AreEqual(1, def.steps.Count);
        }
    }
}
