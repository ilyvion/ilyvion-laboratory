// SearchableFloatMenu.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UI;

/// <summary>
/// A <see cref="FloatMenu"/> with a search field above its options, which leaves only the options
/// whose text contains what the player types.
/// </summary>
/// <remarks>
/// When only one option matches, Enter chooses it, or opens it if it is a <see cref="FloatSubMenu"/>.
/// After choosing a <see cref="FloatMenuToggleOption"/>, the menu stays open.
/// <para>
/// A <see cref="FloatSubMenu"/> also stays when an option inside it matches. It then opens with only
/// the options that match, and Enter chooses among them in the same way. If the text of the submenu
/// itself matches, it opens with all of its options.
/// </para>
/// <para>
/// While there is text in the field, <see cref="FloatMenu.vanishIfMouseDistant"/> is off, since the
/// menu can shrink away from the mouse.
/// </para>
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

    /// <summary>The size of the text of all options, also those that the search hides.</summary>
    private FloatMenuSizeMode sizeMode;

    private bool isFocusPending;
    private bool isResizePending;

    /// <summary>How far the menu was moved to keep it on the screen after it grew.</summary>
    private Vector2 screenShift;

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
        sizeMode = SizeMode;
        fieldSpace = new SearchFieldSpace(GetFieldWidth(), FieldHeight);
        this.options.Insert(0, fieldSpace);
    }

    /// <summary>
    /// Whether the player can type in the search field as soon as the menu opens, without clicking it
    /// first. While the field has the focus, keys that the game uses go to the field. On by default.
    /// </summary>
    [SinceVersion(0, 38, 0)]
    public bool FocusSearchOnOpen { get; set; } = true;

    internal QuickSearchWidget Search { get; } = new();

    /// <summary>The option that is left by the search, if it is the only one.</summary>
    // The first option is the space for the search field.
    internal FloatMenuOption? OnlyMatch =>
        Search.filter.Active && options.Count == 2 ? options[1] : null;

    /// <inheritdoc/>
    public override void PostOpen()
    {
        base.PostOpen();
        isFocusPending = FocusSearchOnOpen;
    }

    /// <inheritdoc/>
    public override void WindowOnGUI()
    {
        if (isResizePending)
        {
            isResizePending = false;
            Resize();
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
    public override void OnAcceptKeyPressed()
    {
        Event.current.Use();
        Choose(OnlyMatch, this, rootMenu: this);
    }

    /// <summary>Shows only the options that match the search.</summary>
    internal void UpdateMatches()
    {
        // The option that an open submenu belongs to can disappear.
        FloatSubMenu.CloseSubMenuOf(this);

        var isActive = Search.filter.Active;
        options =
        [
            .. isActive ? allOptions.Where(option => Matches(option, Search.filter)) : allOptions,
        ];
        // The size goes by the number of options, so the space for the search field is added later.
        UpdateSizeMode();
        options.Insert(0, fieldSpace);
        Search.noResultsMatched = options.Count == 1;
        scrollPosition = Vector2.zero;
        isResizePending = true;
        Override(ref vanishIfMouseDistant, ref ownVanishSetting, isActive, value: false);
    }

    /// <summary>
    /// Whether the option or, for a submenu, an option inside it matches. A divider never does.
    /// </summary>
    internal static bool Matches(FloatMenuOption option, QuickSearchFilter filter) =>
        option is not FloatMenuDivider
        && (
            filter.Matches(option.Label)
            || (option is FloatSubMenu subMenu && subMenu.Options.Any(o => Matches(o, filter)))
        );

    /// <summary>Does what a click on the option does, if there is one and it isn't disabled.</summary>
    /// <param name="option">The option to choose.</param>
    /// <param name="menu">The menu that the option is in.</param>
    /// <param name="rootMenu">The menu that closes, and with it the submenus opened from it.</param>
    internal static void Choose(FloatMenuOption? option, FloatMenu menu, FloatMenu rootMenu)
    {
        if (option is null or { Disabled: true })
        {
            return;
        }

        if (option is FloatSubMenu subMenu)
        {
            subMenu.OpenWhenDrawn();
            return;
        }

        if (option.tutorTag != null && !TutorSystem.AllowAction(option.tutorTag))
        {
            return;
        }
        option.Chosen(menu.givesColonistOrders, menu);
        if (option.tutorTag != null)
        {
            TutorSystem.Notify_Event(option.tutorTag);
        }
        // The menu can find the option to be no longer valid, and disable it when it is chosen.
        if (option is FloatMenuToggleOption { Disabled: false })
        {
            return;
        }
        _ = Find.WindowStack.TryRemove(rootMenu);
    }

    /// <summary>Gives the text of the options the size that the game uses for this many.</summary>
    private void UpdateSizeMode()
    {
        if (SizeMode == sizeMode)
        {
            return;
        }

        sizeMode = SizeMode;
        foreach (var option in allOptions)
        {
            option.SetSizeMode(sizeMode);
        }
        fieldSpace.SetWidth(GetFieldWidth());
    }

    /// <summary>
    /// As wide as the widest option, so that the menu's columns keep their width while searching, as
    /// long as the size of the text stays the same.
    /// </summary>
    private float GetFieldWidth()
    {
        var width = allOptions.Select(option => option.RequiredWidth).Append(MinWidth).Max();
        return Mathf.Round(Mathf.Min(width, FloatMenuOption.MaxWidth));
    }

    /// <summary>
    /// Fits the menu to its options. Its top left corner stays where it is, and with it the search
    /// field, unless the menu would reach over the edge of the screen.
    /// </summary>
    private void Resize()
    {
        var size = InitialSize;
        var unshifted = windowRect.position - screenShift;
        var position = new Vector2(
            Mathf.Min(unshifted.x, Verse.UI.screenWidth - size.x),
            Mathf.Min(unshifted.y, Verse.UI.screenHeight - size.y)
        );
        screenShift = position - unshifted;
        windowRect = new Rect(position, size);
    }

    /// <summary>
    /// Draws the empty search field as <see cref="QuickSearchWidget"/> does, but as transparent as
    /// the menu. The widget itself is always opaque. The field is drawn without the focus that it may
    /// have, since the game draws the text cursor of a focused field opaque.
    /// </summary>
    private void DrawFadedSearch(Rect rect)
    {
        const float IconSpace = QuickSearchWidget.IconSize + (2f * QuickSearchWidget.IconMargin);

        // Before 1.5, the field always leaves room for the clear button.
#if v1_5_OR_GREATER
        const float SpaceBesideField = IconSpace;
#else
        const float SpaceBesideField = 2f * IconSpace;
#endif
        using var color = GUIScope.Color(baseColor);
        using var font = GUIScope.Font(GameFont.Small);
        GUI.DrawTexture(
            new Rect(
                rect.x + QuickSearchWidget.IconMargin,
                rect.center.y - (QuickSearchWidget.IconSize / 2f),
                QuickSearchWidget.IconSize,
                QuickSearchWidget.IconSize
            ),
            TexButton.Search
        );
        var focused = GUIUtility.keyboardControl;
        GUIUtility.keyboardControl = 0;
        try
        {
            GUI.SetNextControlName(Search.controlName);
            _ = Widgets.TextField(
                new Rect(rect.x + IconSpace, rect.y, rect.width - SpaceBesideField, rect.height),
                ""
            );
        }
        finally
        {
            GUIUtility.keyboardControl = focused;
        }
    }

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

        // Only for drawing, so that the widget still handles all input.
        if (Event.current.type == EventType.Repaint && baseColor.a < 1f && !Search.filter.Active)
        {
            DrawFadedSearch(rect.ContractedBy(FieldMargin));
        }
        else
        {
            Search.OnGUI(rect.ContractedBy(FieldMargin), UpdateMatches);
        }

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

        internal void SetWidth(float width) => cachedRequiredWidth = width;

        public override bool DoGUI(Rect rect, bool colonistOrdering, FloatMenu? floatMenu) => false;
    }
}
