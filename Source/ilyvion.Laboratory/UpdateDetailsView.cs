// UpdateDetailsView.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Draws the contents of an <see cref="UpdateEntry"/> in a scroll view, which goes back to the top
/// when another entry is drawn.
/// </summary>
internal sealed class UpdateDetailsView
{
    private const float IconSize = 18f;
    private const float IconSpacing = 22f;
    private const float ScrollBarSpace = 26f;

    private string? _entryKey;
    private Vector2 _scrollPosition;
    private float _viewRectHeight;

    public void Draw(Rect inRect, UpdateEntry entry)
    {
        if (_entryKey != entry.Key)
        {
            _entryKey = entry.Key;
            _scrollPosition = Vector2.zero;
        }

        var details = UpdateDetails.For(entry);
        var flag = _viewRectHeight > inRect.height;
        // Images always leave room for the scroll bar. If they shrank when it appears, the contents
        // could then fit without it, and it would appear and disappear on every draw.
        var maxImageWidth = inRect.width - ScrollBarSpace;
        var viewRect = new Rect(
            inRect.x,
            inRect.y,
            inRect.width - (flag ? ScrollBarSpace : 0f),
            _viewRectHeight
        );
        Widgets.BeginScrollView(inRect, ref _scrollPosition, viewRect);
        var listing = new Listing_Standard();
        var scrollRect = new Rect(viewRect.x, viewRect.y, viewRect.width, 999999f);
        listing.Begin(scrollRect);

        var bannerImage = details.Banner?.Get();
        if (bannerImage != null)
        {
            listing.DoImage(bannerImage, maxImageWidth);
            listing.GapLine();
        }
        DoContents(listing, details, maxImageWidth);

        _viewRectHeight = listing.CurHeight;
        listing.End();
        Widgets.EndScrollView();
    }

    private static void DoContents(
        Listing_Standard listing,
        UpdateDetails details,
        float maxImageWidth
    )
    {
        foreach (var item in details.Items)
        {
            if (item.Header is { } header)
            {
                listing.LabelBacked(header, Color.white, GameFont.Small);
            }
            if (item.Text != null)
            {
                listing.TextContent(item.Text);
            }
            var image = item.Image?.Get();
            if (image != null)
            {
                listing.DoImage(image, maxImageWidth);
            }
        }
    }

    /// <summary>
    /// Draws the link buttons of <paramref name="entry"/> from <paramref name="right"/> to the left.
    /// </summary>
    /// <returns>The left edge of the leftmost button.</returns>
    public static float DoLinkIcons(float right, float y, UpdateEntry entry)
    {
        var left = right;
        foreach (var link in UpdateDetails.For(entry).Links)
        {
            var icon = link.Icon == null ? Resources.UpdateHyperlink : link.Icon.Get();
            var iconRect = new Rect(
                right - (IconSpacing * (link.Position + 1)),
                y,
                IconSize,
                IconSize
            );
            left = Mathf.Min(left, iconRect.x);
            if (DoIconButton(iconRect, icon, link.Tooltip))
            {
                Application.OpenURL(link.Url);
            }
        }
        return left;
    }

    public static bool DoIconButton(Rect rect, Texture2D? icon, string? tooltip = null)
    {
        if (tooltip != null)
        {
            TooltipHandler.TipRegion(rect, tooltip);
        }
        return icon != null && Widgets.ButtonImage(rect, icon);
    }
}
