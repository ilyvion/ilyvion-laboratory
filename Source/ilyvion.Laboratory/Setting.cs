// Setting.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory;

/// <summary>What was lost of a setting's saved value when it was loaded.</summary>
internal enum SettingLoadLoss
{
    /// <summary>Nothing, or there was no saved value.</summary>
    None,

    /// <summary>Items of a collection that can't be read.</summary>
    Items,

    /// <summary>The whole value, since it can't be read or isn't valid.</summary>
    Value,
}

/// <summary>
/// What <see cref="DeclaredSettings"/> needs from a <see cref="Setting{T}"/> of any type.
/// </summary>
internal interface ISetting
{
    string Name { get; }

    /// <summary>
    /// The label, or <see cref="Name"/> if the label has no translation, as for a setting that is
    /// never on the settings page.
    /// </summary>
    string LabelOrName { get; }

    DeclaredSettings? Owner { get; set; }

    string? Section { get; }

    bool IsVisible { get; }

    /// <summary>
    /// The text that tells the player why they can't change the setting, or <see langword="null"/>
    /// if they can.
    /// </summary>
    string? DisabledReason { get; }

    /// <summary>Whether the label or tooltip matches <paramref name="filter"/>.</summary>
    bool Matches(QuickSearchFilter filter);

    bool IsDefault { get; }

    /// <summary>Whether the value needs a restart to take effect.</summary>
    bool IsWaitingForRestart { get; }

    void Reset();

    /// <summary>
    /// Sets the default value without running callbacks, and returns whether
    /// <see cref="NotifyChanged"/> has to be called to run them.
    /// </summary>
    bool ResetValue();

    /// <summary>Runs the callbacks for a changed value.</summary>
    void NotifyChanged();

    /// <summary>
    /// Returns a function that sets the current value again without running callbacks, and returns
    /// whether <see cref="NotifyChanged"/> has to be called to run them.
    /// </summary>
    Func<bool> CaptureValue();

    /// <summary>
    /// Sets the value of <paramref name="other"/>, a setting of the same type, without running
    /// callbacks, and returns whether <see cref="NotifyChanged"/> has to be called to run them.
    /// </summary>
    bool CopyValueFrom(ISetting other);

    /// <summary>Whether setting or resetting the value does nothing.</summary>
    bool IsReadOnly { get; set; }

    void Expose();

    /// <summary>
    /// Replaces a loaded value that isn't valid with the default, and makes the value the one that
    /// later changes are compared with.
    /// </summary>
    void AcceptLoadedValue();

    /// <summary>
    /// What was lost of the saved value when it was last loaded. Nothing counts as lost if an
    /// override of <see cref="DeclaredSettings.ExposeData"/> converted the saved value itself.
    /// </summary>
    SettingLoadLoss LoadLoss { get; }

    /// <summary>Runs the callback for a loaded value.</summary>
    void NotifyLoaded();

    /// <summary>
    /// Finishes a change made on the settings page if <paramref name="input"/> shows that the player
    /// is done with it.
    /// </summary>
    void FinishChangeIfDone(SettingInput input);

    /// <summary>Finishes a change made on the settings page, if there is one.</summary>
    void FinishChange();

    void Draw(Listing_Standard listing);
}

