// CoroutinesHealthTab.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using ilyvion.Laboratory.Coroutines;
using ilyvion.Laboratory.UI;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The coroutines and the delayed and recurring callbacks that have failed since the game was
/// started, the unfinished coroutines of the current save, and how long the coroutines of each mod
/// take while the <see cref="HealthWindow"/> is open. A mod whose coroutines have ended since then
/// stays listed with its cost, so that short coroutines don't make the tab come and go. In dev mode,
/// unfinished coroutines can be paused and cancelled.
/// </summary>
internal sealed class CoroutinesHealthTab : LiveHealthTab
{
    private const float ButtonHeight = 24f;
    private const float ButtonPadding = 10f;

    private ILookup<ModContentPack?, CoroutineSnapshot> _coroutines = Enumerable
        .Empty<CoroutineSnapshot>()
        .ToLookup(_ => (ModContentPack?)null);

    // The milliseconds per tick of each assembly whose coroutines have run.
    private ILookup<ModContentPack?, double> _costs = Enumerable
        .Empty<double>()
        .ToLookup(_ => (ModContentPack?)null);

    // The names of the callbacks that each coroutine calls, one per line, for those that call any.
    private readonly Dictionary<CoroutineHandle, string> _callbackNames = [];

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

    // Delayed and recurring callbacks are called by coroutines, which are listed in this tab.
    private static IEnumerable<DiagnosticEvent> FailuresOf(ModHealth<ModContentPack> health) =>
        health.Events.Where(e =>
            e is CoroutineFailedEvent or DelayedCallFailedEvent or RecurringCallbackFailedEvent
        );

    protected override bool HasContents(ModHealth<ModContentPack> health) =>
        FailuresOf(health).Any() || HasRunCoroutines(health);

    // Whether there is anything about the mod besides its events.
    private bool HasRunCoroutines(ModHealth<ModContentPack> health) =>
        _coroutines.Contains(health.Mod) || _costs.Contains(health.Mod);

