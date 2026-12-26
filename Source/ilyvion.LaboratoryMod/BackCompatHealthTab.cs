// BackCompatHealthTab.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The objects in the current save that mods had loaded as another type, and the replacements that
/// threw an exception.
/// </summary>
internal sealed class BackCompatHealthTab : ModListHealthTab
{
    // Only loading a save adds any, which also closes the window.
    private readonly ILookup<ModContentPack?, BackCompatConversion> _conversions =
        BackCompatConversions
            .Current.GetAll()
            .Where(ChangesTheType)
            .OrderBy(conversion => conversion.ClassName, StringComparer.Ordinal)
            .ThenBy(conversion => conversion.NewType.FullName, StringComparer.Ordinal)
            .ToLookup(conversion =>
                conversion.Sources.Select(RunningModHealth.ModOf).FirstOrDefault(mod => mod != null)
            );

    public override string Title => LanguageData.Health.Tab.BackCompat;

    protected override IEnumerable<ModHealth<ModContentPack>> ListedMods => ModsAndUnknownOne;

    internal override HealthReportSection? ReportSection =>
        new(
            "Back-compat conversions in the current save",
            [.. ListedMods.Where(health => _conversions.Contains(health.Mod)).Select(ReportItem)]
        );

    /// <summary>
    /// Whether the objects would have been another type without the replacement. A function can also
    /// choose the type they already have.
    /// </summary>
    private static bool ChangesTheType(BackCompatConversion conversion) =>
        GenTypes.GetTypeInAnyAssembly(conversion.ClassName) != conversion.NewType;

    private static IEnumerable<BackCompatFailedEvent> FailuresOf(
        ModHealth<ModContentPack> health
    ) => health.Events.OfType<BackCompatFailedEvent>();

    protected override bool HasContents(ModHealth<ModContentPack> health) =>
        FailuresOf(health).Any() || _conversions.Contains(health.Mod);

    private int TotalOf(ModContentPack? mod) =>
        _conversions[mod].Sum(conversion => conversion.Count);

    protected override void DrawMod(ref Rect rect, ModHealth<ModContentPack> health)
    {
        DrawEvents(ref rect, FailuresOf(health));
        if (!_conversions.Contains(health.Mod))
        {
            return;
        }

        // Neither good nor bad, so it has no icon.
        HealthDisplay.DrawText(ref rect, LanguageData.Health.BackCompat.Total(TotalOf(health.Mod)));
        // With all mods selected, the lists would bury the problems of the mods further down.
        if (ShowsAllMods)
        {
            return;
        }
        rect.xMin += Indent;
        foreach (var conversion in _conversions[health.Mod])
        {
            HealthDisplay.DrawText(ref rect, Describe(conversion));
        }
        rect.xMin -= Indent;
    }

    private static string Describe(BackCompatConversion conversion) =>
        CustomBackCompatibility.IsDummy(conversion.NewType)
            ? LanguageData.Health.BackCompat.Dropped(conversion.ClassName, conversion.Count)
            : LanguageData.Health.BackCompat.Replaced(
                conversion.ClassName,
                conversion.NewType.FullName,
                conversion.Count
            );

    private static string ReportLine(BackCompatConversion conversion)
    {
        var newType = CustomBackCompatibility.IsDummy(conversion.NewType)
            ? "nothing (dummy)"
            : conversion.NewType.FullName;
        return $"{conversion.ClassName} -> {newType}: {conversion.Count}";
    }

    private string ReportItem(ModHealth<ModContentPack> health) =>
        string.Join(
            "\n",
            [
                health.Mod?.Name ?? "Unknown mod",
                $"Objects converted: {TotalOf(health.Mod)}",
                .. _conversions[health.Mod].Select(ReportLine),
            ]
        );
}
