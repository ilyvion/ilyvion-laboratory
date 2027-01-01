// FloatSubMenu.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

namespace ilyvion.Laboratory.UI;

/// <summary>
/// An option in a <see cref="FloatMenu"/> that opens another menu beside it when the mouse is moved
/// over it or it is clicked. The options of that menu can be submenus too.
/// </summary>
/// <remarks>
/// It works in any <see cref="FloatMenu"/>. Choosing an option in a submenu closes all of the menus,
/// except for a <see cref="FloatMenuToggleOption"/>, which leaves them open.
/// While a submenu is open, <see cref="FloatMenu.vanishIfMouseDistant"/> is off for the menu that it
/// was opened from, and the menus fade and close together as the mouse moves away from all of them.
/// <para>
/// In a <see cref="SearchableFloatMenu"/>, the submenu opens with only the options that match the
/// search, unless the text of this option matches too.
/// </para>
/// </remarks>
[SinceVersion(0, 37, 0)]
public sealed class FloatSubMenu : FloatMenuOption
{
    private const float ArrowSize = 16f;
    private const float ArrowAlpha = 0.6f;

    private readonly List<FloatMenuOption> options;

    /// <summary>The menu that is drawing this option, and where on the screen it draws it.</summary>
    private (FloatMenu Menu, Rect ScreenRect)? drawing;

    /// <summary>The menu in which the mouse was over this option when it was last drawn.</summary>
    private FloatMenu? hoveredIn;

    private SubMenuWindow? subMenu;

    private bool isOpenRequested;

    /// <summary>
    /// Whether the submenu was opened without the mouse, which hasn't been over this option since.
    /// </summary>
    private bool isOpenedWithoutMouse;

    /// <summary>Creates an option that opens a menu with <paramref name="options"/>.</summary>
    /// <param name="label">The text of the option.</param>
    /// <param name="options">
    /// The options in the submenu. Without any, this option is disabled.
    /// </param>
    /// <param name="priority">Where this option is placed among the others in its menu.</param>
    /// <param name="orderInPriority">
    /// Where this option is placed among those with the same priority. Higher ones come first.
    /// </param>
    [SinceVersion(0, 37, 0)]
    public FloatSubMenu(
        string label,
        IEnumerable<FloatMenuOption> options,
        MenuOptionPriority priority = MenuOptionPriority.Default,
        int orderInPriority = 0
    )
        : base(
            label,
            action: null,
            priority,
            extraPartWidth: ArrowSize,
            orderInPriority: orderInPriority
        )
    {
        ArgumentNullException.ThrowIfNull(options);

        this.options = [.. options];
        if (this.options.Count > 0)
        {
            action = OpenFromAction;
        }
    }

    internal bool IsSubMenuOpen => subMenu is { IsOpen: true };

    /// <summary>The options in the submenu.</summary>
    internal IReadOnlyList<FloatMenuOption> Options => options;

    /// <summary>Closes the submenu that is open beside <paramref name="menu"/>, if any.</summary>
    internal static void CloseSubMenuOf(FloatMenu menu) =>
        Find
            .WindowStack.Windows.OfType<SubMenuWindow>()
            .FirstOrDefault(window => window.ParentMenu == menu)
            ?.Close(doCloseSound: false);

    /// <summary>
    /// Opens the submenu the next time that this option is drawn, since its place isn't known before.
    /// It stays open wherever the mouse is, until the mouse has been over this option.
    /// </summary>
    internal void OpenWhenDrawn() => isOpenRequested = true;

    /// <inheritdoc/>
    public override bool DoGUI(Rect rect, bool colonistOrdering, FloatMenu? floatMenu)
    {
        if (floatMenu == null)
        {
            return base.DoGUI(rect, colonistOrdering, floatMenu);
        }

        // GUIToScreenPoint is wrong inside windows when the UI scale isn't 1.
        var topLeft = floatMenu.windowRect.position + rect.position - floatMenu.scrollPosition;
        drawing = (floatMenu, new Rect(topLeft.x, topLeft.y, rect.width, rect.height - 1f));
        bool chosen;
        try
        {
            if (Event.current.type == EventType.Repaint)
            {
                UpdateHover(floatMenu, drawing.Value.ScreenRect);
            }

            // Opening a submenu gives no order, so it doesn't make the sound of one.
            chosen = base.DoGUI(rect, colonistOrdering: false, floatMenu);
            if (isOpenRequested)
            {
                isOpenRequested = false;
                isOpenedWithoutMouse = true;
                Chosen(colonistOrdering: false, floatMenu);
                chosen = true;
            }
        }
        finally
        {
            drawing = null;
        }

        if (IsSubMenuOpen)
        {
            Widgets.DrawHighlight(rect);
        }
        DrawArrow(rect);

        // The menu closes when this returns true, as it also does for a click on a disabled option.
        return chosen && Disabled;
    }

