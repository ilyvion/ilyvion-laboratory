// ModHealth.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// How well a mod works, from best to worst. This is the only definition of what makes a mod green,
/// amber or red: every kind of <see cref="DiagnosticEvent"/> picks its status by it.
/// </summary>
internal enum HealthStatus
{
    /// <summary>Green: nothing is known to be wrong.</summary>
    Healthy,

    /// <summary>
    /// Amber: the game runs, but without something the mod wants, such as a change to its code, a
    /// version of another mod that it works with or an up-to-date value.
    /// </summary>
    Degraded,

    /// <summary>Red: something in the mod fails or throws an exception when it is used.</summary>
    Broken,
}

/// <summary>
/// The events of one mod, and the status that follows from them.
/// </summary>
/// <param name="mod">
/// The mod, or <see langword="null"/> for the events whose mod isn't known.
/// </param>
/// <param name="events">The mod's events. Without any, the mod is healthy.</param>
internal sealed class ModHealth<TMod>(TMod? mod, IReadOnlyList<DiagnosticEvent> events)
    where TMod : class
{
    internal TMod? Mod { get; } = mod;

    internal IReadOnlyList<DiagnosticEvent> Events { get; } = events;

    /// <summary>The status of the worst event.</summary>
    internal HealthStatus Status { get; } =
        events.Select(e => e.Status).DefaultIfEmpty(HealthStatus.Healthy).Max();
}

internal static class ModHealth
{
    /// <summary>
    /// The health of each of <paramref name="mods"/> and of every other mod that has events. The
    /// worst come first, and those with the same status are sorted by name, with the events of no
    /// known mod last.
    /// </summary>
    /// <param name="mods">The mods to include even if they have no events.</param>
    /// <param name="events">The events to divide among the mods.</param>
    /// <param name="modOf">Gives the mod that has an assembly, if any.</param>
    /// <param name="nameOf">Gives the name to sort a mod by.</param>
    /// <param name="eventsWithMods">
    /// Further events, each with the mod it belongs to, or <see langword="null"/> if that isn't
    /// known.
    /// </param>
    internal static List<ModHealth<TMod>> ForMods<TMod>(
        IEnumerable<TMod> mods,
        IEnumerable<DiagnosticEvent> events,
        Func<Assembly, TMod?> modOf,
        Func<TMod, string> nameOf,
        IEnumerable<(TMod? Mod, DiagnosticEvent Event)>? eventsWithMods = null
    )
        where TMod : class
    {
        var eventsByMod = events
            .Select(e =>
                (Mod: e.Sources.Select(modOf).FirstOrDefault(mod => mod != null), Event: e)
            )
            .Concat(eventsWithMods ?? [])
            .ToLookup(owned => owned.Mod, owned => owned.Event);
        return
        [
            .. mods.Concat(eventsByMod.Select(group => group.Key))
                .Distinct()
                .Select(mod => new ModHealth<TMod>(mod, [.. eventsByMod[mod]]))
                .OrderByDescending(health => health.Status)
                .ThenBy(health => health.Mod == null)
                .ThenBy(
                    health => health.Mod == null ? "" : nameOf(health.Mod),
                    StringComparer.CurrentCultureIgnoreCase
                ),
        ];
    }
}