/// <summary>
/// A mod setting, declared as an instance field of a class that derives from
/// <see cref="DeclaredSettings"/>, which saves, draws and resets it.
/// </summary>
/// <remarks>
/// <para>
/// The settings page has a default row for <see cref="bool"/> (a checkbox), <see cref="int"/> and
/// <see cref="float"/> (a slider if both <see cref="Min"/> and <see cref="Max"/> are set, otherwise
/// a text field), enums (a dropdown), <see cref="Color"/> (a colour picker) and
/// <see cref="DefReference{T}"/> (a searchable list of the defs that <see cref="Validator"/>
/// accepts, and 'None' if <see cref="Default"/> refers to no def). Other types that
/// <see cref="Scribe_Values.Look{T}(ref T, string, T, bool)"/> can save need a
/// <see cref="DrawRow"/> or an editor registered with
/// <see cref="DeclaredSettings.RegisterEditor{T}"/>.
/// </para>
/// <para>
/// A setting can also hold an <see cref="IReadOnlyList{T}"/> or
/// <see cref="IReadOnlyDictionary{TKey, TValue}"/> of any of these types. It keeps a copy that can't
/// be changed, so assign a new collection to change it, such as
/// <c>Muted.Value = [.. Muted.Value, name]</c>. Such a setting is only on the settings page if it
/// has a <see cref="DrawRow"/> or an editor. When it is loaded, items that can't be read are left
/// out.
/// </para>
/// <para>
/// A field initializer can't refer to other instance fields, so set a property that depends on
/// another setting, such as <see cref="VisibleWhen"/>, in the constructor of the settings class.
/// </para>
/// <para>
/// <see cref="OnChanged"/> and <see cref="OnChangeFinished"/> run when the player, code or a reset
/// changes the value, but not when the settings are loaded, which runs <see cref="OnLoaded"/>. When
/// all settings are reset, they run once every setting has its default value. An error in a callback
/// is logged, and the setting keeps its new value.
/// </para>
/// </remarks>
/// <typeparam name="T">The type of the setting's value.</typeparam>
[SinceVersion(0, 37, 0)]
public sealed class Setting<T> : ISetting
    where T : notnull
{
    private readonly SettingType<T> _type = SettingType<T>.Instance;

    private T _default;

    private T _value;

    // The value that OnChangeFinished last ran for.
    private T _finishedValue;

    // The value the game was started with.
    private T _loadedValue;

    private SettingLoadLoss _loadLoss;

    // How the player made a change on the settings page that they may not be done with.
    private SettingInput? _unfinishedChange;
    private Action<Listing_Standard>? _drawDefaultRow;
    private bool _isDrawingEditor;

    // Whether a snapshot is running callbacks for the values it restored.
    private bool _isReadOnly;

    // Whether the values above have the current names of all defs that have been renamed.
    private bool _hasCurrentNames;

    /// <summary>Declares a setting.</summary>
    /// <param name="name">
    /// The name the setting is saved under. Players lose their value for the setting if it changes.
    /// </param>
    /// <param name="defaultValue">
    /// The value of the setting until the player changes it. A value equal to it isn't saved, so
    /// players who haven't changed the setting get the new default if a later version changes it.
    /// </param>
    /// <exception cref="NotSupportedException">
    /// <typeparamref name="T"/> is a def or a collection of another type than those a setting can
    /// hold. The message says which type to use.
    /// </exception>
    [SinceVersion(0, 37, 0)]
    public Setting(string name, T defaultValue)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(defaultValue);
        if (name.Length == 0)
        {
            throw new ArgumentException("A setting needs a name to be saved under.", nameof(name));
        }

        Name = name;
        _default = _type.Copy(defaultValue);
        _value = _default;
        _finishedValue = _default;
        _loadedValue = _default;
        _hasCurrentNames = !_type.HasDefs;
    }

    /// <summary>The name the setting is saved under.</summary>
    [SinceVersion(0, 37, 0)]
    public string Name { get; }

    /// <summary>The value of the setting until the player changes it.</summary>
    [SinceVersion(0, 37, 0)]
    public T Default
    {
        get
        {
            FollowRenames();
            return _default;
        }
    }

    /// <summary>
    /// The current value. Setting it to a value that <see cref="Validator"/> refuses does nothing.
    /// It isn't limited to <see cref="Min"/> and <see cref="Max"/>.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public T Value
    {
        get
        {
            FollowRenames();
            return _value;
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            FollowRenames();
            value = WithCurrentNames(value);
            if (IsValid(value) && Assign(value))
            {
                NotifyChanged();
            }
        }
    }

    /// <summary>
    /// Returns whether a value is valid, such as one of <see cref="SettingValidators"/>; by default,
    /// every value is.
    /// </summary>
    /// <remarks>
    /// The setting keeps its value when it is set to one that isn't valid. On the settings page, a
    /// number that isn't valid is red while it is typed, and a choice that isn't valid can't be
    /// selected. A saved value that isn't valid or can't be read is replaced with
    /// <see cref="Default"/> when the settings are loaded. <see cref="Default"/> itself isn't checked
    /// when the setting is reset. A value that refers to a def that isn't loaded can't be checked, so
    /// it counts as valid, and the validator doesn't run for it.
    /// </remarks>
    [SinceVersion(0, 37, 0)]
    public Func<T, bool>? Validator { get; set; }

    /// <summary>
    /// Runs with the new value each time the value changes, which is many times while the player
    /// drags a slider or types a number.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public Action<T>? OnChanged { get; set; }

    /// <summary>
    /// Runs with the new value once the player is done changing it: when they release the mouse, or
    /// after typing, when they leave the text field, press the mouse or close the settings page. It
    /// doesn't run if the value ends up the same as before. When something other than the settings
    /// page changes the value, it runs right after <see cref="OnChanged"/>.
    /// </summary>
    /// <remarks>
    /// Use it for work that is too slow for <see cref="OnChanged"/>, and to keep two settings
    /// consistent, since a number that is being typed is often too low until its last digit.
    /// </remarks>
    [SinceVersion(0, 37, 0)]
    public Action<T>? OnChangeFinished { get; set; }

    /// <summary>
    /// Runs with the setting's value after the settings are loaded from their file, whether or not
    /// the value was saved in it. Someone may have edited the file, so use it to correct values that
    /// <see cref="Validator"/> can't, such as two settings that don't fit together.
    /// </summary>
    /// <remarks>
    /// It runs once all settings are loaded and checked, and setting values in it doesn't run
    /// <see cref="OnChanged"/> or <see cref="OnChangeFinished"/>. It doesn't run if there is no
    /// settings file yet. A mod that loads its settings in its constructor does so before the game
    /// has loaded any defs.
    /// </remarks>
    [SinceVersion(0, 37, 0)]
    public Action<T>? OnLoaded { get; set; }

    /// <summary>
    /// Whether a change only takes effect after the game is restarted. The settings page then tells
    /// the player so while the value differs from the one that was loaded.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public bool NeedsRestart { get; set; }

    /// <summary>
    /// Returns the translated label. By default, it is the translation of
    /// <see cref="DeclaredSettings.TranslationPrefix"/> followed by <see cref="Name"/> with an upper
    /// case first letter, such as <c>MyMod.Settings.MaxDistance</c>.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public Func<string>? Label { get; set; }

    /// <summary>
    /// Returns the translated tooltip. By default, it is the translation of the key described at
    /// <see cref="Label"/> followed by <c>.Tip</c>, if there is one.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public Func<string>? Tooltip { get; set; }

    /// <summary>
    /// Returns the text for a value, shown beside a slider and in a dropdown or list of defs. By
    /// default, that is the number, the label of the def, or for an enum the translation of the key described at <see cref="Label"/>
    /// followed by a dot and the name of the value, such as <c>MyMod.Settings.Mode.Fast</c>.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public Func<T, string>? ValueLabel { get; set; }

    /// <summary>The lowest number the player can choose.</summary>
    [SinceVersion(0, 37, 0)]
    public double? Min { get; set; }

    /// <summary>The highest number the player can choose.</summary>
    [SinceVersion(0, 37, 0)]
    public double? Max { get; set; }

    /// <summary>
    /// The distance between two numbers that can be chosen with a slider, counted from
    /// <see cref="Min"/>. By default, it is 1 for an <see cref="int"/>, and a <see cref="float"/> can
    /// have any value.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public double? Step { get; set; }

    /// <summary>
    /// Returns whether the setting is on the settings page; by default, it always is. A hidden
    /// setting keeps its value and is still saved, and reset with the others.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public Func<bool>? VisibleWhen { get; set; }

    /// <summary>
    /// The name of the section of the settings page that the setting belongs to. If the settings on
    /// the page belong to more than one section, each section is a tab, in the order in which they
    /// are first used. Settings without a section share a tab named 'General'. Set it no later than
    /// in the constructor of the settings class.
    /// </summary>
    /// <remarks>
    /// The title of the tab is the translation of <see cref="DeclaredSettings.TranslationPrefix"/>
    /// followed by <c>Section.</c> and this name with an upper case first letter, such as
    /// <c>MyMod.Settings.Section.Advanced</c>.
    /// </remarks>
    [SinceVersion(0, 37, 0)]
    public string? Section { get; set; }

    /// <summary>
    /// A setting that has to be on for the player to be able to change this one. While it is off,
    /// this setting's row is disabled, and a tooltip names the setting to turn on. The value stays
    /// as it is, and code and a reset of all settings can still change it.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public Setting<bool>? DependsOn { get; set; }

    /// <summary>
    /// Returns a translated text that tells the player why they can't change the setting, or
    /// <see langword="null"/> if they can. While it returns a text, the row is disabled like with
    /// <see cref="DependsOn"/>, and the text is its tooltip, also if <see cref="DependsOn"/> is off.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public Func<string?>? DisabledReason { get; set; }

    /// <summary>
    /// Draws the setting's row on the settings page instead of the default one. To draw all settings
    /// of a type in the same way, use <see cref="DeclaredSettings.RegisterEditor{T}"/>. Call
    /// <see cref="DrawDefaultRow"/> in it to add something above or below the default row.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The page's search box finds the setting by its <see cref="Label"/> and <see cref="Tooltip"/>,
    /// so translate those even if the row doesn't show them.
    /// </para>
    /// <para>
    /// While the setting is disabled, <see cref="GUI.enabled"/> is <see langword="false"/>. The
    /// default row obeys that, but some of the game's widgets, such as checkboxes and sliders,
    /// don't, so check it before using them.
    /// </para>
    /// </remarks>
    [SinceVersion(0, 37, 0)]
    public Action<Listing_Standard, Setting<T>>? DrawRow { get; set; }

    /// <summary>Sets the setting to its default value.</summary>
    [SinceVersion(0, 37, 0)]
    public void Reset()
    {
        if (Assign(Default))
        {
            NotifyChanged();
        }
    }

    /// <summary>
    /// Remembers the values of all settings in the same settings class, since the callbacks of this
    /// one may change others. A setting that isn't in one is remembered alone.
    /// </summary>
    /// <returns>The snapshot, which can restore the values.</returns>
    [SinceVersion(0, 37, 0)]
    public SettingsSnapshot TakeSnapshot() => Owner?.TakeSnapshot() ?? new SettingsSnapshot([this]);

    /// <summary>
    /// Returns whether <see cref="Validator"/> accepts <paramref name="value"/>, or can't check it
    /// because it refers to a def that isn't loaded.
    /// </summary>
    /// <param name="value">The value to check.</param>
    [SinceVersion(0, 37, 0)]
    public bool IsValid(T value) => Validator == null || !_type.IsLoaded(value) || Validator(value);

    /// <summary>
    /// Draws the default row for the setting's type as the next one of <paramref name="listing"/>:
    /// the editor registered with <see cref="DeclaredSettings.RegisterEditor{T}"/>, if there is one
    /// and it isn't what calls this method, or else the library's own row.
    /// </summary>
    /// <param name="listing">The listing to draw the row in.</param>
    [SinceVersion(0, 37, 0)]
    public void DrawDefaultRow(Listing_Standard listing)
    {
        ArgumentNullException.ThrowIfNull(listing);

        if (!_isDrawingEditor && Owner?.EditorFor<T>() is { } editor)
        {
            _isDrawingEditor = true;
            try
            {
                editor(listing, this);
            }
            finally
            {
                _isDrawingEditor = false;
            }
            return;
        }

        _drawDefaultRow ??= SettingRows.DefaultFor(this);
        _drawDefaultRow(listing);
    }

    /// <summary>The value as text.</summary>
    public override string ToString() => _type.ToText(Value);

