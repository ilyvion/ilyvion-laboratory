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
#if v1_3
        : base(category, name, requiresRoyalty, requiresIdeology)
#elif v1_4
        : base(
            category,
            name,
            requiresRoyalty,
            requiresIdeology,
            requiresBiotech,
            displayPriority,
            hideInSubMenu
        )
#elif v1_5
        : base(
            category,
            name,
            requiresRoyalty,
            requiresIdeology,
            requiresBiotech,
            requiresAnomaly,
            displayPriority,
            hideInSubMenu
        )
#else
        : base(
            category,
            name,
            requiresRoyalty,
            requiresIdeology,
            requiresBiotech,
            requiresAnomaly,
            requiresOdyssey,
            displayPriority,
            hideInSubMenu
        )
#endif
    { }
}
