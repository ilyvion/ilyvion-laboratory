// FloatMenuDivider.cs
// Copyright (c) 2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UI;

/// <summary>
/// A line between the options of a <see cref="FloatMenu"/>, with or without a title for the options
/// below it. It can't be chosen, and clicking it leaves the menu open.
/// </summary>
/// <remarks>
/// A <see cref="FloatMenu"/> sorts its options by priority and puts disabled ones last, so give the
/// divider the priority of the options that it is between. In a <see cref="SearchableFloatMenu"/>,
/// dividers disappear while the player searches.
/// </remarks>
/// <param name="title">The text before the line, or <see langword="null"/> for none.</param>
/// <param name="priority">Where the divider is placed among the options of its menu.</param>
/// <param name="orderInPriority">
/// Where the divider is placed among the options with the same priority. Higher ones come first.
/// </param>
// The game replaces an empty text with '(missing label)', but trims the space that is used here. An
// option without an action would be disabled, and sorted below all others.
[SinceVersion(0, 40, 0)]
[method: SinceVersion(0, 40, 0)]
public sealed class FloatMenuDivider(
    string? title = null,
    MenuOptionPriority priority = MenuOptionPriority.Default,
    int orderInPriority = 0
)
    : FloatMenuOption(
        string.IsNullOrEmpty(title) ? " " : title,
        action: () => { },
        priority,
        orderInPriority: orderInPriority
    )
{
    private const float HeightWithoutTitle = 9f;
    private const float SideMargin = 6f;
    private const float VerticalTitleMargin = 2f;
    private const float TitleGap = 6f;
    private const float MinLineLength = 20f;
    private const float LineAlpha = 0.4f;

    private bool HasTitle => !Label.NullOrEmpty();

    /// <summary>
    /// Gives the divider its own size. The game calculates the size of an option as if it were one
    /// that can be chosen whenever it is put in a menu.
    /// </summary>
    internal void UpdateSize()
    {
        if (!HasTitle)
        {
            cachedRequiredHeight = HeightWithoutTitle;
            cachedRequiredWidth = 0f;
            return;
        }

        using var font = GUIScope.Font(GameFont.Tiny);
        cachedRequiredHeight =
            (2f * VerticalTitleMargin) + Text.CalcHeight(Label, MaxWidth - (2f * SideMargin));
        cachedRequiredWidth = (2f * SideMargin) + Text.CalcSize(Label).x + TitleGap + MinLineLength;
    }

    /// <inheritdoc/>
    public override bool DoGUI(Rect rect, bool colonistOrdering, FloatMenu? floatMenu)
    {
        // A menu closes on a click that nothing in it uses.
        if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition))
        {
            Event.current.Use();
        }

        if (tooltip is { } tip)
        {
            TooltipHandler.TipRegion(rect, tip);
        }

        using (GUIScope.Color(ColorBGActive * GUI.color))
        {
            GUI.DrawTexture(rect, BaseContent.WhiteTex);
        }
        DrawBorder(rect);

        var inner = new Rect(
            rect.x + SideMargin,
            rect.y,
            rect.width - (2f * SideMargin),
            rect.height
        );
        var lineX = HasTitle ? DrawTitle(inner) + TitleGap : inner.x;
        if (lineX < inner.xMax)
        {
            var color = ColorTextDisabled * GUI.color;
            color.a *= LineAlpha;
            using var _ = GUIScope.Color(color);
            Widgets.DrawLineHorizontal(lineX, Mathf.Floor(rect.center.y), inner.xMax - lineX);
        }
        return false;
    }

    /// <summary>
    /// Draws the border of an option. In one that is too low for the corners of the texture, the game
    /// makes them smaller, which loses their lines.
    /// </summary>
    private static void DrawBorder(Rect rect)
    {
        var atlas = TexUI.FloatMenuOptionBG;
        if (rect.height >= atlas.width / 2f)
        {
            Widgets.DrawAtlas(rect, atlas);
        }
        else if (Event.current.type == EventType.Repaint)
        {
            foreach (var (part, uv) in BorderParts(rect, atlas.width, Prefs.UIScale))
            {
                Widgets.DrawTexturePart(part, uv, atlas);
            }
        }
    }

    /// <summary>
    /// The parts of the border of an option that is too low for the texture's corners: the outer ends
    /// of the corners at their full size, and what is between them. The coordinates in the texture
    /// are from the top, as in <see cref="Widgets.DrawTexturePart"/>.
    /// </summary>
    /// <param name="rect">The option.</param>
    /// <param name="atlasWidth">The width of the texture, a quarter of which is a corner.</param>
    /// <param name="scale">The UI scale. All edges are between two pixels of the screen.</param>
    internal static (Rect Rect, Rect Uv)[] BorderParts(Rect rect, float atlasWidth, float scale)
    {
        var x = Floor(Mathf.Round(rect.x));
        var right = Ceil(Mathf.Round(rect.x) + Mathf.Round(rect.width));
        var y = Floor(Mathf.Round(rect.y));
        var bottom = Ceil(Mathf.Round(rect.y) + Mathf.Round(rect.height));
        var middle = Ceil((y + bottom) / 2f);

        var corner = Ceil(atlasWidth / 4f);
        var cornerWidth = Mathf.Min(corner, (right - x) / 2f);
        var upperUv = 0.25f * (middle - y) / corner;
        var lowerUv = 0.25f * (bottom - middle) / corner;

        var parts = new (Rect Rect, Rect Uv)[6];
        AddColumn(0, x, x + cornerWidth, 0f, 0.25f);
        AddColumn(2, x + cornerWidth, right - cornerWidth, 0.25f, 0.75f);
        AddColumn(4, right - cornerWidth, right, 0.75f, 1f);
        return parts;

        void AddColumn(int index, float left, float end, float leftUv, float endUv)
        {
            parts[index] = (
                Rect.MinMaxRect(left, y, end, middle),
                Rect.MinMaxRect(leftUv, 0f, endUv, upperUv)
            );
            parts[index + 1] = (
                Rect.MinMaxRect(left, middle, end, bottom),
                Rect.MinMaxRect(leftUv, 1f - lowerUv, endUv, 1f)
            );
        }

        float Floor(float value)
        {
            return Mathf.Floor(value * scale) / scale;
        }

        float Ceil(float value)
        {
            return Mathf.Ceil(value * scale) / scale;
        }
    }

    /// <summary>Draws the title, and returns where it ends.</summary>
    private float DrawTitle(Rect rect)
    {
        using var color = GUIScope.Color(ColorTextDisabled * GUI.color);
        using var font = GUIScope.Font(GameFont.Tiny);
        using var anchor = GUIScope.TextAnchor(TextAnchor.MiddleLeft);
        Widgets.Label(rect, Label);
        return rect.x + TextCache.Size(Label).x;
    }
}