    /// <summary>
    /// How opaque <paramref name="menu"/> is, from 0 to 1, going by how far the mouse is from it and
    /// the menus that are open together with it. <see langword="null"/> if it has no open submenu and
    /// isn't one, or if the menus don't vanish.
    /// </summary>
    internal static float? GetOpacity(FloatMenu menu)
    {
        var windows = Find.WindowStack;
        for (var i = 0; i < windows.Count; i++)
        {
            if (windows[i] is SubMenuWindow last && last.VanishesTogetherWith(menu))
            {
                return Mathf.Clamp01(1f - (last.GetMouseDistance() / SubMenuWindow.VanishDistance));
            }
        }
        return null;
    }

    private void UpdateHover(FloatMenu floatMenu, Rect screenRect)
    {
        var mouse = Verse.UI.MousePositionOnUIInverted;
        var isOverMenu = Find.WindowStack.GetWindowAt(mouse) == floatMenu;
        var isOver = !Disabled && isOverMenu && screenRect.Contains(mouse);

        isOpenedWithoutMouse &= !isOver;

        // Only entering the option opens the submenu, so that it stays closed after pressing Esc.
        if (isOver && hoveredIn != floatMenu)
        {
            OpenSubMenu(floatMenu, screenRect);
        }
        else if (isOverMenu && !isOver && !isOpenedWithoutMouse)
        {
            CloseSubMenu();
        }
        hoveredIn = isOver ? floatMenu : null;
    }

