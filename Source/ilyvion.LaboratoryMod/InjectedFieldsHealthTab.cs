// InjectedFieldsHealthTab.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The fields that mods add to classes they don't own, and the ones that could not be bound. Says so
/// where it isn't known whether they are bound.
/// </summary>
internal sealed class InjectedFieldsHealthTab : ModListHealthTab
{
    private readonly bool _bindingIsKnown = RunningInjectedFields.Current.BindingIsKnown;

    private readonly ILookup<ModContentPack?, string> _fields = RunningInjectedFields
        .Current.Fields.OrderBy(field => field.Name, StringComparer.Ordinal)
        .ToLookup(field => RunningModHealth.ModOf(field.Assembly), field => field.Name);

    public override string Title => LanguageData.Health.Tab.InjectedFields;

    internal override HealthReportSection? ReportSection =>
        new(
            "Injected fields",
            [.. Mods.Where(health => _fields.Contains(health.Mod)).Select(ReportItem)]
        );

    private static IEnumerable<InjectedFieldProblemEvent> ProblemsOf(
        ModHealth<ModContentPack> health
    ) => health.Events.OfType<InjectedFieldProblemEvent>();

    protected override bool HasContents(ModHealth<ModContentPack> health) =>
        ProblemsOf(health).Any() || _fields.Contains(health.Mod);

    protected override void DrawMod(ref Rect rect, ModHealth<ModContentPack> health)
    {
        DrawEvents(ref rect, ProblemsOf(health));
        if (!_fields.Contains(health.Mod))
        {
            return;
        }

        var count = _fields[health.Mod].Count();
        if (_bindingIsKnown)
        {
            HealthDisplay.DrawStatusText(
                ref rect,
                HealthStatus.Healthy,
                LanguageData.Health.InjectedFields.Bound(count)
            );
        }
        else
        {
            // Neither good nor bad, so it has no icon.
            HealthDisplay.DrawText(ref rect, LanguageData.Health.InjectedFields.Unknown(count));
        }

        // With all mods selected, the lists would bury the problems of the mods further down.
        if (ShowsAllMods)
        {
            return;
        }
        rect.xMin += Indent;
        foreach (var name in _fields[health.Mod])
        {
            HealthDisplay.DrawText(ref rect, name);
        }
        rect.xMin -= Indent;
    }

    private string ReportItem(ModHealth<ModContentPack> health)
    {
        var count = _fields[health.Mod].Count();
        return string.Join(
            "\n",
            [
                health.Mod?.Name ?? "Unknown mod",
                _bindingIsKnown
                    ? $"Bound: {count}"
                    : $"Declared: {count}. RimWorld binds them itself and logs errors as 'Field injection: ...'",
                .. _fields[health.Mod],
            ]
        );
    }
}
