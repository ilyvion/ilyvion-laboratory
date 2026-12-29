// ProfilingHealthTab.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// How long the code takes that mods measure with <see cref="IlyvionMod.Profile"/>, while the
/// <see cref="HealthWindow"/> is open.
/// </summary>
internal sealed class ProfilingHealthTab : LiveHealthTab
{
    private ILookup<ModContentPack?, ProfiledCode> _times = Enumerable
        .Empty<ProfiledCode>()
        .ToLookup(_ => (ModContentPack?)null);

    // The milliseconds per frame of each assembly whose code is measured.
    private ILookup<ModContentPack?, double> _totals = Enumerable
        .Empty<double>()
        .ToLookup(_ => (ModContentPack?)null);

    public override string Title => LanguageData.Health.Tab.Profiling;

    protected override object? Source => ProfilerMeter.Current;

    internal override HealthReportSection? ReportSection
    {
        get
        {
            RefreshIfNeeded();
            return new("Measured code", [.. ListedMods.Where(HasContents).Select(ReportItem)]);
        }
    }

    protected override bool HasContents(ModHealth<ModContentPack> health) =>
        _times.Contains(health.Mod);

    // By label, so that the lines don't change places while the times change.
    protected override void Refresh()
    {
        var meter = ProfilerMeter.Current;
        _times = (meter?.GetTimes() ?? [])
            .OrderBy(code => code.Label, StringComparer.Ordinal)
            .ToLookup(code => ModOf(code.Owner));
        _totals = (meter?.Owners ?? []).ToLookup(
            ModOf,
            owner => meter!.GetMillisecondsPerFrame(owner)
        );
    }

    private static string FormatPerFrame(double milliseconds, CultureInfo culture) =>
        milliseconds.ToString("0.000", culture);

    // More digits, since code that runs very often can matter even if each call is short.
    private static string FormatPerCall(double milliseconds, CultureInfo culture) =>
        milliseconds.ToString("0.00000", culture);

    protected override void DrawMod(ref Rect rect, ModHealth<ModContentPack> health)
    {
        var culture = CultureInfo.CurrentCulture;
        HealthDisplay.DrawText(
            ref rect,
            LanguageData.Health.Profiling.Total(FormatPerFrame(_totals[health.Mod].Sum(), culture))
        );
        // With all mods selected, the lists would bury the problems of the mods further down.
        if (ShowsAllMods)
        {
            return;
        }
        foreach (var code in _times[health.Mod])
        {
            HealthDisplay.DrawText(ref rect, code.Label);
            rect.xMin += Indent;
            HealthDisplay.DrawText(
                ref rect,
                LanguageData.Health.Profiling.Details(
                    FormatPerFrame(code.MillisecondsPerFrame, culture),
                    FormatPerCall(code.MillisecondsPerCall, culture),
                    FormatPerCall(code.LongestMilliseconds, culture),
                    code.Calls
                )
            );
            rect.xMin -= Indent;
        }
    }

    private string ReportItem(ModHealth<ModContentPack> health)
    {
        var culture = CultureInfo.InvariantCulture;
        var total = FormatPerFrame(_totals[health.Mod].Sum(), culture);
        return string.Join(
            "\n",
            [
                health.Mod?.Name ?? "Unknown mod",
                $"All measured code together: {total} ms per frame",
                .. _times[health.Mod]
                    .Select(code =>
                        $"{code.Label}: {FormatPerFrame(code.MillisecondsPerFrame, culture)} ms per frame, "
                        + $"{FormatPerCall(code.MillisecondsPerCall, culture)} ms per call, "
                        + $"{FormatPerCall(code.LongestMilliseconds, culture)} ms at most ({code.Calls} calls)"
                    ),
            ]
        );
    }
}