    private void OpenFromAction()
    {
        if (drawing is var (menu, screenRect))
        {
            OpenSubMenu(menu, screenRect);
        }
        else
        {
            // Something other than a float menu, which has no place for a submenu, ran the action.
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }

    private void OpenSubMenu(FloatMenu parentMenu, Rect screenRect)
    {
        if (IsSubMenuOpen)
        {
            return;
        }

        // The submenu takes over the parent's settings while it is open, so there can only be one.
        CloseSubMenuOf(parentMenu);

        subMenu = new SubMenuWindow(this, parentMenu, screenRect, GetFilterFor(parentMenu));
        Find.WindowStack.Add(subMenu);
    }

    /// <summary>
    /// The search that the options of the submenu have to match, or <see langword="null"/> to show all
    /// of them, as when this option or a submenu that it is in matches the search itself.
    /// </summary>
    private QuickSearchFilter? GetFilterFor(FloatMenu parentMenu)
    {
        var filter = parentMenu switch
        {
            SearchableFloatMenu { Search.filter: { Active: true } active } => active,
            SubMenuWindow parent => parent.Filter,
            _ => null,
        };
        return filter?.Matches(Label) == false ? filter : null;
    }

    private void CloseSubMenu()
    {
        subMenu?.Close(doCloseSound: false);
        subMenu = null;
    }

    private static void DrawArrow(Rect rect)
    {
        var arrowRect = new Rect(
            rect.xMax - ArrowSize,
            rect.center.y - (ArrowSize / 2f),
            ArrowSize,
            ArrowSize
        );
        var color = GUI.color;
        color.a *= ArrowAlpha;
        using var _ = GUIScope.Color(color);
        GUI.DrawTexture(arrowRect, TexButton.Reveal);
    }

    internal sealed class SubMenuWindow : FloatMenu
    {
        /// <summary>The distance at which the game closes a float menu.</summary>
        internal const float VanishDistance = 95f;

        /// <summary>How far outside a menu the game starts to measure the distance.</summary>
        private const float VanishMargin = 5f;

        private readonly FloatSubMenu owner;
        private readonly Rect ownerScreenRect;

        /// <summary>
        /// Whether to close all of the menus when the mouse is far away from them. Only on for the
        /// last one, since the mouse can be in a submenu that is far away from this one.
        /// </summary>
        private bool vanishWithParents;
        private bool parentVanished;

        internal SubMenuWindow(
            FloatSubMenu owner,
            FloatMenu parentMenu,
            Rect ownerScreenRect,
            QuickSearchFilter? filter
        )
            : base(
                filter == null
                    ? owner.options
                    : [.. owner.options.Where(o => SearchableFloatMenu.Matches(o, filter))]
            )
        {
            this.owner = owner;
            this.ownerScreenRect = ownerScreenRect;
            ParentMenu = parentMenu;
            Filter = filter;
            givesColonistOrders = parentMenu.givesColonistOrders;
            vanishIfMouseDistant = false;
            onlyOneOfTypeAllowed = false;
            // Before 1.7, only the focused window gets the keys, and with them the search field of a
            // SearchableFloatMenu. Enter and Esc go to the topmost window, wherever the focus is.
            focusWhenOpened = false;
            soundAppear = null;
        }

        internal FloatMenu ParentMenu { get; }

        /// <summary>The search that this menu's options match, if they were filtered.</summary>
        internal QuickSearchFilter? Filter { get; }

        private FloatMenu RootMenu =>
            ParentMenu is SubMenuWindow parent ? parent.RootMenu : ParentMenu;

        /// <summary>
        /// The only option in this menu, if the search also left nothing else in the menus that it was
        /// opened from.
        /// </summary>
        private FloatMenuOption? OnlyMatch
        {
            get
            {
                var parentMatch = ParentMenu switch
                {
                    SearchableFloatMenu menu => menu.OnlyMatch,
                    SubMenuWindow menu => menu.OnlyMatch,
                    _ => null,
                };
                if (parentMatch != owner)
                {
                    return null;
                }

                // Dividers are left when the text of the submenu itself matches.
                var choices = options.Where(option => option is not FloatMenuDivider).ToList();
                return choices.Count == 1 ? choices[0] : null;
            }
        }

        private static ref bool VanishSetting(FloatMenu menu) =>
            ref menu is SubMenuWindow subMenu
                ? ref subMenu.vanishWithParents
                : ref menu.vanishIfMouseDistant;

        protected override void SetInitialSizeAndPosition()
        {
            var size = InitialSize;
            windowRect = new Rect(
                FloatSubMenuPlacement.GetX(
                    ownerScreenRect.xMin,
                    ownerScreenRect.xMax,
                    size.x,
                    Verse.UI.screenWidth
                ),
                FloatSubMenuPlacement.GetY(ownerScreenRect.yMin, size.y, Verse.UI.screenHeight),
                size.x,
                size.y
            );
        }

        public override void PostOpen()
        {
            base.PostOpen();
            ref var parentSetting = ref VanishSetting(ParentMenu);
            parentVanished = parentSetting;
            vanishWithParents = parentSetting;
            parentSetting = false;
            ParentMenu.onCloseCallback += CloseWithParent;
        }

        public override void PostClose()
        {
            ParentMenu.onCloseCallback -= CloseWithParent;
            VanishSetting(ParentMenu) = parentVanished;
            base.PostClose();
        }

        private void CloseWithParent() => Close(doCloseSound: false);

        public override void DoWindowContents(Rect rect)
        {
            // The game still draws a window in the frame in which it was closed.
            if (!IsOpen)
            {
                return;
            }

            if (vanishWithParents && GetMouseDistance() > VanishDistance)
            {
                var root = RootMenu;
                root.Close(doCloseSound: false);
                root.Cancel();
                return;
            }

            base.DoWindowContents(rect);

            // The menu closes itself while it is drawn when the player is done with it. Pressing Esc
            // closes it at another time, and leaves the menu that it was opened from open.
            if (!IsOpen)
            {
                RootMenu.Close(doCloseSound: false);
            }
        }

        public override void OnAcceptKeyPressed()
        {
            if (RootMenu is not SearchableFloatMenu { Search.filter.Active: true })
            {
                base.OnAcceptKeyPressed();
                return;
            }

            // Closing would lose the player's place in the search.
            Event.current.Use();
            SearchableFloatMenu.Choose(OnlyMatch, this, RootMenu);
        }

        public override void PreOptionChosen(FloatMenuOption opt)
        {
            // Lets a menu that checks whether its options are still valid check the submenu's option.
            ParentMenu.PreOptionChosen(owner);
            if (owner.Disabled)
            {
                opt.Disabled = true;
            }
            base.PreOptionChosen(opt);
        }

        /// <summary>
        /// Whether this is the last of the open menus, they vanish when the mouse is far away, and
        /// <paramref name="menu"/> is one of them.
        /// </summary>
        internal bool VanishesTogetherWith(FloatMenu menu) =>
            vanishWithParents && IsOrOpenedFrom(menu);

        private bool IsOrOpenedFrom(FloatMenu menu) =>
            this == menu
            || ParentMenu == menu
            || (ParentMenu is SubMenuWindow parent && parent.IsOrOpenedFrom(menu));

        /// <summary>How far the mouse is from the nearest of this menu and its parents.</summary>
        internal float GetMouseDistance() =>
            Math.Min(
                GetMouseDistanceFrom(this),
                ParentMenu is SubMenuWindow parent
                    ? parent.GetMouseDistance()
                    : GetMouseDistanceFrom(ParentMenu)
            );

        private static float GetMouseDistanceFrom(FloatMenu menu) =>
            GenUI.DistFromRect(
                menu.windowRect.ExpandedBy(VanishMargin),
                Verse.UI.MousePositionOnUIInverted
            );
    }
}
