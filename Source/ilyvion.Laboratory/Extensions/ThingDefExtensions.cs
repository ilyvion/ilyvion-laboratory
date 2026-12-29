// ThingDefExtensions.cs
// Copyright (c) 2024, 2026 Alexander Krivács Schrøder

// Parts of the code:
// Copyright Karel Kroeze, 2020-2020

namespace ilyvion.Laboratory.Extensions;

[SinceVersion(0, 3, 0)]
public static class ThingDefExtensions
{
    [SinceVersion(0, 3, 0)]
    public static bool HasCompOrChildCompOf(this ThingDef def, Type compType)
    {
        ArgumentNullException.ThrowIfNull(def);
        ArgumentNullException.ThrowIfNull(compType);

        foreach (var compProperties in def.comps)
        {
            if (compType.IsAssignableFrom(compProperties.compClass))
            {
                return true;
            }
        }

        return false;
    }
}
