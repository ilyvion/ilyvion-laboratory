using Steamworks;

namespace ilyvion.LaboratoryMod;

/// <summary>A web page and the function that opens its address.</summary>
internal sealed record ModPageLink(string Label, string Url, Action<string> Open);

/// <summary>The web pages where a mod can be updated.</summary>
internal sealed record ModPages(string ModName, List<ModPageLink> Links)
{
    /// <summary>
    /// The pages of the mods that <paramref name="mismatches"/> can be solved by updating or
    /// replacing, without the mods that have none.
    /// </summary>
    internal static List<ModPages> For(IEnumerable<VersionMismatch> mismatches) =>
        [
            .. mismatches
                .SelectMany<VersionMismatch, ModMetaData?>(mismatch =>
                    mismatch.IsTooNew
                        ? [mismatch.RequiringMod, mismatch.TargetMod]
                        : [mismatch.TargetMod]
                )
                .OfType<ModMetaData>()
                .Distinct()
                .Select(mod => new ModPages(mod.Name, LinksOf(mod.GetPublishedFileId(), mod.Url)))
                .Where(pages => pages.Links.Count > 0),
        ];

    internal static List<ModPageLink> LinksOf(PublishedFileId_t workshopId, string? url)
    {
        var links = new List<ModPageLink>();
        if (workshopId != PublishedFileId_t.Invalid)
        {
            links.Add(
                new ModPageLink(
                    LanguageData.VersionCheck.Dialog.WorkshopPage,
                    SteamUtility.SteamWorkshopPageUrl(workshopId),
                    SteamUtility.OpenUrl
                )
            );
        }
        // Other schemes could start programs or open local files.
        if (
            Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        )
        {
            links.Add(
                new ModPageLink(
                    LanguageData.VersionCheck.Dialog.Website,
                    uri.AbsoluteUri,
                    Application.OpenURL
                )
            );
        }
        return links;
    }
}
