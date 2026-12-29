// IlyvionDebugActionAttribute.cs
// Copyright (c) 2024–2026 Alexander Krivács Schrøder

#if !v1_3 && !v1_4
using LudeonTK;
#endif

namespace ilyvion.Laboratory;

#pragma warning disable CA1019,CA1813

[SinceVersion(0, 3, 0)]
[AttributeUsage(AttributeTargets.Method)]
public class IlyvionDebugActionAttribute : DebugActionAttribute
{
    internal const string IlyvionLaboratoryCategory = "ilyvion's Laboratory";

    [SinceVersion(0, 15, 0)]
    public IlyvionDebugActionAttribute(
        string? category = null,
        string? name = null,
        bool requiresRoyalty = false,
        bool requiresIdeology = false,
        bool requiresBiotech = false,
        bool requiresAnomaly = false,
        bool requiresOdyssey = false,
        int displayPriority = 0,
        bool hideInSubMenu = false
    )
        // Named, because the compiler wouldn't notice two bool arguments in the wrong order.
#if v1_3
        : base(
            category: category,
            name: name,
            requiresRoyalty: requiresRoyalty,
            requiresIdeology: requiresIdeology
        )
#elif v1_4
        : base(
            category: category,
            name: name,
            requiresRoyalty: requiresRoyalty,
            requiresIdeology: requiresIdeology,
            requiresBiotech: requiresBiotech,
            displayPriority: displayPriority,
            hideInSubMenu: hideInSubMenu
        )
#elif v1_5
        : base(
            category: category,
            name: name,
            requiresRoyalty: requiresRoyalty,
            requiresIdeology: requiresIdeology,
            requiresBiotech: requiresBiotech,
            requiresAnomaly: requiresAnomaly,
            displayPriority: displayPriority,
            hideInSubMenu: hideInSubMenu
        )
#else
        : base(
            category: category,
            name: name,
            requiresRoyalty: requiresRoyalty,
            requiresIdeology: requiresIdeology,
            requiresBiotech: requiresBiotech,
            requiresAnomaly: requiresAnomaly,
            requiresOdyssey: requiresOdyssey,
            displayPriority: displayPriority,
            hideInSubMenu: hideInSubMenu
        )
#endif
    { }
}