#pragma warning disable CA2225 // Value is the alternative to the operator
    [SinceVersion(0, 37, 0)]
    public static implicit operator T(Setting<T> setting)
    {
        ArgumentNullException.ThrowIfNull(setting);
        return setting.Value;
    }
#pragma warning restore CA2225

    internal DeclaredSettings? Owner { get; private set; }

    private string TranslationKey =>
        SettingUtility.TranslationKey(
            (
                Owner
                ?? throw new InvalidOperationException(
                    $"The setting '{Name}' isn't a field of a {nameof(DeclaredSettings)}, so it "
                        + $"needs a {nameof(Label)}, {nameof(Tooltip)} and {nameof(ValueLabel)}."
                )
            ).TranslationPrefix,
            Name
        );

    internal string LabelText => Label?.Invoke() ?? TranslationKey.Translate();

    internal string? TooltipText
    {
        get
        {
            if (Tooltip != null)
            {
                return Tooltip();
            }

            var key = TranslationKey + ".Tip";
            return HasTranslation(key) ? key.Translate() : null;
        }
    }

    // CanTranslate is false for a text that only exists in English.
    private static bool HasTranslation(string key) =>
        key.CanTranslate() || LanguageDatabase.defaultLanguage.HaveTextForKey(key);

    internal string ValueText(T value) =>
        ValueLabel?.Invoke(value)
        ?? (object)value switch
        {
            IDefReference { DefName: null } => "None".Translate(),
            IDefReference { Def: { } def } => def.label.NullOrEmpty() ? def.defName : def.LabelCap,
            IDefReference { DefName: { } defName } => WithVerbatim(
                defName,
                name => LanguageData.Settings.MissingDef(name)
            ),
            Enum => $"{TranslationKey}.{value}".Translate(),
            IFormattable number => number.ToString("0.###", CultureInfo.CurrentCulture),
            _ => _type.ToText(value),
        };

    /// <summary>
    /// Sets the value, and returns whether that is a change to run the callbacks for.
    /// </summary>
    private bool Assign(T value)
    {
        // An override of ExposeData has converted the saved value.
        if (Scribe.mode == LoadSaveMode.LoadingVars && Owner is { IsLoading: true })
        {
            _loadLoss = SettingLoadLoss.None;
        }

        if (_isReadOnly || AreEqual(Value, value))
        {
            return false;
        }

        _value = _type.Copy(value);
        _hasCurrentNames &= CanFollowRenames || !_type.HasDefs;
        if (Owner is { IsLoading: true })
        {
            UseAsLoadedValue();
            return false;
        }
        return true;
    }

    private void NotifyChanged()
    {
        Run(OnChanged);
        if (Owner?.PageInput is { } input)
        {
            _unfinishedChange = input;
        }
        else
        {
            FinishChange();
        }
    }

    private void FinishChange()
    {
        _unfinishedChange = null;
        if (!AreEqual(Value, _finishedValue))
        {
            _finishedValue = _value;
            Run(OnChangeFinished);
        }
    }

    private void Run(Action<T>? callback)
    {
        try
        {
            callback?.Invoke(Value);
        }
#pragma warning disable CA1031 // Do not catch general exception types - a broken callback must not stop the page from being drawn or saved
        catch (Exception e)
        {
            Log.Error($"A callback of the setting '{Name}' of {Owner?.GetType()} failed: {e}");
        }
#pragma warning restore CA1031
    }

    private void UseAsLoadedValue()
    {
        _unfinishedChange = null;
        _finishedValue = _value;
        _loadedValue = _value;
    }

    // While a file is loaded or saved, the game only follows renames as if the names were from it.
    private static bool CanFollowRenames =>
        PlayDataLoader.Loaded && Scribe.mode == LoadSaveMode.Inactive;

    /// <summary>
    /// Replaces the names of renamed defs once all defs are loaded, which they often aren't yet when
    /// the settings are. It does so in all values at once, since a new name isn't a change.
    /// </summary>
    private void FollowRenames()
    {
        if (_hasCurrentNames || !CanFollowRenames)
        {
            return;
        }

        _hasCurrentNames = true;
        _default = _type.FollowRenames(_default);
        _value = _type.FollowRenames(_value);
        _finishedValue = _type.FollowRenames(_finishedValue);
        _loadedValue = _type.FollowRenames(_loadedValue);
    }

    private T WithCurrentNames(T value) =>
        _type.HasDefs && CanFollowRenames ? _type.FollowRenames(value) : value;

    private bool AreEqual(T a, T b) => _type.AreEqual(a, b);

    string ISetting.LabelOrName =>
        Label != null || HasTranslation(TranslationKey) ? LabelText : Name;

    DeclaredSettings? ISetting.Owner
    {
        get => Owner;
        set => Owner = value;
    }

    bool ISetting.IsVisible =>
        (!_type.IsCollection || DrawRow != null || Owner?.EditorFor<T>() != null)
        && (VisibleWhen?.Invoke() ?? true);

    string? ISetting.DisabledReason =>
        DisabledReason?.Invoke()
        ?? (
            DependsOn is { Value: false } other
                ? WithVerbatim(other.LabelText, label => LanguageData.Settings.DependsOn(label))
                : null
        );

    private static string WithVerbatim(string detail, Func<string, string> translate)
    {
        VerbatimDetails details = new();
        return details.InsertInto(translate(details.Add(detail)));
    }

    bool ISetting.Matches(QuickSearchFilter filter) =>
        filter.Matches(LabelText) || filter.Matches(TooltipText);

    bool ISetting.IsDefault => AreEqual(Value, Default);

    bool ISetting.IsWaitingForRestart => NeedsRestart && !AreEqual(Value, _loadedValue);

    bool ISetting.ResetValue() => Assign(Default);

    void ISetting.NotifyChanged() => NotifyChanged();

    Func<bool> ISetting.CaptureValue()
    {
        var value = Value;
        var loadedValue = _loadedValue;
        return () =>
        {
            var isChange = Assign(WithCurrentNames(value));
            _loadedValue = WithCurrentNames(loadedValue);
            return isChange;
        };
    }

    bool ISetting.CopyValueFrom(ISetting other) => Assign(((Setting<T>)other).Value);

    bool ISetting.IsReadOnly
    {
        get => _isReadOnly;
        set => _isReadOnly = value;
    }

    void ISetting.Expose()
    {
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            _value = ReadSavedValue();
            _hasCurrentNames = !_type.HasDefs;
        }
        // Like Scribe_Values.Look, this doesn't save a value that equals the default.
        else if (Scribe.mode == LoadSaveMode.Saving && !AreEqual(_value, Default))
        {
            _type.Save(_value, Name);
        }
    }

    /// <summary>Reads the saved value, or gives the default if there is none or it can't be read.</summary>
    private T ReadSavedValue()
    {
        _loadLoss = SettingLoadLoss.None;
        if (
            Scribe.loader.curXmlParent?[Name] is not { } node
            || string.Equals(
                node.GetAttribute("IsNull"),
                "True",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return Default;
        }

        try
        {
            return _type.Load(
                node,
                (text, e) =>
                {
                    _loadLoss = SettingLoadLoss.Items;
                    Log.Warning(
                        $"'{text}' in the saved value of the setting '{Name}' of "
                            + $"{Owner?.GetType()} can't be read, so it is left out. {e.Message}"
                    );
                }
            );
        }
#pragma warning disable CA1031 // Do not catch general exception types - what parsing throws depends on the type, and one bad value must not lose the others
        catch (Exception e)
        {
            _loadLoss = SettingLoadLoss.Value;
            Log.Warning(
                $"The saved value '{node.InnerText}' of the setting '{Name}' of {Owner?.GetType()} "
                    + $"can't be read. Using the default, {_type.ToText(Default)}. {e.Message}"
            );
            return Default;
        }
#pragma warning restore CA1031
    }

    void ISetting.NotifyLoaded() => Run(OnLoaded);

    void ISetting.AcceptLoadedValue()
    {
        if (!AreEqual(_value, Default) && !IsValid(_value))
        {
            Log.Warning(
                $"The saved value {this} of the setting '{Name}' of {Owner?.GetType()} isn't "
                    + $"valid. Using the default, {_type.ToText(Default)}."
            );
            _value = Default;
            _loadLoss = SettingLoadLoss.Value;
        }
        UseAsLoadedValue();
    }

    SettingLoadLoss ISetting.LoadLoss => _loadLoss;

    void ISetting.FinishChangeIfDone(SettingInput input)
    {
        if (_unfinishedChange is { } change && input.Finishes(change))
        {
            FinishChange();
        }
    }

    void ISetting.FinishChange()
    {
        if (_unfinishedChange != null)
        {
            FinishChange();
        }
    }

    void ISetting.Draw(Listing_Standard listing)
    {
        if (DrawRow != null)
        {
            DrawRow(listing, this);
        }
        else
        {
            DrawDefaultRow(listing);
        }
    }
}
