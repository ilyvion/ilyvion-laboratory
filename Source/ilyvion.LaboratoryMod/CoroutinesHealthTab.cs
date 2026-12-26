// CoroutinesHealthTab.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.Coroutines;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The coroutines that have failed since the game was started, the unfinished ones of the current
/// save, and how long the coroutines of each mod take while the <see cref="HealthWindow"/> is open. A mod whose coroutines have ended since then stays listed
/// with its cost, so that short coroutines don't make the tab come and go.
/// </summary>
internal sealed class CoroutinesHealthTab : LiveHealthTab
{
    private ILookup<ModContentPack?, CoroutineSnapshot> _coroutines = Enumerable
        .Empty<CoroutineSnapshot>()
        .ToLookup(_ => (ModContentPack?)null);

    // The milliseconds per tick of each assembly whose coroutines have run.
    private ILookup<ModContentPack?, double> _costs = Enumerable
        .Empty<double>()
        .ToLookup(_ => (ModContentPack?)null);

    public override string Title => LanguageData.Health.Tab.Coroutines;

    protected override object? Source => CoroutineScheduler.GetCurrentScheduler();

    internal override HealthReportSection? ReportSection
    {
        get
        {
            RefreshIfNeeded();
            return new("Coroutines", [.. ListedMods.Where(HasRunCoroutines).Select(ReportItem)]);
        }
    }

    private static IEnumerable<CoroutineFailedEvent> FailuresOf(ModHealth<ModContentPack> health) =>
        health.Events.OfType<CoroutineFailedEvent>();

    protected override bool HasContents(ModHealth<ModContentPack> health) =>
        FailuresOf(health).Any() || HasRunCoroutines(health);

    // Whether there is anything about the mod besides its events.
    private bool HasRunCoroutines(ModHealth<ModContentPack> health) =>
        _coroutines.Contains(health.Mod) || _costs.Contains(health.Mod);

    protected override void Refresh()
    {
        _coroutines = CoroutineScheduler
            .GetCoroutineSnapshots()
            .ToLookup(snapshot => ModOf(snapshot.OwnerAssembly));
        var meter = CoroutineScheduler.GetCurrentScheduler()?.CostMeter;
        _costs = (meter?.Owners ?? []).ToLookup(
            ModOf,
            owner => meter!.GetMillisecondsPerTick(owner)
        );
    }

    // A coroutine that waits for ResumeImmediately runs in every tick.
    private static bool IsRunning(CoroutineSnapshot coroutine) =>
        coroutine.ResumeConditionType is null
        || coroutine.ResumeConditionType == typeof(ResumeImmediately);

    private static string DescribeState(CoroutineSnapshot coroutine) =>
        coroutine.IsPaused ? LanguageData.Health.Coroutines.State.Paused
        : !coroutine.IsStarted ? LanguageData.Health.Coroutines.State.NotStarted
        : IsRunning(coroutine) ? LanguageData.Health.Coroutines.State.Running
        : LanguageData.Health.Coroutines.State.Waiting(DebugActions.DescribeWait(coroutine));

    private static string Format(double milliseconds, CultureInfo culture) =>
        milliseconds.ToString("0.000", culture);

    protected override void DrawMod(ref Rect rect, ModHealth<ModContentPack> health)
    {
        DrawEvents(ref rect, FailuresOf(health));
        if (_costs.Contains(health.Mod))
        {
            HealthDisplay.DrawText(
                ref rect,
                LanguageData.Health.Coroutines.Total(
                    Format(_costs[health.Mod].Sum(), CultureInfo.CurrentCulture)
                )
            );
        }
        foreach (var coroutine in _coroutines[health.Mod])
        {
            HealthDisplay.DrawText(ref rect, coroutine.DebugHandle);
            rect.xMin += Indent;
            var state = DescribeState(coroutine);
            HealthDisplay.DrawText(
                ref rect,
                coroutine.AverageMilliseconds is { } average
                    ? LanguageData.Health.Coroutines.Details(
                        state,
                        coroutine.TicksAlive,
                        Format(average, CultureInfo.CurrentCulture)
                    )
                    : LanguageData.Health.Coroutines.DetailsNotRun(state, coroutine.TicksAlive)
            );
            rect.xMin -= Indent;
        }
    }

    private string ReportItem(ModHealth<ModContentPack> health)
    {
        List<string> lines = [health.Mod?.Name ?? "Unknown mod"];
        if (_costs.Contains(health.Mod))
        {
            var total = Format(_costs[health.Mod].Sum(), CultureInfo.InvariantCulture);
            lines.Add($"All coroutines together: {total} ms per tick");
        }
        lines.AddRange(_coroutines[health.Mod].Select(ReportLine));
        return string.Join("\n", lines);
    }

    private static string ReportLine(CoroutineSnapshot coroutine)
    {
        var state =
            coroutine.IsPaused ? "paused"
            : !coroutine.IsStarted ? "not started"
            : IsRunning(coroutine) ? "running"
            : $"waiting for {DebugActions.DescribeWait(coroutine)}";
        var average = coroutine.AverageMilliseconds is { } milliseconds
            ? $", {Format(milliseconds, CultureInfo.InvariantCulture)} ms per run"
            : "";
        return $"{coroutine.DebugHandle}: {state}, started {coroutine.TicksAlive} ticks ago{average}";
    }
}
