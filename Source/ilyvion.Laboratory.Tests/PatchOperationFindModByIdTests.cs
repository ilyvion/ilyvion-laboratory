// PatchOperationFindModByIdTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;
using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class PatchOperationFindModByIdTests
{
    private const string ActiveMod = "<li>ilyvion.laboratory</li>";
    private const string InactiveMod = "<li>ilyvion.nosuchmod</li>";
    private const string RequireAll = "<requireAll>true</requireAll>";

    private static string AddOperation(string tag, string addedNode, string xpath = "Defs") =>
        $"<{tag} Class=\"PatchOperationAdd\"><xpath>{xpath}</xpath>"
        + $"<value><{addedNode} /></value></{tag}>";

    private static readonly string Match = AddOperation("match", "Matched");
    private static readonly string NoMatch = AddOperation("nomatch", "NotMatched");

    /// <summary>Loads the operation from XML, like the game does.</summary>
    private static PatchOperation Load(string operationXml)
    {
        var operationNode = new XmlDocument().CreateElement("Operation");
        operationNode.SetAttribute("Class", typeof(PatchOperationFindModById).FullName);
        operationNode.InnerXml = operationXml;
        var operation = DirectXmlToObject.ObjectFromXml<PatchOperation>(
            operationNode,
            doPostLoad: false
        );
        Expect.IsTrue(operation is PatchOperationFindModById, "The operation was loaded");
        return operation;
    }

    /// <summary>
    /// Loads the operation, applies it to an empty Defs document, and returns its result and the
    /// names of the nodes that were added.
    /// </summary>
    private static (bool Result, string Added) Apply(string operationXml)
    {
        var operation = Load(operationXml);

        var defs = new XmlDocument();
        var root = defs.CreateElement("Defs");
        _ = defs.AppendChild(root);
        var result = operation.Apply(defs);
        return (result, string.Join(",", root.ChildNodes.Cast<XmlNode>().Select(n => n.Name)));
    }

    [Test]
    public static void MatchIsAppliedWhenAnyOfTheModsIsActive() =>
        Expect.AreEqual(
            (true, "Matched"),
            Apply($"<mods>{InactiveMod}{ActiveMod}</mods>{Match}{NoMatch}")
        );

    [Test]
    public static void NoMatchIsAppliedWhenNoneOfTheModsIsActive() =>
        Expect.AreEqual((true, "NotMatched"), Apply($"<mods>{InactiveMod}</mods>{Match}{NoMatch}"));

    [Test]
    public static void NoMatchIsAppliedWithoutAnyMods() =>
        Expect.AreEqual((true, "NotMatched"), Apply(Match + NoMatch));

    [Test]
    public static void AMissingBranchSucceedsWithoutChanges()
    {
        Expect.AreEqual((true, ""), Apply($"<mods>{ActiveMod}</mods>{NoMatch}"));
        Expect.AreEqual((true, ""), Apply($"<mods>{InactiveMod}</mods>{Match}"));
    }

    [Test]
    public static void AFailedBranchFailsTheOperation()
    {
        Expect.AreEqual(
            (false, ""),
            Apply($"<mods>{ActiveMod}</mods>{AddOperation("match", "Matched", "NoSuchNode")}")
        );
        Expect.AreEqual(
            (false, ""),
            Apply(
                $"<mods>{InactiveMod}</mods>{AddOperation("nomatch", "NotMatched", "NoSuchNode")}"
            )
        );
    }

    [Test]
    public static void ToStringListsTheMods() =>
        Expect.AreEqual(
            "ilyvion.Laboratory.PatchOperationFindModById(ilyvion.nosuchmod, ilyvion.laboratory)",
            Load($"<mods>{InactiveMod}{ActiveMod}</mods>").ToString()
        );

    [Test]
    public static void ToStringSaysWhenThereAreNoMods()
    {
        const string NoMods = "ilyvion.Laboratory.PatchOperationFindModById(no mods)";
        Expect.AreEqual(NoMods, Load(Match).ToString());
        Expect.AreEqual(NoMods, Load($"<mods></mods>{Match}").ToString());
    }

    [Test]
    public static void RequireAllAppliesMatchWhenAllOfTheModsAreActive() =>
        Expect.AreEqual(
            (true, "Matched"),
            Apply($"<mods>{ActiveMod}<li>ludeon.rimworld</li></mods>{RequireAll}{Match}{NoMatch}")
        );

    [Test]
    public static void RequireAllAppliesNoMatchWhenOneOfTheModsIsInactive()
    {
        Expect.AreEqual(
            (true, "NotMatched"),
            Apply($"<mods>{ActiveMod}{InactiveMod}</mods>{RequireAll}{Match}{NoMatch}")
        );
        Expect.AreEqual(
            (true, "NotMatched"),
            Apply($"<mods>{InactiveMod}{ActiveMod}</mods>{RequireAll}{Match}{NoMatch}")
        );
    }

    [Test]
    public static void RequireAllAppliesNoMatchWithoutAnyMods()
    {
        Expect.AreEqual((true, "NotMatched"), Apply(RequireAll + Match + NoMatch));
        Expect.AreEqual((true, "NotMatched"), Apply($"<mods></mods>{RequireAll}{Match}{NoMatch}"));
    }
}
