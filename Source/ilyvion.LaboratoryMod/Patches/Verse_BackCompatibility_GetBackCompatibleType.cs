// Verse_BackCompatibility_GetBackCompatibleType.cs
// Copyright (c) 2024, 2026–2027 Alexander Krivács Schrøder

using System.Xml;
using ilyvion.Laboratory;
using Logger = ilyvion.Laboratory.Logger;

namespace ilyvion.LaboratoryMod;

[HarmonyPatch(typeof(BackCompatibility), nameof(BackCompatibility.GetBackCompatibleType))]
internal static class Verse_BackCompatibility_GetBackCompatibleType
{
    private static readonly HashSet<GetBackCompatibleType> _loggedReplacements = [];

    private static bool Prefix(
        Type baseType,
        string providedClassName,
        XmlNode node,
        ref Type __result
    )
    {
        if (
            CustomBackCompatibility.TypeReplacements.Count > 0
            && CustomBackCompatibility.TypeReplacements.TryGetValue(baseType, out var replacement)
        )
        {
            __result = replacement.NewType;
            BackCompatConversions.Current.Record(providedClassName, replacement);
            return false;
        }
        if (
            CustomBackCompatibility.ProvidedClassNameReplacements.Count > 0
            && CustomBackCompatibility.ProvidedClassNameReplacements.TryGetValue(
                providedClassName,
                out replacement
            )
        )
        {
            __result = replacement.NewType;
            BackCompatConversions.Current.Record(providedClassName, replacement);
            return false;
        }
        if (MigrationTable.Current.FindClass(baseType, providedClassName) is { } migration)
        {
            __result = migration.NewType;
            BackCompatConversions.Current.Record(providedClassName, migration);
            return false;
        }
        foreach (var customReplacement in CustomBackCompatibility.CustomReplacements)
        {
            if (
                GetReplacementOrNull(customReplacement, baseType, providedClassName, node)
                is Type type
            )
            {
                __result = type;
                BackCompatConversions.Current.Record(providedClassName, type, customReplacement);
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Gets the replacement's type, or null if it throws. Logs and records the first
    /// exception of each replacement.
    /// </summary>
    private static Type? GetReplacementOrNull(
        GetBackCompatibleType customReplacement,
        Type baseType,
        string providedClassName,
        XmlNode node
    )
    {
        try
        {
            return customReplacement(baseType, providedClassName, node);
        }
#pragma warning disable CA1031 // Do not catch general exception types - one mod's replacement must not break loading every other mod's types
        catch (Exception e)
#pragma warning restore CA1031
        {
            if (_loggedReplacements.Add(customReplacement))
            {
                var failure = new BackCompatFailedEvent(
                    customReplacement,
                    baseType,
                    providedClassName,
                    e
                );
                DiagnosticsRegistry.Current.Record(failure);
                Logger.LogError(
                    $"{failure.LogText} Further errors from it are not logged.\nException: {ExceptionText.ForLog(e)}"
                );
            }
            return null;
        }
    }
}
