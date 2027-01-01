// BackCompatHealthTab.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The objects in the current save that mods had loaded as another type, the references to defs that
/// they have renamed, and the replacements that threw an exception.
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
                RunningModHealth.ModOf(conversion.ModPackageId)
                ?? conversion
                    .Sources.Select(RunningModHealth.ModOf)
                    .FirstOrDefault(mod => mod != null)
            );

    private readonly ILookup<ModContentPack?, DefConversion> _defConversions = BackCompatConversions
        .Current.GetAllDefs()
        .OrderBy(conversion => conversion.OldName, StringComparer.Ordinal)
        .ThenBy(conversion => conversion.DefType.FullName, StringComparer.Ordinal)
        .ToLookup(conversion => RunningModHealth.ModOf(conversion.ModPackageId));

    public override string Title => LanguageData.Health.Tab.BackCompat;

    protected override IEnumerable<ModHealth<ModContentPack>> ListedMods => ModsAndUnknownOne;

    internal override HealthReportSection? ReportSection =>
        new(
            "Back-compat conversions in the current save",
            [.. ListedMods.Where(health => HasConversions(health.Mod)).Select(ReportItem)]
        );

    private bool HasConversions(ModContentPack? mod) =>
        _conversions.Contains(mod) || _defConversions.Contains(mod);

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
        FailuresOf(health).Any() || HasConversions(health.Mod);

    private int TotalOf(ModContentPack? mod) =>
        _conversions[mod].Sum(conversion => conversion.Count);

    private int DefTotalOf(ModContentPack? mod) =>
        _defConversions[mod].Sum(conversion => conversion.Count);

    protected override void DrawMod(ref Rect rect, ModHealth<ModContentPack> health)
    {
        DrawEvents(ref rect, FailuresOf(health));
        if (_conversions.Contains(health.Mod))
        {
            DrawConversions(
                ref rect,
                LanguageData.Health.BackCompat.Total(TotalOf(health.Mod)),
                _conversions[health.Mod].Select(Describe)
            );
        }
        if (_defConversions.Contains(health.Mod))
        {
            DrawConversions(
                ref rect,
                LanguageData.Health.BackCompat.DefTotal(DefTotalOf(health.Mod)),
                _defConversions[health.Mod].Select(Describe)
            );
        }
    }

    private void DrawConversions(ref Rect rect, string total, IEnumerable<string> descriptions)
    {
        // Neither good nor bad, so it has no icon.
        HealthDisplay.DrawText(ref rect, total);
        // With all mods selected, the lists would bury the problems of the mods further down.
        if (ShowsAllMods)
        {
            return;
        }
        rect.xMin += Indent;
        foreach (var description in descriptions)
        {
            HealthDisplay.DrawText(ref rect, description);
        }
        rect.xMin -= Indent;
    }

    private static string Describe(BackCompatConversion conversion)
    {
        VerbatimDetails details = new();
        var className = details.Add(conversion.ClassName);
        return details.InsertInto(
            CustomBackCompatibility.IsDummy(conversion.NewType)
                ? LanguageData.Health.BackCompat.Dropped(className, conversion.Count)
                : LanguageData.Health.BackCompat.Replaced(
                    className,
                    details.Add(conversion.NewType.FullName),
                    conversion.Count
                )
        );
    }

    private static string Describe(DefConversion conversion)
    {
        VerbatimDetails details = new();
        var oldName = details.Add(conversion.OldName);
        var defType = details.Add(conversion.DefType.Name);
        return details.InsertInto(
            conversion.NewName == null
                ? LanguageData.Health.BackCompat.DefDropped(oldName, defType, conversion.Count)
                : LanguageData.Health.BackCompat.DefReplaced(
                    oldName,
                    defType,
                    details.Add(conversion.NewName),
                    conversion.Count
                )
        );
    }

    private static string ReportLine(DefConversion conversion) =>
        $"{conversion.DefType.Name} {conversion.OldName} -> "
        + $"{conversion.NewName ?? "nothing (removed)"}: {conversion.Count}";

    private static string ReportLine(BackCompatConversion conversion)
    {
        var newType = CustomBackCompatibility.IsDummy(conversion.NewType)
            ? "nothing (dummy)"
            : conversion.NewType.FullName;
        return $"{conversion.ClassName} -> {newType}: {conversion.Count}";
    }

    private string ReportItem(ModHealth<ModContentPack> health)
    {
        List<string> lines = [health.Mod?.Name ?? "Unknown mod"];
        if (_conversions.Contains(health.Mod))
        {
            lines.Add($"Objects converted: {TotalOf(health.Mod)}");
            lines.AddRange(_conversions[health.Mod].Select(ReportLine));
        }
        if (_defConversions.Contains(health.Mod))
        {
            lines.Add($"Def references converted: {DefTotalOf(health.Mod)}");
            lines.AddRange(_defConversions[health.Mod].Select(ReportLine));
        }
        return string.Join("\n", lines);
    }
}
