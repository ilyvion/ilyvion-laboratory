// DeclaredSettings.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory;

/// <summary>
/// Mod settings that are declared once, as <see cref="Setting{T}"/> fields, and are saved, drawn and
/// reset by the library.
/// </summary>
/// <remarks>
/// <para>
/// Each setting is an instance field with an initializer, and they are drawn in the order they are
/// declared, those of a base class first:
/// </para>
/// <code>
/// internal sealed class MySettings : DeclaredSettings
/// {
///     public readonly Setting&lt;bool&gt; ShowWarnings = new("showWarnings", true);
///     public readonly Setting&lt;int&gt; MaxDistance = new("maxDistance", 20) { Min = 5, Max = 50 };
/// }
/// </code>
/// <para>
/// An <see cref="IlyvionMod"/> draws them on its settings page once it has loaded them with
/// <see cref="Mod.GetSettings{T}"/>. Other mods call <see cref="DrawPage(Rect)"/> in
/// <see cref="Mod.DoSettingsWindowContents"/>.
/// </para>
/// <para>
/// To draw all settings of a type in the mod's own way, call <see cref="RegisterEditor{T}"/> in the
/// constructor.
/// </para>
/// <para>
/// A page with many settings has a search box. With <see cref="Setting{T}.Section"/>, the settings
/// are divided into tabs.
/// </para>
/// <para>
/// To keep two settings consistent, let each correct the other once the player is done changing it,
/// in the constructor of the settings class. Loading doesn't run these callbacks, and the settings
/// file may have been edited, so also correct one of them when it is loaded:
/// </para>
/// <code>
/// Lower.OnChangeFinished = lower => Upper.Value = Math.Max(lower, Upper);
/// Upper.OnChangeFinished = upper => Lower.Value = Math.Min(upper, Lower);
/// Lower.OnLoaded = lower => Upper.Value = Math.Max(lower, Upper);
/// </code>
/// <para>
/// When the player pastes settings on the page, the text is loaded into a new instance of the class,
/// and the values of its settings are then assigned to this one. So the constructor and
/// <see cref="ExposeData"/> shouldn't change anything outside the instance, and anything else that an
/// override of <see cref="ExposeData"/> saves is copied but not pasted.
/// </para>
/// </remarks>
[SinceVersion(0, 37, 0)]
public abstract class DeclaredSettings : ModSettings
{
    /// <summary>The number of declared settings from which the page has a search box.</summary>
    internal const int MinSettingsForSearch = 10;

    private const float ResetIconSize = 20f;
    private const float ResetColumnWidth = 28f;
    private const float MarkWidth = 3f;
    private const float MarkColumnWidth = 8f;
    private const float SearchWidth = 300f;
    private const float SearchGap = 10f;
    private const float SectionPadding = 10f;
    private const float PageButtonGap = 10f;

    internal static readonly Color ChangedMarkColor = new(0.95f, 0.7f, 0.15f);

    private readonly List<ISetting> _settings;

    // For each type with a registered editor, an Action<Listing_Standard, Setting<type>>.
    private readonly Dictionary<Type, Delegate> _editors = [];

    private readonly ScrollViewStatus _scrollViewStatus = new();
    private readonly ScrollViewStatus _resultsScrollStatus = new();

    // Where the rows of settings that differ from their default are, from the last time that rows
    // were drawn.
    private readonly List<(float Top, float Height)> _changedRows = [];

    // Null until the page is drawn, when the constructors of derived classes have set the sections.
    private List<Section>? _sections;
    private Tab? _currentSection;

    /// <summary>Finds the settings declared in the class.</summary>
    /// <exception cref="InvalidOperationException">
    /// A setting is static or has no initializer, or two settings are saved under the same name.
    /// </exception>
    [SinceVersion(0, 37, 0)]
    protected DeclaredSettings()
    {
        // Field initializers of a derived class run before the constructor of its base class.
        _settings = FindSettings();
    }

    /// <summary>
    /// What the translation keys of the settings start with, as described at
    /// <see cref="Setting{T}.Label"/>. By default, it is the namespace of the settings class followed
    /// by <c>.Settings.</c>
    /// </summary>
    [SinceVersion(0, 37, 0)]
    protected internal virtual string TranslationPrefix => $"{GetType().Namespace}.Settings.";

