// Verse_XmlInheritance_GetBestParentFor.cs
// Copyright (c) 2025–2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.ParentNameHandlers;
using Logger = ilyvion.Laboratory.Logger;
using XmlInheritanceNode = Verse.XmlInheritance.XmlInheritanceNode;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch(typeof(XmlInheritance), nameof(XmlInheritance.GetBestParentFor))]
internal static class Verse_XmlInheritance_GetBestParentFor
{
    private const string CustomPrefix = "::";

    /// <summary>
    /// The handler of each type name used so far, or null if the type can't be used as one.
    /// </summary>
    internal static readonly Dictionary<
        string,
        ICustomParentNameHandler?
    > _customParentNameHandlers = [];

    private static bool Prefix(
        ref XmlInheritanceNode? __result,
        XmlInheritanceNode node,
        string parentName
    )
    {
        if (!parentName.StartsWith(CustomPrefix, StringComparison.Ordinal))
        {
            return true; // Continue with the original method
        }

        var endOfTypeName = parentName.IndexOf(':', CustomPrefix.Length);
        if (endOfTypeName == -1)
        {
            Logger.LogWarning(
                $"Encountered a 'ParentName' that starts with '::', but which does not follow the expected custom parent name handler format: '{parentName}'. Will assume it's something else and ignore it."
            );
            return true; // Continue with the original method
        }
        var typeName = parentName[CustomPrefix.Length..endOfTypeName];

        if (!_customParentNameHandlers.TryGetValue(typeName, out var handler))
        {
            handler = CreateHandler(typeName);
            _customParentNameHandlers[typeName] = handler;
        }
        if (handler == null)
        {
            __result = null;
            return false; // Skip the original method
        }

        var restOfParentName = parentName[(endOfTypeName + 1)..];
        try
        {
            var resolvedNode = handler.GetBestParentFor(
                node.xmlNode,
                restOfParentName,
                Verse_XmlInheritance_TryRegister.allRegisteredNodes
            );
            if (resolvedNode == null)
            {
                Logger.LogError(
                    $"Custom parent name handler {handler.GetType().FullName} returned null for ParentName='{parentName}' for node: \"{node.xmlNode.Name}\". Full node: \"{node.xmlNode.OuterXml}\""
                );
                __result = null;
                return false; // Skip the original method
            }

            // The game doesn't register or resolve a node with neither a Name nor a ParentName. It
            // inherits nothing, so it is its own resolved node.
            __result = Verse_XmlInheritance_TryRegister.inheritanceNodes.TryGetValue(
                resolvedNode,
                out var registeredNode
            )
                ? registeredNode
                : new() { xmlNode = resolvedNode, resolvedXmlNode = resolvedNode };
            return false; // Skip the original method
        }
        catch (Exception e)
        {
            Logger.LogError(
                $"Error while resolving custom parent name using {handler.GetType().FullName} (triggered by ParentName='{parentName}') for node: \"{node.xmlNode.Name}\". Full node: \"{node.xmlNode.OuterXml}\".\nException: {e}"
            );
            __result = null;
            return false; // Skip the original method
        }
    }

    /// <summary>
    /// Creates the handler with this type name, or logs why it can't and returns null.
    /// </summary>
    private static ICustomParentNameHandler? CreateHandler(string typeName)
    {
        const string notLoggedAgain = "Further uses of this type are not logged.";

        var type = AccessTools.TypeByName(typeName);
        if (type == null)
        {
            Logger.LogError(
                $"Encountered a 'ParentName' that starts with '::', but the type provided, '{typeName}', could not be found. {notLoggedAgain}"
            );
            return null;
        }

        object? handler;
        try
        {
            handler = Activator.CreateInstance(type);
        }
        catch (Exception e)
        {
            Logger.LogError(
                $"Encountered a 'ParentName' that starts with '::', but the type provided, '{typeName}' ({type.FullName}) could not be instantiated. {notLoggedAgain}\nException: {e}"
            );
            return null;
        }
        if (handler is not ICustomParentNameHandler customParentNameHandler)
        {
            Logger.LogError(
                $"Encountered a 'ParentName' that starts with '::', but the type provided, '{typeName}' ({type.FullName}) does not implement the ICustomParentNameHandler interface. {notLoggedAgain}"
            );
            return null;
        }
        return customParentNameHandler;
    }
}
