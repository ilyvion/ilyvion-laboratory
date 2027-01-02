// ChooseDefWindow.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory.UI;

/// <summary>A choice in a <see cref="ChooseDefWindow"/>.</summary>
/// <param name="Label">The text of the choice.</param>
/// <param name="Def">The def to choose, or <see langword="null"/> to choose none.</param>
/// <param name="IsChosen">Whether it is the current choice.</param>
/// <param name="Choose">Makes it the current choice.</param>
internal sealed record DefChoice(string Label, Def? Def, bool IsChosen, Action Choose);

/// <summary>A searchable list of defs, of which the player chooses one.</summary>
internal sealed class ChooseDefWindow : Window
{
    private const float TitleHeight = 40f;
    private const float RowHeight = 30f;
    private const float IconSize = 26f;
    private const float Gap = 10f;

    private readonly string _title;
    private readonly IReadOnlyList<DefChoice> _choices;
    private readonly ScrollViewStatus _scrollStatus = new();

    public ChooseDefWindow(string title, IReadOnlyList<DefChoice> choices)
    {
        _title = title;
        _choices = choices;
        Matches = choices;

        doCloseX = true;
        absorbInputAroundWindow = true;
        closeOnClickedOutside = true;
    }

    public override Vector2 InitialSize =>
        new(Mathf.Min(460f, Verse.UI.screenWidth), Mathf.Min(600f, Verse.UI.screenHeight));

    internal QuickSearchWidget Search { get; } = new();

    /// <summary>The choices that match the search.</summary>
    internal IReadOnlyList<DefChoice> Matches { get; private set; }

    /// <summary>Finds the choices whose label or def name matches the search.</summary>
    internal void UpdateMatches()
    {
        Matches = Search.filter.Active
            ?
            [
                .. _choices.Where(choice =>
                    Search.filter.Matches(choice.Label)
                    || (choice.Def is { } def && Search.filter.Matches(def.defName))
                ),
            ]
            : _choices;
        Search.noResultsMatched = Matches.Count == 0;
        _scrollStatus.Position = Vector2.zero;
    }

    public override void DoWindowContents(Rect inRect)
    {
        using var font = GUIScope.Font(GameFont.Small);
        using (GUIScope.Font(GameFont.Medium))
        {
            Widgets.Label(inRect.TakeTopPart(TitleHeight), _title);
        }
        Search.OnGUI(inRect.TakeTopPart(QuickSearchWidget.WidgetHeight), UpdateMatches);
        _ = inRect.TakeTopPart(Gap);

        if (Matches.Count == 0)
        {
            Widgets.Label(inRect, LanguageData.Settings.NoDefsFound);
            return;
        }

        using var scrollView = GUIScope.ScrollView(inRect, _scrollStatus);
        scrollView.Height = Matches.Count * RowHeight;
        scrollView.VisibleRange(Matches.Count, RowHeight, out var first, out var end);
        for (var i = first; i < end; i++)
        {
            DrawChoice(
                new Rect(0f, i * RowHeight, scrollView.ViewRect.width, RowHeight),
                Matches[i]
            );
        }
    }

    private void DrawChoice(Rect rect, DefChoice choice)
    {
        if (choice.IsChosen)
        {
            Widgets.DrawHighlightSelected(rect);
        }
        Widgets.DrawHighlightIfMouseover(rect);

        var iconRect = new Rect(rect.x + 2f, rect.y + 2f, IconSize, IconSize);
        if (choice.Def is BuildableDef { uiIcon: { } icon } && icon != BaseContent.BadTex)
        {
            Widgets.DefIcon(iconRect, choice.Def);
        }

        var labelRect = rect;
        labelRect.xMin = iconRect.xMax + Gap;
        using (GUIScope.TextAnchor(TextAnchor.MiddleLeft))
        {
            Widgets.Label(labelRect, choice.Label);
        }

        if (choice.Def is { } def)
        {
            // Several defs can have the same label.
            TooltipHandler.TipRegion(
                rect,
                def.modContentPack is { } mod ? $"{def.defName} ({mod.Name})" : def.defName
            );
        }
        if (Widgets.ButtonInvisible(rect))
        {
            choice.Choose();
            Close();
        }
    }
}