    /// <summary>
    /// Registers what draws the row of every setting of type <typeparamref name="T"/> in this class
    /// that has no <see cref="Setting{T}.DrawRow"/> of its own. Call it in the constructor. It
    /// replaces an editor that was registered for the same type before, and doesn't affect the
    /// settings of other classes.
    /// </summary>
    /// <remarks>
    /// The remarks at <see cref="Setting{T}.DrawRow"/> also apply to an editor. It can call
    /// <see cref="Setting{T}.DrawDefaultRow"/> to draw the library's own row for the type.
    /// </remarks>
    /// <typeparam name="T">
    /// The type of the settings' values, such as an <see cref="IReadOnlyList{T}"/> of a certain type.
    /// </typeparam>
    /// <param name="drawRow">Draws the row of the given setting.</param>
    [SinceVersion(0, 37, 0)]
    protected void RegisterEditor<T>(Action<Listing_Standard, Setting<T>> drawRow)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(drawRow);
        _editors[typeof(T)] = drawRow;
    }

    /// <summary>
    /// The editor registered for <typeparamref name="T"/>, or <see langword="null"/> if there is
    /// none.
    /// </summary>
    internal Action<Listing_Standard, Setting<T>>? EditorFor<T>()
        where T : notnull =>
        _editors.TryGetValue(typeof(T), out var editor)
            ? (Action<Listing_Standard, Setting<T>>)editor
            : null;

    /// <summary>
    /// Saves or loads all settings. An override that calls this first can save more, convert old
    /// settings or correct the loaded values. Convert old settings while <see cref="Scribe.mode"/> is
    /// <see cref="LoadSaveMode.LoadingVars"/>, so that <see cref="Setting{T}.OnLoaded"/>, which runs
    /// in the <see cref="LoadSaveMode.PostLoadInit"/> pass, gets the converted values.
    /// </summary>
    public override void ExposeData()
    {
        base.ExposeData();
        foreach (var setting in _settings)
        {
            setting.Expose();
        }

        // A validator can compare settings, so all of them have to be loaded first.
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            foreach (var setting in _settings)
            {
                setting.AcceptLoadedValue();
            }
        }
        // By this pass, an override has also converted old settings.
        else if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            foreach (var setting in _settings)
            {
                setting.NotifyLoaded();
            }
        }
    }

    /// <summary>
    /// Whether <see cref="ExposeData"/>, including an override of it, is loading these settings.
    /// </summary>
    internal bool IsLoading =>
        Scribe.mode
            is LoadSaveMode.LoadingVars
                or LoadSaveMode.ResolvingCrossRefs
                or LoadSaveMode.PostLoadInit
        && ReferenceEquals(Scribe.loader.curParent, this);

    /// <summary>
    /// What the player is doing, while the rows of the page are drawn; otherwise
    /// <see langword="null"/>.
    /// </summary>
    internal SettingInput? PageInput { get; private set; }

    /// <summary>All settings, in the order they are declared.</summary>
    internal IReadOnlyList<ISetting> Settings => _settings;

    /// <summary>The search box of the page, once it has been drawn with one.</summary>
    internal QuickSearchWidget? Search { get; private set; }

    /// <summary>Finishes the changes that the player may not have been done with.</summary>
    internal void FinishChanges()
    {
        foreach (var setting in _settings)
        {
            setting.FinishChange();
        }
    }

    /// <summary>
    /// Sets all settings to their default values, including those that are hidden from the page.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public virtual void Reset()
    {
        // The callbacks run last, so that one that compares settings doesn't see old values.
        foreach (var setting in _settings.Where(setting => setting.ResetValue()).ToList())
        {
            setting.NotifyChanged();
        }
    }

    /// <summary>
    /// Remembers the values of all settings, including those that are hidden from the page, so that a
    /// test can change them and put them back.
    /// </summary>
    /// <returns>The snapshot, which can restore the values.</returns>
    [SinceVersion(0, 37, 0)]
    public SettingsSnapshot TakeSnapshot() => new(_settings);

    /// <summary>
    /// Draws a scrollable page with a row for each visible setting, and buttons that reset all
    /// settings, copy them to the clipboard as text and paste them from it. A setting that doesn't
    /// have its default value is marked, and has a button to reset it.
    /// </summary>
    /// <remarks>
    /// If the settings belong to more than one <see cref="Setting{T}.Section"/>, each section is a
    /// tab. With 10 or more settings, there is a search box that finds settings of all sections by
    /// their label and tooltip.
    /// </remarks>
    /// <param name="inRect">The rectangle to draw the page within.</param>
    [SinceVersion(0, 37, 0)]
    public void DrawPage(Rect inRect) => DrawPage(inRect, SettingInput.Current);

    internal void DrawPage(Rect inRect, SettingInput input)
    {
        PageInput = input;
        try
        {
            DrawContents(inRect);
        }
        finally
        {
            PageInput = null;
        }

        foreach (var setting in _settings)
        {
            setting.FinishChangeIfDone(input);
        }
    }

    private void DrawContents(Rect inRect)
    {
        _sections ??=
        [
            .. _settings
                .GroupBy(setting => setting.Section.NullOrEmpty() ? null : setting.Section)
                .Select(settings => new Section(this, settings.Key, [.. settings])),
        ];

        if (_settings.Count >= MinSettingsForSearch)
        {
            Search ??= new QuickSearchWidget();
            var searchRect = new Rect(
                inRect.x,
                inRect.y,
                Math.Min(SearchWidth, inRect.width),
                QuickSearchWidget.WidgetHeight
            );
            Search.OnGUI(searchRect, () => _resultsScrollStatus.Position = Vector2.zero);
            inRect.yMin = searchRect.yMax + SearchGap;
        }

        var hasTabs = _sections.Count(section => section.Show) > 1;
        if (Search is { filter.Active: true })
        {
            DrawSearchResults(inRect, Search, _sections, hasTabs);
        }
        else if (hasTabs)
        {
            var section = _currentSection;
            TabView.Draw(
                inRect,
                _sections,
                ref section,
                TabView.GetMaxTabsPerRow(_sections, inRect.width),
                drawBackground: true
            );
            if (section != _currentSection)
            {
                // The keyboard focus would move to a text field of the other tab.
                Verse.UI.UnfocusCurrentControl();
                _currentSection = section;
            }
        }
        else
        {
            DrawSettings(inRect, _scrollViewStatus, _settings);
        }
    }

    private void DrawSearchResults(
        Rect inRect,
        QuickSearchWidget search,
        List<Section> sections,
        bool withHeadings
    ) =>
        DrawListing(
            inRect,
            _resultsScrollStatus,
            listing =>
            {
                search.noResultsMatched = true;
                foreach (var section in sections)
                {
                    var matches = section.Settings.FindAll(setting =>
                        setting.IsVisible && setting.Matches(search.filter)
                    );
                    if (matches.Count == 0)
                    {
                        continue;
                    }

                    if (withHeadings)
                    {
                        if (!search.noResultsMatched)
                        {
                            listing.Gap();
                        }
                        SettingRows.SectionHeading(listing, section.Title);
                    }
                    search.noResultsMatched = false;
                    foreach (var setting in matches)
                    {
                        DrawRow(listing, setting);
                    }
                }

                if (search.noResultsMatched)
                {
                    string text = LanguageData.Settings.NoSearchResults;
                    Widgets.Label(
                        listing.GetRect(TextCache.Height(text, listing.ColumnWidth)),
                        text
                    );
                }
            }
        );

    private void DrawSettings(
        Rect inRect,
        ScrollViewStatus scrollViewStatus,
        List<ISetting> settings
    ) =>
        DrawListing(
            inRect,
            scrollViewStatus,
            listing =>
            {
                foreach (var setting in settings)
                {
                    if (setting.IsVisible)
                    {
                        DrawRow(listing, setting);
                    }
                }

                listing.Gap();
                DrawPageButtons(listing);
            }
        );

    private void DrawListing(
        Rect inRect,
        ScrollViewStatus scrollViewStatus,
        Action<Listing_Standard> drawRows
    )
    {
        using var scrollView = GUIScope.ScrollView(inRect, scrollViewStatus);
        var listingRect = scrollView.ViewRect;
        listingRect.xMin += MarkColumnWidth;
        listingRect.height = 99999f;

        _changedRows.Clear();
        var listing = new Listing_Standard { maxOneColumn = true };
        listing.Begin(listingRect);
        try
        {
            listing.ColumnWidth = listingRect.width - ResetColumnWidth;
            drawRows(listing);
            scrollView.Height = listing.CurHeight;
        }
        finally
        {
            listing.End();
        }

        // The listing clips what is drawn to the left of it.
        foreach (var (top, height) in _changedRows)
        {
            Widgets.DrawBoxSolid(new Rect(0f, top, MarkWidth, height), ChangedMarkColor);
        }
    }

    private void DrawRow(Listing_Standard listing, ISetting setting)
    {
        var top = listing.CurHeight;
        var disabledReason = setting.DisabledReason;
        using (GUIScope.Enabled(GUI.enabled && disabledReason == null))
        {
            setting.Draw(listing);
        }
        var height = listing.CurHeight - top;
        if (height <= 0f)
        {
            return;
        }
        if (!setting.IsDefault)
        {
            _changedRows.Add((top, height - listing.verticalSpacing));
            if (disabledReason == null)
            {
                DrawResetButton(listing, setting, top, height);
            }
        }
        if (disabledReason != null)
        {
            TooltipHandler.TipRegion(
                new Rect(0f, top, listing.ColumnWidth, height),
                disabledReason
            );
        }
        if (setting.IsWaitingForRestart)
        {
            SettingRows.RestartNotice(listing);
        }
    }

    private static void DrawResetButton(
        Listing_Standard listing,
        ISetting setting,
        float top,
        float height
    )
    {
        var buttonRect = new Rect(
            listing.ColumnWidth + ResetColumnWidth - ResetIconSize,
            top + ((Math.Min(height, SettingRows.RowHeight) - ResetIconSize) / 2f),
            ResetIconSize,
            ResetIconSize
        );
        TooltipHandler.TipRegion(buttonRect, LanguageData.Settings.Reset.Tip);
        if (Widgets.ButtonImage(buttonRect, TexUI.RotLeftTex))
        {
            setting.Reset();
        }
    }

    /// <summary>
    /// Draws a button in what is left of <paramref name="row"/>, or in a new row if it doesn't fit.
    /// </summary>
    private static bool DrawPageButton(
        Listing_Standard listing,
        ref Rect row,
        string label,
        string? tooltip = null
    )
    {
        var width = TextCache.Size(label).x + 32f;
        if (width > row.width && row.width < listing.ColumnWidth)
        {
            row = listing.GetRect(SettingRows.RowHeight);
        }

        var rect = row.TakeLeftPart(Math.Min(width, row.width));
        row.xMin = Math.Min(row.xMin + PageButtonGap, row.xMax);
        if (tooltip != null)
        {
            TooltipHandler.TipRegion(rect, tooltip);
        }
        return Widgets.ButtonText(rect, label);
    }

    private void DrawPageButtons(Listing_Standard listing)
    {
        var row = listing.GetRect(SettingRows.RowHeight);
        var reset = DrawPageButton(listing, ref row, LanguageData.Settings.ResetAll.Self);
        var copy = DrawPageButton(
            listing,
            ref row,
            LanguageData.Settings.Copy.Self,
            LanguageData.Settings.Copy.Tip
        );
        var paste = DrawPageButton(
            listing,
            ref row,
            LanguageData.Settings.Paste.Self,
            LanguageData.Settings.Paste.Tip
        );

        if (copy)
        {
            SettingsClipboard.Copy(this);
        }
        if (paste)
        {
            SettingsClipboard.Paste(this);
        }
        if (reset)
        {
            Find.WindowStack.Add(
                Dialog_MessageBox.CreateConfirmation(
                    LanguageData.Settings.ResetAll.Confirm,
                    Reset,
                    destructive: true
                )
            );
        }
    }

    private List<ISetting> FindSettings()
    {
        var types = new Stack<Type>();
        for (
            var type = GetType();
            type != null && type != typeof(DeclaredSettings);
            type = type.BaseType
        )
        {
            types.Push(type);
        }

        var settings = new List<ISetting>();
        var names = new HashSet<string>();
        foreach (var type in types)
        {
            var fields = type.GetFields(
                    BindingFlags.Instance
                        | BindingFlags.Static
                        | BindingFlags.Public
                        | BindingFlags.NonPublic
                        | BindingFlags.DeclaredOnly
                )
                .Where(field => typeof(ISetting).IsAssignableFrom(field.FieldType))
                .OrderBy(field => field.MetadataToken);
            foreach (var field in fields)
            {
                if (field.IsStatic)
                {
                    throw new InvalidOperationException(
                        $"The setting {type}.{field.Name} is static. Settings must be instance "
                            + "fields."
                    );
                }
                if (field.GetValue(this) is not ISetting setting)
                {
                    throw new InvalidOperationException(
                        $"The setting {type}.{field.Name} has no field initializer."
                    );
                }
                if (!names.Add(setting.Name))
                {
                    throw new InvalidOperationException(
                        $"The setting {type}.{field.Name} is saved as '{setting.Name}', but so is "
                            + "another setting."
                    );
                }

                setting.Owner = this;
                settings.Add(setting);
            }
        }
        return settings;
    }

    /// <summary>The settings with the same <see cref="Setting{T}.Section"/>, as a tab.</summary>
    private sealed class Section(DeclaredSettings owner, string? name, List<ISetting> settings)
        : Tab
    {
        private readonly ScrollViewStatus _scrollViewStatus = new();

        public List<ISetting> Settings => settings;

        public override string Title =>
            name == null
                ? LanguageData.Settings.GeneralSection
                : SettingUtility
                    .TranslationKey(owner.TranslationPrefix + "Section.", name)
                    .Translate();

        public override bool Show => settings.Any(setting => setting.IsVisible);

        public override void DoTabContents(Rect inRect) =>
            owner.DrawSettings(inRect.ContractedBy(SectionPadding), _scrollViewStatus, settings);
    }
}
