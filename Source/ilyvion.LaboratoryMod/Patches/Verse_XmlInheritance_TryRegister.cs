// Verse_XmlInheritance_TryRegister.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;
using XmlInheritanceNode = Verse.XmlInheritance.XmlInheritanceNode;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch(typeof(XmlInheritance), nameof(XmlInheritance.TryRegister))]
internal static class Verse_XmlInheritance_TryRegister
{
    internal static List<XmlNode> allRegisteredNodes = [];

    /// <summary>The game's inheritance node of each XML node it has registered.</summary>
    internal static readonly Dictionary<XmlNode, XmlInheritanceNode> inheritanceNodes = [];

    private static void Prefix(XmlNode node) => allRegisteredNodes.Add(node);

    private static void Postfix(XmlNode node)
    {
        // The game adds a node it registers to the end of this list, and skips some nodes.
        var unresolvedNodes = XmlInheritance.unresolvedNodes;
        if (unresolvedNodes.Count > 0 && unresolvedNodes[^1].xmlNode == node)
        {
            inheritanceNodes[node] = unresolvedNodes[^1];
        }
    }
}