    protected override void Refresh()
    {
        var snapshots = CoroutineScheduler.GetCoroutineSnapshots();
        _coroutines = snapshots.ToLookup(snapshot => ModOf(snapshot.OwnerAssembly));
        _callbackNames.Clear();
        foreach (var handle in snapshots.Select(snapshot => snapshot.Handle))
        {
            if (JoinCallbackNames(handle) is { } names)
            {
                _callbackNames.Add(handle, names);
            }
        }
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

    // While a delayed call is being made, it is running.
    internal static bool IsWaitingForDelay(CoroutineSnapshot coroutine) =>
        coroutine.IsDelayedCall && !(coroutine.IsStarted && IsRunning(coroutine));

    private static string DescribeState(CoroutineSnapshot coroutine, VerbatimDetails details) =>
        coroutine is { IsPausedItself: false, PausedAncestorDebugHandle: { } ancestor }
            ? LanguageData.Health.Coroutines.State.PausedAlongWith(details.Add(ancestor))
        : coroutine.IsPaused ? LanguageData.Health.Coroutines.State.Paused
        : IsWaitingForDelay(coroutine) ? LanguageData.Health.Coroutines.State.Delayed
        : !coroutine.IsStarted ? LanguageData.Health.Coroutines.State.NotStarted
        : IsRunning(coroutine) ? LanguageData.Health.Coroutines.State.Running
        : LanguageData.Health.Coroutines.State.Waiting(
            details.Add(DebugActions.DescribeWait(coroutine))
        );

    private static string DescribeProgress(CoroutineSnapshot coroutine)
    {
        VerbatimDetails details = new();
        var state = DescribeState(coroutine, details);
        return details.InsertInto(
            coroutine.IsDelayedCall
                ? LanguageData.Health.Coroutines.DetailsDelayedCall(state, coroutine.TicksAlive)
            : coroutine.AverageMilliseconds is { } average
                ? LanguageData.Health.Coroutines.Details(
                    state,
                    coroutine.TicksAlive,
                    Format(average, CultureInfo.CurrentCulture)
                )
            : LanguageData.Health.Coroutines.DetailsNotRun(state, coroutine.TicksAlive)
        );
    }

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
            if (Prefs.DevMode)
            {
                DrawNameWithButtons(ref rect, coroutine);
            }
            else
            {
                HealthDisplay.DrawText(ref rect, coroutine.DebugHandle);
            }
            rect.xMin += Indent;
            HealthDisplay.DrawText(ref rect, DescribeProgress(coroutine));
            rect.xMin -= Indent;
        }
    }

    private void DrawNameWithButtons(ref Rect rect, CoroutineSnapshot coroutine)
    {
        var handle = coroutine.Handle;
        var startedCount = handle.UnfinishedDescendants.Count();
        var nameRect = rect;

        if (
            DrawButton(
                ref nameRect,
                LanguageData.Health.Coroutines.Cancel.Self,
                coroutine.IsDelayedCall
                    ? LanguageData.Health.Coroutines.Cancel.TipDelayedCall
                    : LanguageData.Health.Coroutines.Cancel.Tip(startedCount)
            )
        )
        {
            ConfirmCancelling(handle);
        }

        if (!coroutine.IsPaused)
        {
            if (
                DrawButton(
                    ref nameRect,
                    LanguageData.Health.Coroutines.Pause.Self,
                    DescribePausing(handle, startedCount)
                )
            )
            {
                handle.Pause();
                RefreshSoon();
            }
        }
        else if (
            DrawButton(
                ref nameRect,
                LanguageData.Health.Coroutines.Unpause.Self,
                DescribeUnpausing(coroutine, startedCount),
                enabled: coroutine.IsPausedItself
            )
        )
        {
            handle.Unpause();
            RefreshSoon();
        }

        HealthDisplay.DrawText(ref nameRect, coroutine.DebugHandle);
        rect.yMin = Mathf.Max(nameRect.yMin, rect.yMin + ButtonHeight + HealthDisplay.Gap);
    }

    private string DescribePausing(CoroutineHandle handle, int startedCount)
    {
        if (handle.IsDelayedCall)
        {
            return LanguageData.Health.Coroutines.Pause.TipDelayedCall;
        }
        string text = LanguageData.Health.Coroutines.Pause.Tip(startedCount);
        if (_callbackNames.TryGetValue(handle, out var names))
        {
            VerbatimDetails details = new();
            text +=
                "\n\n"
                + details.InsertInto(
                    LanguageData.Health.Coroutines.Pause.TipCallbacks(details.Add(names))
                );
        }
        return text;
    }

    private static string DescribeUnpausing(CoroutineSnapshot coroutine, int startedCount)
    {
        // No coroutine starts a delayed call, so it is never paused along with one.
        if (coroutine.IsDelayedCall)
        {
            return LanguageData.Health.Coroutines.Unpause.TipDelayedCall;
        }
        List<string> texts = [];
        if (coroutine.IsPausedItself)
        {
            texts.Add(LanguageData.Health.Coroutines.Unpause.Tip(startedCount));
        }
        if (coroutine.PausedAncestorDebugHandle is { } ancestor)
        {
            VerbatimDetails details = new();
            texts.Add(
                details.InsertInto(
                    LanguageData.Health.Coroutines.Unpause.PausedAlongWith(details.Add(ancestor))
                )
            );
        }
        return string.Join("\n\n", texts);
    }

    /// <summary>
    /// Draws a button in the top right corner of <paramref name="rect"/>, and takes the width it
    /// needs off it.
    /// </summary>
    private static bool DrawButton(ref Rect rect, string label, string tooltip, bool enabled = true)
    {
        var width = Verse.Text.CalcSize(label).x + (2f * ButtonPadding);
        var buttonRect = new Rect(rect.xMax - width, rect.y, width, ButtonHeight);
        rect.xMax = buttonRect.x - HealthDisplay.Gap;
        TooltipHandler.TipRegion(buttonRect, tooltip);
        return IlyvionWidgets.DisableableButtonText(buttonRect, label, enabled: enabled);
    }

    private void ConfirmCancelling(CoroutineHandle handle)
    {
        VerbatimDetails details = new();
        var name = details.Add(handle.DebugHandle);
        string text = handle.IsDelayedCall
            ? LanguageData.Health.Coroutines.Cancel.ConfirmDelayedCall(name)
            : LanguageData.Health.Coroutines.Cancel.Confirm(name);
        if (JoinCallbackNames(handle) is { } callbacks)
        {
            var names = details.Add(callbacks);
            text += "\n\n" + LanguageData.Health.Coroutines.Cancel.ConfirmCallbacks(names);
        }
        List<CoroutineHandle> started = [.. handle.UnfinishedDescendants];
        if (started.Count > 0)
        {
            var names = details.Add(JoinNames(started));
            text += "\n\n" + LanguageData.Health.Coroutines.Cancel.ConfirmStarted(names);
        }
        var waiting = CoroutineScheduler.GetCoroutinesWaitingFor([handle, .. started]);
        if (waiting.Count > 0)
        {
            var names = details.Add(JoinNames(waiting));
            text += "\n\n" + LanguageData.Health.Coroutines.Cancel.ConfirmWaiting(names);
        }
        Find.WindowStack.Add(
            Dialog_MessageBox.CreateConfirmation(
                details.InsertInto(text),
                () =>
                {
                    handle.CancelByPlayer();
                    RefreshSoon();
                },
                destructive: true
            )
        );
    }

    private static string JoinNames(IEnumerable<CoroutineHandle> coroutines) =>
        string.Join("\n", coroutines.Select(coroutine => coroutine.DebugHandle));

    /// <summary>
    /// Names the callbacks that a coroutine calls, one per line, or returns <see langword="null"/>
    /// if it doesn't call any.
    /// </summary>
    private static string? JoinCallbackNames(CoroutineHandle coroutine)
    {
        var names = CoroutineScheduler.GetCallbackNames(coroutine);
        return names.Count == 0
            ? null
            : string.Join(
                "\n",
                names.Select(name => name.Count == 1 ? name.Name : $"{name.Name} ×{name.Count}")
            );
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
            coroutine is { IsPausedItself: false, PausedAncestorDebugHandle: { } ancestor }
                ? $"paused along with {ancestor}"
            : coroutine.IsPaused ? "paused"
            : IsWaitingForDelay(coroutine) ? "waiting for the delay to end"
            : !coroutine.IsStarted ? "waiting for its first run"
            : IsRunning(coroutine) ? "running"
            : $"waiting for {DebugActions.DescribeWait(coroutine)}";
        if (coroutine.IsDelayedCall)
        {
            return $"{coroutine.DebugHandle}: delayed call, {state}, asked for {coroutine.TicksAlive} ticks ago";
        }
        var average = coroutine.AverageMilliseconds is { } milliseconds
            ? $", {Format(milliseconds, CultureInfo.InvariantCulture)} ms per run"
            : "";
        return $"{coroutine.DebugHandle}: {state}, started {coroutine.TicksAlive} ticks ago{average}";
    }
}
