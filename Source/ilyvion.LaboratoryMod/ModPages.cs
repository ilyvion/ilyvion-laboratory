// ModPages.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Text.RegularExpressions;
using ilyvion.Laboratory;
using ilyvion.Laboratory.Extensions;
using Steamworks;

namespace ilyvion.LaboratoryMod;

/// <summary>A web page and the function that opens its address.</summary>
internal sealed record ModPageLink(string Label, string Url, Action<string> Open);

/// <summary>The web pages of a mod.</summary>
internal sealed record ModPages(string ModName, List<ModPageLink> Links)
{
    /// <summary>The height of a row with buttons.</summary>
    internal const float RowHeight = 34f;

    private const float ButtonWidth = 130f;
    private const float ButtonGap = 10f;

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

    /// <summary>
    /// The pages for a mod that changed. An installed mod has its changelog on the Workshop and its
    /// website, and an active copy of it goes before an inactive one. A mod that isn't installed has
    /// the Workshop page and website in <paramref name="changed"/>, to get it from. The game and its
    /// expansions have none.
    /// </summary>
    internal static List<ModPageLink> ChangeLinksOf(ModSnapshot changed)
    {
        var mod =
            Utils.FindActiveMod(changed.PackageId)
            ?? ModLister.AllInstalledMods.FirstOrDefault(mod =>
                string.Equals(
                    mod.PackageIdNonUnique,
                    changed.PackageId,
                    StringComparison.OrdinalIgnoreCase
                )
            );
        return mod == null
                ? LinksOf(
                    changed.WorkshopId is { } id
                        ? new PublishedFileId_t((ulong)id)
                        : PublishedFileId_t.Invalid,
                    changed.Website
                )
            : mod.Official ? []
            : LinksOf(mod.GetPublishedFileId(), mod.Url, ChangelogLink);
    }

    /// <summary>
    /// Draws a button for each of <paramref name="links"/> at the right of <paramref name="row"/>,
    /// and takes the space they need off it.
    /// </summary>
    internal static void DrawButtons(ref Rect row, IReadOnlyList<ModPageLink> links)
    {
        foreach (var link in links.Reverse())
        {
            var buttonRect = row.TakeRightPart(ButtonWidth).ContractedBy(0f, 2f);
            _ = row.TakeRightPart(ButtonGap);
            TooltipHandler.TipRegion(buttonRect, link.Url);
            if (Widgets.ButtonText(buttonRect, link.Label))
            {
                link.Open(link.Url);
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

    internal static List<ModPageLink> LinksOf(PublishedFileId_t workshopId, string? url) =>
        LinksOf(workshopId, url, WorkshopPageLink);

    private static ModPageLink WorkshopPageLink(PublishedFileId_t workshopId) =>
        new(
            LanguageData.VersionCheck.Dialog.WorkshopPage,
            SteamUtility.SteamWorkshopPageUrl(workshopId),
            SteamUtility.OpenUrl
        );

    private static ModPageLink ChangelogLink(PublishedFileId_t workshopId) =>
        new(
            LanguageData.Health.SaveChanges.Changelog,
            $"https://steamcommunity.com/sharedfiles/filedetails/changelog/{workshopId}",
            SteamUtility.OpenUrl
        );

    private static List<ModPageLink> LinksOf(
        PublishedFileId_t workshopId,
        string? url,
        Func<PublishedFileId_t, ModPageLink> workshopLink
    )
    {
        var links = new List<ModPageLink>();
        if (workshopId != PublishedFileId_t.Invalid)
        {
            links.Add(workshopLink(workshopId));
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
