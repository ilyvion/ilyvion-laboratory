// UpdateDetails.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// A texture that is looked up by its path on first use and then kept, including when there is
/// none. It is looked up again if the game destroys it, which changing the language does.
/// </summary>
internal sealed class LazyTexture(string path, Func<string, Texture2D?> load)
{
    private bool _isMissing;
    private Texture2D? _texture;

    public LazyTexture(string path)
        : this(path, path => ContentFinder<Texture2D>.Get(path, false)) { }

    public Texture2D? Get()
    {
        // Unity's == also considers a destroyed texture null.
        if (_texture == null && !_isMissing)
        {
            _texture = load(path);
            _isMissing = _texture == null;
        }
        return _texture;
    }

    public static LazyTexture? FromPath(string? path) =>
        path.NullOrEmpty() ? null : new LazyTexture(path!);
}

/// <summary>
/// A link button of <see cref="UpdateDetails"/>. <paramref name="Icon"/> is null for a link that
/// uses the default icon.
/// </summary>
internal readonly record struct UpdateDetailsLink(
    int Position,
    string Url,
    string Tooltip,
    LazyTexture? Icon
);

internal readonly record struct UpdateDetailsItem(
    MarkdownText? Header,
    List<MarkdownBlock>? Text,
    LazyTexture? Image
);

/// <summary>
/// What the details panel shows for an <see cref="UpdateEntry"/>, with its Markdown parsed, so that
/// it isn't parsed on every GUI event.
/// </summary>
internal sealed class UpdateDetails
{
    private static UpdateDetails? _latest;

    private readonly UpdateEntry _entry;

    public LazyTexture? Banner { get; }
    public List<UpdateDetailsLink> Links { get; } = [];
    public List<UpdateDetailsItem> Items { get; }

    private UpdateDetails(UpdateEntry entry)
    {
        _entry = entry;
        Banner = LazyTexture.FromPath(entry.Banner);

        var links = entry.Links ?? [];
        if (!entry.LinkUrl.NullOrEmpty())
        {
            links = [.. links, new UpdateLink { linkUrl = entry.LinkUrl }];
        }
        for (var i = 0; i < links.Count; i++)
        {
            var link = links[i];
            if (!link.linkUrl.NullOrEmpty())
            {
                Links.Add(
                    new UpdateDetailsLink(
                        i,
                        link.linkUrl!,
                        link.linkLabel.NullOrEmpty() ? link.linkUrl! : link.linkLabel!,
                        LazyTexture.FromPath(link.linkTex)
                    )
                );
            }
        }

        Items =
        [
            .. entry.ContentList.Select(item => new UpdateDetailsItem(
                item.header.NullOrEmpty() ? null : MarkdownLite.ToText(item.header!),
                item.text.NullOrEmpty() ? null : MarkdownLite.ToBlocks(item.text!),
                LazyTexture.FromPath(item.image)
            )),
        ];
    }

    /// <summary>
    /// The details of <paramref name="entry"/>. Those of the latest entry asked for are kept.
    /// </summary>
    public static UpdateDetails For(UpdateEntry entry)
    {
        if (_latest == null || !ReferenceEquals(_latest._entry, entry))
        {
            _latest = new UpdateDetails(entry);
        }
        return _latest;
    }
}
