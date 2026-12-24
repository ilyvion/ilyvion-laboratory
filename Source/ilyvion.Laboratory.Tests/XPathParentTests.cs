// XPathParentTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;
using DevTools.Testing;
using ilyvion.Laboratory.ParentNameHandlers;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class XPathParentTests
{
    private const string LogPrefix = "[ilyvion's Laboratory]";

    internal static List<XmlNode> CreateDefs(string innerXml)
    {
        var document = new XmlDocument();
        var defs = document.CreateElement("Defs");
        _ = document.AppendChild(defs);
        defs.InnerXml = innerXml;
        return [.. defs.ChildNodes.Cast<XmlNode>()];
    }

    // The log merges identical messages, so each test uses a tag no other run has used.
    private static string UniqueTag() => Guid.NewGuid().ToString();

    [Test]
    public static void ReturnsTheOnlyMatch()
    {
        var defs = CreateDefs("<ThingDef><tag>a</tag></ThingDef><ThingDef><tag>b</tag></ThingDef>");

        var parent = new XPathParent().GetBestParentFor(defs[0], "[tag='b']", []);

        Expect.ReferencesAreEqual(defs[1], parent);
    }

    [Test]
    [ErrorsAllowed("No matches found for ilyvion.XPathParent")]
    public static void LogsTheFragmentXPathAndNodeWhenNothingMatches()
    {
        var tag = UniqueTag();
        var defs = CreateDefs("<ThingDef><tag>a</tag></ThingDef>");

        var parent = new XPathParent().GetBestParentFor(defs[0], $"[tag='{tag}']", []);

        Expect.IsNull(parent);
        IlyvionModTests.ExpectLoggedOnce(
            LogPrefix,
            "No matches found for ilyvion.XPathParent using provided XPath fragment "
                + $"'[tag='{tag}']' for node: \"ThingDef\". "
                + $"Resolved XPath: '/Defs/ThingDef[tag='{tag}']' "
                + "Full node: \"<ThingDef><tag>a</tag></ThingDef>\""
        );
    }

    [Test]
    [ErrorsAllowed("Multiple matches found for ilyvion.XPathParent")]
    public static void LogsEveryMatchWhenSeveralMatch()
    {
        var tag = UniqueTag();
        var node = $"<ThingDef><tag>{tag}</tag></ThingDef>";
        var defs = CreateDefs($"{node}{node}");

        var parent = new XPathParent().GetBestParentFor(defs[0], $"[tag='{tag}']", []);

        Expect.IsNull(parent);
        IlyvionModTests.ExpectLoggedOnce(
            LogPrefix,
            "Multiple matches found for ilyvion.XPathParent using provided XPath fragment "
                + $"'[tag='{tag}']' for node: \"ThingDef\". "
                + $"Resolved XPath: '/Defs/ThingDef[tag='{tag}']' "
                + $"Full node: \"{node}\"; list of matches:\n- {node}\n- {node}"
        );
    }
}
