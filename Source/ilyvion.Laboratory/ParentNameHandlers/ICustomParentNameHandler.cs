// ICustomParentNameHandler.cs
// Copyright (c) 2025–2026 Alexander Krivács Schrøder

using System.Xml;

namespace ilyvion.Laboratory.ParentNameHandlers;

[SinceVersion(0, 16, 0)]
public interface ICustomParentNameHandler
{
    [SinceVersion(0, 16, 0)]
    XmlNode? GetBestParentFor(
        XmlNode node,
        string parentNameData,
        List<XmlNode> allRegisteredNodes
    );
}
