// ProfilingHealthTab.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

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

    private ILookup<ModContentPack?, string> _otherThreadLabels = NoLabels;
    private ILookup<ModContentPack?, string> _undisposedLabels = NoLabels;

    private static ILookup<ModContentPack?, string> NoLabels =>
        Enumerable.Empty<string>().ToLookup(_ => (ModContentPack?)null);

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
        _times.Contains(health.Mod)
        || _otherThreadLabels.Contains(health.Mod)
        || _undisposedLabels.Contains(health.Mod);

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
        _otherThreadLabels = ByMod(meter?.GetOtherThreadLabels());
        _undisposedLabels = ByMod(meter?.GetUndisposedLabels());
    }

    private ILookup<ModContentPack?, string> ByMod(List<ProfiledLabel>? labels) =>
        (labels ?? [])
            .OrderBy(label => label.Label, StringComparer.Ordinal)
            .ToLookup(label => ModOf(label.Owner), label => label.Label);

    private static string Join(IEnumerable<string> labels) => string.Join(", ", labels);

    private static string FormatPerFrame(double milliseconds, CultureInfo culture) =>
        milliseconds.ToString("0.000", culture);

    // More digits, since code that runs very often can matter even if each call is short.
    private static string FormatPerCall(double milliseconds, CultureInfo culture) =>
        milliseconds.ToString("0.00000", culture);

    protected override void DrawMod(ref Rect rect, ModHealth<ModContentPack> health)
    {
        var culture = CultureInfo.CurrentCulture;
        if (_times.Contains(health.Mod))
        {
            HealthDisplay.DrawText(
                ref rect,
                LanguageData.Health.Profiling.Total(
                    FormatPerFrame(_totals[health.Mod].Sum(), culture)
                )
            );
        }
        DrawUnmeasured(ref rect, health.Mod);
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

    // Without a status, since the mod works, and only its author can do something about it.
    private void DrawUnmeasured(ref Rect rect, ModContentPack? mod)
    {
        VerbatimDetails details = new();
        if (_otherThreadLabels.Contains(mod))
        {
            var labels = details.Add(Join(_otherThreadLabels[mod]));
            HealthDisplay.DrawText(
                ref rect,
                details.InsertInto(LanguageData.Health.Profiling.OtherThreads(labels))
            );
        }
        if (_undisposedLabels.Contains(mod))
        {
            var labels = details.Add(Join(_undisposedLabels[mod]));
            HealthDisplay.DrawText(
                ref rect,
                details.InsertInto(LanguageData.Health.Profiling.Undisposed(labels))
            );
        }
    }

    private string ReportItem(ModHealth<ModContentPack> health)
    {
        var culture = CultureInfo.InvariantCulture;
        List<string> lines = [health.Mod?.Name ?? "Unknown mod"];
        if (_times.Contains(health.Mod))
        {
            var total = FormatPerFrame(_totals[health.Mod].Sum(), culture);
            lines.Add($"All measured code together: {total} ms per frame");
        }
        if (_otherThreadLabels.Contains(health.Mod))
        {
            lines.Add(
                $"Ran on another thread, which isn't measured: {Join(_otherThreadLabels[health.Mod])}"
            );
        }
        if (_undisposedLabels.Contains(health.Mod))
        {
            lines.Add(
                "Not always disposed, so its times and those of all code together lack some runs: "
                    + Join(_undisposedLabels[health.Mod])
            );
        }
        lines.AddRange(
            _times[health.Mod]
                .Select(code =>
                    $"{code.Label}: {FormatPerFrame(code.MillisecondsPerFrame, culture)} ms per frame, "
                    + $"{FormatPerCall(code.MillisecondsPerCall, culture)} ms per call, "
                    + $"{FormatPerCall(code.LongestMilliseconds, culture)} ms at most ({code.Calls} calls)"
                )
        );
        return string.Join("\n", lines);
    }
}
