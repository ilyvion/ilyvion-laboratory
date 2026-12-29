// UpdateEntry.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// The common display model the update-notifications popup renders. Every update source (our own
/// <see cref="UpdateDef"/>s, or defs adapted in from another mod, e.g. a Tabula Rasa integration)
/// converts to this shape, so the rendering/sorting/seen-tracking code in
/// <see cref="UpdateNotifications"/> never needs to know where an entry came from.
/// </summary>
/// <remarks>
/// <paramref name="Key"/> is the globally-unique identifier used for "mark as seen" tracking. Our
/// own defs use their <c>defName</c> verbatim; adapted entries from another mod should prefix it
/// (e.g. <c>"TabulaRasa:" + defName</c>) so the two namespaces can't collide.
/// </remarks>
#pragma warning disable CA1054, CA1056 // Uri parameters/properties should not be strings - LinkUrl mirrors UpdateDef's own string field and is only ever passed to Application.OpenURL(string)
[method: SinceVersion(0, 23, 0)]
[SinceVersion(0, 23, 0)]
public sealed record UpdateEntry(
    [property: SinceVersion(0, 23, 0)] string Key,
    [property: SinceVersion(0, 23, 0)] string SourceModName,
    [property: SinceVersion(0, 23, 0)] DateTime Date,
    [property: SinceVersion(0, 23, 0)] string? Banner,
    [property: SinceVersion(0, 23, 0)] List<UpdateContentItem> ContentList,
    [property: SinceVersion(0, 23, 0)] List<UpdateLink>? Links,
    [property: SinceVersion(0, 23, 0)] string? LinkUrl,
    [property: SinceVersion(0, 23, 0)] bool Important
)
{
    /// <summary>
    /// The package id of the mod the update belongs to. The player can mute the updates of a mod;
    /// without a package id, <see cref="SourceModName"/> tells which mod that is, so the mute is
    /// lost when that name changes.
    /// </summary>
    [SinceVersion(0, 34, 0)]
    public string? SourcePackageId { get; init; }

    /// <summary>The version from a changelog, or null for updates that don't have one.</summary>
    internal string? Version { get; init; }

    /// <summary>Identifies the mod for <see cref="UpdateNotifications.MutedMods"/>.</summary>
    internal string MuteKey =>
        SourcePackageId.NullOrEmpty() ? SourceModName : SourcePackageId!.ToUpperInvariant();
}
#pragma warning restore CA1054, CA1056

internal static class UpdateDefExtensions
{
    /// <summary>
    /// Like <see cref="ToUpdateEntries"/>, but returns no entries if that throws, such as when the
    /// changelog file can't be read. Logs the exception once per def.
    /// </summary>
    public static List<UpdateEntry> ToUpdateEntriesOrNone(this UpdateDef def)
    {
        try
        {
            return [.. def.ToUpdateEntries()];
        }
#pragma warning disable CA1031 // Do not catch general exception types - one mod's def must not hide every other mod's updates
        catch (Exception e)
#pragma warning restore CA1031
        {
            if (!def.hasLoggedEntryProblems)
            {
                def.hasLoggedEntryProblems = true;
                Logger.LogError(
                    $"Could not get the updates of {def.defName} from {def.modContentPack?.Name}:\n{e}"
                );
            }
            return [];
        }
    }

