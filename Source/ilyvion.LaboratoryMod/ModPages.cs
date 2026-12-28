using System.Text.RegularExpressions;
using Steamworks;

namespace ilyvion.LaboratoryMod;

/// <summary>A web page and the function that opens its address.</summary>
internal sealed record ModPageLink(string Label, string Url, Action<string> Open);

/// <summary>The web pages where a mod can be installed or updated.</summary>
internal sealed record ModPages(string ModName, List<ModPageLink> Links)
{
    private static readonly Regex WorkshopUrlPattern = new(
        @"^(?:steam://url/CommunityFilePage/|https?://steamcommunity\.com/(?:sharedfiles|workshop)/filedetails/\?id=)([0-9]+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase
    );

    /// <summary>
    /// The pages of the mods that <paramref name="mismatches"/> can be solved by installing,
    /// updating or replacing, without the mods that have none.
    /// </summary>
    internal static List<ModPages> For(IEnumerable<VersionMismatch> mismatches)
    {
        var result = new List<ModPages>();
        var seen = new HashSet<string>();
        // Changing the load order needs no page.
        foreach (var mismatch in mismatches.Where(mismatch => !mismatch.LoadsTooEarly))
        {
            if (mismatch.IsTooNew && mismatch.RequiringMod is { } requiringMod)
            {
                Add(requiringMod.PackageIdNonUnique, requiringMod.Name, LinksOf(requiringMod));
            }

            var target = mismatch.TargetMod;
            if (target.IsActive && target.Installed != null)
            {
                Add(target.PackageId, target.Name, LinksOf(target.Installed));
            }
            // An installed mod only has to be activated.
            else if (target.Installed == null && target.Dependency != null)
            {
                Add(target.PackageId, target.Name, LinksOf(target.Dependency));
            }
        }
        return result;

        void Add(string packageId, string name, List<ModPageLink> links)
        {
            if (links.Count > 0 && seen.Add(packageId))
            {
                result.Add(new ModPages(name, links));
            }
        }
    }

    private static List<ModPageLink> LinksOf(ModMetaData mod) =>
        LinksOf(mod.GetPublishedFileId(), mod.Url);

    internal static List<ModPageLink> LinksOf(ModDependency dependency)
    {
        var match = WorkshopUrlPattern.Match(dependency.steamWorkshopUrl ?? "");
        return LinksOf(
            match.Success && ulong.TryParse(match.Groups[1].Value, out var id)
                ? new PublishedFileId_t(id)
                : PublishedFileId_t.Invalid,
            dependency.downloadUrl
        );
    }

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
