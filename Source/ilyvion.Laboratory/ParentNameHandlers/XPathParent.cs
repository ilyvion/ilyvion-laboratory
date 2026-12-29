// XPathParent.cs
// Copyright (c) 2025–2026 Alexander Krivács Schrøder

using System.Xml;

namespace ilyvion.Laboratory.ParentNameHandlers;

[SinceVersion(0, 16, 0)]
public class XPathParent : ICustomParentNameHandler
{
    [SinceVersion(0, 16, 0)]
    public XmlNode? GetBestParentFor(
        XmlNode node,
        string parentNameData,
        List<XmlNode> allRegisteredNodes
    )
    {
        ArgumentNullException.ThrowIfNull(node);

        var resolvedXPath = $"/Defs/{node.Name}{parentNameData}";
        XmlNodeList? matches;
        try
        {
            matches = node.OwnerDocument?.SelectNodes(resolvedXPath);
        }
        catch (Exception e)
        {
            Logger.LogError(
                $"Error resolving XPath {resolvedXPath} for node: \"{node.Name}\". "
                    + $"Full node: \"{node.OuterXml}\"; Exception: {e}"
            );
            return null;
        }
        if (matches == null || matches.Count == 0)
        {
            Logger.LogError(
                "No matches found for ilyvion.XPathParent using provided XPath fragment "
                    + $"'{parentNameData}' for node: \"{node.Name}\". "
                    + $"Resolved XPath: '{resolvedXPath}' "
                    + $"Full node: \"{node.OuterXml}\""
            );
            return null;
        }
        else if (matches.Count > 1)
        {
            Logger.LogError(
                "Multiple matches found for ilyvion.XPathParent using provided XPath fragment "
                    + $"'{parentNameData}' for node: \"{node.Name}\". "
                    + $"Resolved XPath: '{resolvedXPath}' "
                    + $"Full node: \"{node.OuterXml}\"; list of matches:\n- {string.Join("\n- ", matches.Cast<XmlNode>().Select(n => n.OuterXml))}"
            );
            return null;
        }

        return matches[0];
    }
}