    /// <summary>
    /// Converts a def to its <see cref="UpdateEntry"/> values. Yields exactly one entry in
    /// <see cref="UpdateMode.Regular"/> mode, or one entry per released version section of the
    /// def's changelog file in <see cref="UpdateMode.ChangeLog"/> mode. Yields none, with a warning
    /// logged once per def, if that file doesn't exist or the def doesn't belong to a mod. The
    /// content of versions that a mod translates to the active language is taken from there, from the
    /// last loaded mod if there are several.
    /// </summary>
    public static IEnumerable<UpdateEntry> ToUpdateEntries(this UpdateDef def)
    {
        if (def.hasErrors)
        {
            yield break;
        }

        // The game sets no mod on a def that an XML patch adds.
        if (def.modContentPack == null)
        {
            if (!def.hasLoggedEntryProblems)
            {
                def.hasLoggedEntryProblems = true;
                Logger.LogWarning(
                    $"The update {def.defName} is not shown: it doesn't belong to a mod, "
                        + "which happens when an XML patch adds it. Define it in the mod's Defs folder."
                );
            }
            yield break;
        }

        if (def.mode == UpdateMode.ChangeLog)
        {
            var path = Path.Combine(
                def.modContentPack.RootDir,
                def.changeLogPath ?? "CHANGELOG.md"
            );
            if (!File.Exists(path))
            {
                if (!def.hasLoggedEntryProblems)
                {
                    def.hasLoggedEntryProblems = true;
                    Logger.LogWarning(
                        $"{def.defName} from {def.modContentPack.Name} has no updates to show: "
                            + $"there is no changelog file at {path}"
                    );
                }
                yield break;
            }

            var invalidDates = new List<string>();
            var entries = def.ParseChangeLog(path, invalidDates);

            var translatedContent = new Dictionary<string, List<UpdateContentItem>>();
            foreach (var translatedPath in FindTranslatedChangeLogs(def))
            {
                foreach (var entry in def.ParseChangeLog(translatedPath, invalidDates))
                {
                    translatedContent[entry.Key] = entry.ContentList;
                }
            }

            if (invalidDates.Count > 0 && !def.hasLoggedEntryProblems)
            {
                def.hasLoggedEntryProblems = true;
                Logger.LogWarning(
                    $"Skipped sections of the changelog of {def.defName} from "
                        + $"{def.modContentPack.Name}:\n{string.Join("\n", invalidDates)}"
                );
            }

            foreach (var entry in entries)
            {
                yield return entry with
                {
                    SourcePackageId = def.modContentPack.PackageIdPlayerFacing,
                    ContentList = translatedContent.TryGetValue(entry.Key, out var content)
                        ? content
                        : entry.ContentList,
                };
            }

            yield break;
        }

        if (def.ParsedDate is not { } date)
        {
            yield break;
        }

        yield return new UpdateEntry(
            def.defName,
            def.modContentPack.Name,
            date,
            def.banner,
            def.contentList,
            def.links,
            def.linkUrl,
            def.important
        )
        {
            SourcePackageId = def.modContentPack.PackageIdPlayerFacing,
        };
    }

    private static List<UpdateEntry> ParseChangeLog(
        this UpdateDef def,
        string path,
        List<string> invalidDates
    ) =>
        ChangeLogParser.Parse(
            File.ReadAllText(path),
            $"{def.defName}:",
            def.modContentPack.Name,
            def.banner,
            def.linkUrl,
            def.links,
            def.important,
            (version, date) =>
                invalidDates.Add($"{path}: [{version}]: '{date}' isn't a valid yyyy-MM-dd date")
        );

    /// <summary>
    /// Finds the translations of a def's changelog to the active language, in load order. Any mod
    /// can have one, in the same language folders that the game reads translations from.
    /// </summary>
    private static IEnumerable<string> FindTranslatedChangeLogs(UpdateDef def)
    {
        if (LanguageDatabase.activeLanguage is not { } language)
        {
            return [];
        }

        var fileName = $"{def.defName}.md";
        string[] languageFolders = [language.folderName, language.LegacyFolderName];
        return LoadedModManager
            .RunningModsListForReading.Select(mod =>
                mod.foldersToLoadDescendingOrder.SelectMany(folder =>
                        languageFolders.Select(languageFolder =>
                            Path.Combine(
                                folder,
                                "Languages",
                                languageFolder,
                                "ChangeLogs",
                                fileName
                            )
                        )
                    )
                    .FirstOrDefault(File.Exists)
            )
            .OfType<string>();
    }
}
