// SearchableFloatMenu.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UI;

/// <summary>
/// A <see cref="FloatMenu"/> with a search field above its options, which leaves only the options
/// whose text contains what the player types.
/// </summary>
/// <remarks>
/// A <see cref="FloatSubMenu"/> also stays when an option inside it matches. While there is text in
/// the field, <see cref="FloatMenu.vanishIfMouseDistant"/> is off, since the menu can shrink away from
/// the mouse.
/// </remarks>
[SinceVersion(0, 38, 0)]
public class SearchableFloatMenu : FloatMenu
{
    private const float FieldMargin = 2f;
    private const float FieldHeight = QuickSearchWidget.WidgetHeight + (2f * FieldMargin);

    /// <summary>Leaves room for some text between the field's icon and its clear button.</summary>
    private const float MinWidth = 160f;

    private readonly List<FloatMenuOption> allOptions;
    private readonly SearchFieldSpace fieldSpace;

    private bool isFocusPending;
    private bool isResizePending;

    /// <summary>The menu's own settings, while the search overrides them.</summary>
    private bool? ownVanishSetting;
    private bool? ownCameraSetting;

    /// <summary>Creates a menu with a search field and <paramref name="options"/>.</summary>
    /// <param name="options">The options of the menu.</param>
    /// <param name="title">The text above the menu. Without any, the menu has no title.</param>
    /// <param name="needSelection">
    /// Whether the menu closes when the player no longer has exactly one thing selected.
    /// </param>
    [SinceVersion(0, 38, 0)]
    public SearchableFloatMenu(
        List<FloatMenuOption> options,
        string title = "",
        bool needSelection = false
    )
        : base(options, title, needSelection)
    {
        allOptions = [.. this.options];

        // As wide as the widest option, so that the menu's columns keep their width while searching.
        var width = allOptions.Select(option => option.RequiredWidth).Append(MinWidth).Max();
        fieldSpace = new SearchFieldSpace(
            Mathf.Round(Mathf.Min(width, FloatMenuOption.MaxWidth)),
            FieldHeight
        );
        this.options.Insert(0, fieldSpace);
    }

    /// <summary>
    /// Whether the player can type in the search field as soon as the menu opens, without clicking it
    /// first. While the field has the focus, keys that the game uses go to the field. On by default.
    /// </summary>
    [SinceVersion(0, 38, 0)]
    public bool FocusSearchOnOpen { get; set; } = true;

    internal QuickSearchWidget Search { get; } = new();

    /// <inheritdoc/>
    public override void PostOpen()
    {
        base.PostOpen();
        isFocusPending = FocusSearchOnOpen;
    }

    /// <inheritdoc/>
    public override void WindowOnGUI()
    {
        // The top left corner stays where it is, and with it the search field.
        if (isResizePending)
        {
            isResizePending = false;
            windowRect.size = InitialSize;
        }
        base.WindowOnGUI();
    }

    /// <inheritdoc/>
    public override void DoWindowContents(Rect rect)
    {
        // Drawn before the options and their scroll view, which come and go while the player types,
        // since the field loses the focus when the number of controls before it changes.
        DrawSearchField();
        base.DoWindowContents(rect);
    }

    /// <inheritdoc/>
    // Closing would lose the search. Not using the event would let it reach a window below.
    public override void OnAcceptKeyPressed() => Event.current.Use();

    /// <summary>Shows only the options that match the search.</summary>
    internal void UpdateMatches()
    {
        // The option that an open submenu belongs to can disappear.
        FloatSubMenu.CloseSubMenuOf(this);

        var isActive = Search.filter.Active;
        options =
        [
            fieldSpace,
            .. isActive ? allOptions.Where(option => Matches(option, Search.filter)) : allOptions,
        ];
        Search.noResultsMatched = options.Count == 1;
        scrollPosition = Vector2.zero;
        isResizePending = true;
        Override(ref vanishIfMouseDistant, ref ownVanishSetting, isActive, value: false);
    }

    private static bool Matches(FloatMenuOption option, QuickSearchFilter filter) =>
        filter.Matches(option.Label)
        || (option is FloatSubMenu subMenu && subMenu.Options.Any(o => Matches(o, filter)));

    private void DrawSearchField()
    {
        var rect = new Rect(
            -scrollPosition.x,
            -scrollPosition.y,
            fieldSpace.RequiredWidth,
            fieldSpace.RequiredHeight
        );
        using (GUIScope.Color(FloatMenuOption.ColorBGActive * baseColor))
        {
            GUI.DrawTexture(rect, BaseContent.WhiteTex);
        }
        using (GUIScope.Color(baseColor))
        {
            Widgets.DrawAtlas(rect, TexUI.FloatMenuOptionBG);
        }

        Search.OnGUI(rect.ContractedBy(FieldMargin), UpdateMatches);

        if (isFocusPending)
        {
            GUI.FocusControl(Search.controlName);
        }
        var isFocused = Search.CurrentlyFocused();
        isFocusPending &= !isFocused;

        // Before 1.4, the game doesn't stop the keys that move the camera while the player types.
        Override(ref preventCameraMotion, ref ownCameraSetting, isFocused, value: true);

        // A menu closes on a click that nothing in it uses.
        if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition))
        {
            Event.current.Use();
        }
    }

    /// <summary>Sets a setting to a value while a condition holds, and restores it afterwards.</summary>
    private static void Override(ref bool setting, ref bool? own, bool condition, bool value)
    {
        if (condition)
        {
            own ??= setting;
            setting = value;
        }
        else if (own is { } original)
        {
            setting = original;
            own = null;
        }
    }

    /// <summary>
    /// Makes the game reserve room for the search field when it calculates the menu's size and places
    /// the options. The menu draws the field there itself.
    /// </summary>
    private sealed class SearchFieldSpace : FloatMenuOption
    {
        internal SearchFieldSpace(float width, float height)
            : base(" ", action: null)
        {
            cachedRequiredWidth = width;
            cachedRequiredHeight = height;
        }

        public override bool DoGUI(Rect rect, bool colonistOrdering, FloatMenu? floatMenu) => false;
    }
}
