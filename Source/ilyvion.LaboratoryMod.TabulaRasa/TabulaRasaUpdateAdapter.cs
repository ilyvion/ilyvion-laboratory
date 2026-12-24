using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod.TabulaRasa;

/// <summary>
/// Converts Tabula Rasa's own <see cref="global::TabulaRasa.UpdateDef"/>s into
/// <see cref="UpdateEntry"/>s, so they render through our own update-notifications popup instead
/// of Tabula Rasa's (which <see cref="Patch_UpdateUtil_DoUpdateListing"/> disables).
/// </summary>
internal static class TabulaRasaUpdateAdapter
{
    private const string KeyPrefix = "TabulaRasa:";

    /// <summary>
    /// The defs that a problem has been logged for. The conversion is repeated each time the list
    /// of updates changes.
    /// </summary>
    private static readonly HashSet<global::TabulaRasa.UpdateDef> LoggedDefs = [];

    public static IEnumerable<UpdateEntry> GetEntries() =>
        DefDatabase<global::TabulaRasa.UpdateDef>
            .AllDefsListForReading.Where(HasContent)
            .Select(ToUpdateEntryOrNull)
            .Where(entry => entry != null)
            .Cast<UpdateEntry>();

    /// <summary>
    /// Converts <paramref name="def"/>, or returns null if it can't be shown. Logs the reason once
    /// per def.
    /// </summary>
    private static UpdateEntry? ToUpdateEntryOrNull(global::TabulaRasa.UpdateDef def)
    {
        try
        {
            return ToUpdateEntry(def);
        }
#pragma warning disable CA1031 // Do not catch general exception types - one mod's def must not hide every other mod's updates
        catch (Exception e)
#pragma warning restore CA1031
        {
            if (LoggedDefs.Add(def))
            {
                Laboratory.Logger.LogError(
                    $"Could not get the Tabula Rasa update {def.defName} from {def.modContentPack?.Name}:\n{e}"
                );
            }
            return null;
        }
    }

    private static UpdateEntry? ToUpdateEntry(global::TabulaRasa.UpdateDef def)
    {
        // The game sets no mod on a def that an XML patch adds.
        if (def.modContentPack == null)
        {
            if (LoggedDefs.Add(def))
            {
                Laboratory.Logger.LogWarning(
                    $"The Tabula Rasa update {def.defName} is not shown: it doesn't belong to a mod, "
                        + "which happens when an XML patch adds it. Define it in the mod's Defs folder."
                );
            }
            return null;
        }

        return !TryParseDate(def, out var date)
            ? null
            : new UpdateEntry(
                KeyPrefix + def.defName,
                def.modContentPack.Name,
                date,
                def.banner,
                GetContentList(def),
                GetLinks(def),
                def.linkUrl,
                def.important
            )
            {
                SourcePackageId = def.modContentPack.PackageIdPlayerFacing,
            };
    }

    /// <summary>Parses the date of <paramref name="def"/>. Logs an invalid one once per def.</summary>
    private static bool TryParseDate(global::TabulaRasa.UpdateDef def, out DateTime date)
    {
        if (
            DateTime.TryParseExact(
                def.date,
                "yyyy/M/d",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out date
            )
        )
        {
            return true;
        }

        if (LoggedDefs.Add(def))
        {
            var problem =
                def.date == null
                    ? "its date is not set"
                    : $"its date '{def.date}' isn't a valid yyyy/M/d date";
            Laboratory.Logger.LogWarning(
                $"The Tabula Rasa update {def.defName} from {def.modContentPack.Name} is not shown: {problem}"
            );
        }
        return false;
    }

#if v1_3
    // Tabula Rasa's 1.3 release predates its contentList/UpdateItem/UpdateLink "new style"
    // update entries - only the legacy plain-text `content` field exists on this version.
    private static bool HasContent(global::TabulaRasa.UpdateDef def) => !def.content.NullOrEmpty();

    private static List<UpdateContentItem> GetContentList(global::TabulaRasa.UpdateDef def) =>
        [new UpdateContentItem { text = def.content }];

    private static List<UpdateLink>? GetLinks(global::TabulaRasa.UpdateDef _) => null;
#else
    private static bool HasContent(global::TabulaRasa.UpdateDef def) =>
        !def.content.NullOrEmpty() || !def.contentList.NullOrEmpty();

    private static List<UpdateContentItem> GetContentList(global::TabulaRasa.UpdateDef def)
    {
        List<UpdateContentItem> contentList = def.content.NullOrEmpty()
            ? []
            : [new UpdateContentItem { text = def.content }];
        if (def.contentList != null)
        {
            contentList.AddRange(def.contentList.Select(ToContentItem));
        }
        return contentList;
    }

    private static List<UpdateLink>? GetLinks(global::TabulaRasa.UpdateDef def) =>
        def.links?.Select(ToLink).ToList();

    private static UpdateContentItem ToContentItem(global::TabulaRasa.UpdateItem item) =>
        new()
        {
            header = item.header,
            image = item.image,
            text = item.text,
        };

    private static UpdateLink ToLink(global::TabulaRasa.UpdateLink link) =>
        new()
        {
            linkLabel = link.linkLabel,
            linkUrl = link.linkUrl,
            linkTex = link.linkTex,
        };
#endif
}
