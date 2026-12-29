// ModChange.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// An active mod at the time a game was saved, or now.
/// </summary>
/// <param name="Name">The mod's name.</param>
/// <param name="PackageId">The mod's package ID.</param>
/// <param name="Version">
/// The version as the mod gives it, or <see langword="null"/> if it isn't known. An empty one, which
/// the game gives for a mod without a version, counts as not known.
/// </param>
/// <param name="WriteTime">
/// What <see cref="ModWriteTime.Of"/> returned for the mod's folder.
/// </param>
/// <param name="IsOfficial">
/// Whether it is the game or an expansion, which change together with the game's version.
/// </param>
/// <param name="WorkshopId">
/// The mod's ID on the Workshop, or <see langword="null"/> if it isn't known.
/// </param>
/// <param name="Website">
/// The website as the mod gives it, or <see langword="null"/> if it has none. It can be any text.
/// </param>
internal sealed record ModSnapshot(
    string Name,
    string PackageId,
    string? Version,
    long? WriteTime,
    bool IsOfficial = false,
    long? WorkshopId = null,
    string? Website = null
)
{
    internal string? Version { get; } = string.IsNullOrWhiteSpace(Version) ? null : Version;
}

internal enum ModChangeKind
{
    /// <summary>The mod has another version.</summary>
    Version,

    /// <summary>
    /// The mod's files were written at another time, for a mod without a version to compare.
    /// </summary>
    Files,

    Added,

    Removed,

    /// <summary>There is nothing to compare, so the mod may have changed or not.</summary>
    Unknown,
}

/// <summary>
/// How an active mod differs from when a game was saved.
/// </summary>
/// <param name="Kind">What is different.</param>
/// <param name="Mod">The mod as it is now, or as it was saved if it was removed.</param>
/// <param name="OldVersion">The version in the save, if it is known.</param>
internal sealed record ModChange(ModChangeKind Kind, ModSnapshot Mod, string? OldVersion = null)
{
    /// <summary>The change in English, for the <see cref="HealthReport"/>.</summary>
    internal string ReportText =>
        $"{Mod.Name} [{Mod.PackageId}]: "
        + Kind switch
        {
            ModChangeKind.Version => $"{OldVersion} -> {Mod.Version}",
            ModChangeKind.Files => "files changed",
            ModChangeKind.Added => $"added, {Mod.Version ?? "unknown version"}",
            ModChangeKind.Removed => $"removed, {Mod.Version ?? "unknown version"}",
            ModChangeKind.Unknown => "unknown, there is no version or file time to compare",
            _ => throw new InvalidOperationException($"Unknown kind {Kind}"),
        };

    /// <summary>
    /// The mods that differ: those that are active now in load order, then the removed ones.
    /// </summary>
    internal static List<ModChange> Find(
        IReadOnlyCollection<ModSnapshot> saved,
        IReadOnlyCollection<ModSnapshot> current
    )
    {
        var savedById = saved.ToLookup(mod => mod.PackageId, StringComparer.OrdinalIgnoreCase);
        HashSet<string> currentIds = new(
            current.Select(mod => mod.PackageId),
            StringComparer.OrdinalIgnoreCase
        );
        return
        [
            .. current
                .Select(mod => Compare(savedById[mod.PackageId].FirstOrDefault(), mod))
                .OfType<ModChange>(),
            .. saved
                .Where(mod => !currentIds.Contains(mod.PackageId))
                .Select(mod => new ModChange(ModChangeKind.Removed, mod, mod.Version)),
        ];
    }

    private static ModChange? Compare(ModSnapshot? saved, ModSnapshot current)
    {
        if (saved == null)
        {
            return new(ModChangeKind.Added, current);
        }
        if (current.IsOfficial)
        {
            return null;
        }
        ModChangeKind? kind =
            saved.Version != null && current.Version != null
                ? saved.Version == current.Version
                    ? null
                    : ModChangeKind.Version
                : saved.WriteTime == null || current.WriteTime == null
                    ? ModChangeKind.Unknown
                    : saved.WriteTime == current.WriteTime
                        ? null
                        : ModChangeKind.Files;
        return kind is { } changed ? new(changed, current, saved.Version) : null;
    }
}

/// <summary>
/// The changes since the save that the current game was loaded from was written.
/// </summary>
/// <param name="OldGameVersion">
/// The game's version in the save, or <see langword="null"/> if it isn't known.
/// </param>
/// <param name="GameVersion">The game's version now.</param>
/// <param name="Mods">
/// The mods that differ, or <see langword="null"/> if the save doesn't have the mods' versions.
/// </param>
internal sealed record ChangesSinceSave(
    string? OldGameVersion,
    string GameVersion,
    IReadOnlyList<ModChange>? Mods
)
{
    internal bool GameChanged => OldGameVersion != null && OldGameVersion != GameVersion;

    /// <param name="oldGameVersion">
    /// <inheritdoc cref="ChangesSinceSave" path="/param[@name='OldGameVersion']"/>
    /// </param>
    /// <param name="saved">
    /// The mods in the save, or <see langword="null"/> if it doesn't have their versions.
    /// </param>
    /// <param name="gameVersion">
    /// <inheritdoc cref="ChangesSinceSave" path="/param[@name='GameVersion']"/>
    /// </param>
    /// <param name="current">The active mods.</param>
    internal static ChangesSinceSave Find(
        string? oldGameVersion,
        IReadOnlyCollection<ModSnapshot>? saved,
        string gameVersion,
        IReadOnlyCollection<ModSnapshot> current
    ) => new(oldGameVersion, gameVersion, saved == null ? null : ModChange.Find(saved, current));

    private string GameReportText => $"RimWorld: {OldGameVersion} -> {GameVersion}";

    /// <summary>
    /// The updates of the game and of mods in English. Added and removed mods are left out, as are
    /// those that have nothing to compare.
    /// </summary>
    internal IReadOnlyList<string> Updates =>
        [
            .. GameChanged ? [GameReportText] : Array.Empty<string>(),
            .. (Mods ?? [])
                .Where(change => change.Kind is ModChangeKind.Version or ModChangeKind.Files)
                .Select(change => change.ReportText),
        ];

    internal HealthReportSection ReportSection
    {
        get
        {
            List<string> items = [];
            if (GameChanged)
            {
                items.Add(GameReportText);
            }
            if (Mods == null)
            {
                items.Add("Mods: unknown, the save doesn't have their versions");
            }
            else
            {
                items.AddRange(Mods.Select(change => change.ReportText));
            }
            if (items.Count == 0)
            {
                items.Add("No changes found");
            }
            return new("Changes since the loaded save was written", items);
        }
    }
}
