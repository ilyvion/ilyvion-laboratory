// XPathParentTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;
using ilyvion.Laboratory.ParentNameHandlers;

namespace ilyvion.Laboratory.UnitTests;

public sealed class XPathParentTests
{
    [Fact]
    public static void ReturnsTheOnlyMatch()
    {
        var document = new XmlDocument();
        var root = document.CreateElement("Defs");
        _ = document.AppendChild(root);
        root.InnerXml = "<ThingDef><tag>a</tag></ThingDef><ThingDef><tag>b</tag></ThingDef>";
        var defs = root.ChildNodes;

        var parent = new XPathParent().GetBestParentFor(defs[0]!, "[tag='b']", []);

        Assert.Same(defs[1], parent);
    }
}
