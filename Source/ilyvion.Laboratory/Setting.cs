// Setting.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory;

/// <summary>
/// What <see cref="DeclaredSettings"/> needs from a <see cref="Setting{T}"/> of any type.
/// </summary>
internal interface ISetting
{
    string Name { get; }

    DeclaredSettings? Owner { get; set; }

    bool IsVisible { get; }

    bool IsDefault { get; }

    void Reset();

    void Expose();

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
/// a text field) and enums (a dropdown). Other types that
/// <see cref="Scribe_Values.Look{T}(ref T, string, T, bool)"/> can save need a
/// <see cref="DrawRow"/>.
/// </para>
/// <para>
/// A field initializer can't refer to other instance fields, so set a property that depends on
/// another setting, such as <see cref="VisibleWhen"/>, in the constructor of the settings class.
/// </para>
/// </remarks>
/// <typeparam name="T">The type of the setting's value.</typeparam>
[SinceVersion(0, 37, 0)]
public sealed class Setting<T> : ISetting
    where T : struct
{
    private T _value;
    private Action<Listing_Standard>? _drawDefaultRow;

    /// <summary>Declares a setting.</summary>
    /// <param name="name">
    /// The name the setting is saved under. Players lose their value for the setting if it changes.
    /// </param>
    /// <param name="defaultValue">
    /// The value of the setting until the player changes it. A value equal to it isn't saved, so
    /// players who haven't changed the setting get the new default if a later version changes it.
    /// </param>
    [SinceVersion(0, 37, 0)]
    public Setting(string name, T defaultValue)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Length == 0)
        {
            throw new ArgumentException("A setting needs a name to be saved under.", nameof(name));
        }

        Name = name;
        Default = defaultValue;
        _value = defaultValue;
    }

    /// <summary>The name the setting is saved under.</summary>
    [SinceVersion(0, 37, 0)]
    public string Name { get; }

    /// <summary>The value of the setting until the player changes it.</summary>
    [SinceVersion(0, 37, 0)]
    public T Default { get; }

    /// <summary>The current value. It isn't limited to <see cref="Min"/> and <see cref="Max"/>.</summary>
    [SinceVersion(0, 37, 0)]
    public T Value
    {
        get => _value;
        set => _value = value;
    }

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
    /// Returns the text for a value, shown beside a slider and in a dropdown. By default, that is
    /// the number, or for an enum the translation of the key described at <see cref="Label"/>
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
    /// Draws the setting's row on the settings page instead of the default one. Call
    /// <see cref="DrawDefaultRow"/> in it to add something above or below the default row.
    /// </summary>
    [SinceVersion(0, 37, 0)]
    public Action<Listing_Standard, Setting<T>>? DrawRow { get; set; }

    /// <summary>Sets the setting to its default value.</summary>
    [SinceVersion(0, 37, 0)]
    public void Reset() => _value = Default;

    /// <summary>
    /// Draws the default row for the setting's type as the next one of <paramref name="listing"/>.
    /// </summary>
    /// <param name="listing">The listing to draw the row in.</param>
    [SinceVersion(0, 37, 0)]
    public void DrawDefaultRow(Listing_Standard listing)
    {
        ArgumentNullException.ThrowIfNull(listing);

        _drawDefaultRow ??= SettingRows.DefaultFor(this);
        _drawDefaultRow(listing);
    }

    /// <summary>The value as text.</summary>
    public override string ToString() => _value.ToString() ?? "";

#pragma warning disable CA2225 // Value is the alternative to the operator
    [SinceVersion(0, 37, 0)]
    public static implicit operator T(Setting<T> setting)
    {
        ArgumentNullException.ThrowIfNull(setting);
        return setting._value;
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
            // CanTranslate is false for a text that only exists in English.
            return key.CanTranslate() || LanguageDatabase.defaultLanguage.HaveTextForKey(key)
                ? key.Translate()
                : null;
        }
    }

    internal string ValueText(T value) =>
        ValueLabel?.Invoke(value)
        ?? (object)value switch
        {
            Enum => $"{TranslationKey}.{value}".Translate(),
            IFormattable number => number.ToString("0.###", CultureInfo.CurrentCulture),
            _ => value.ToString() ?? "",
        };

    DeclaredSettings? ISetting.Owner
    {
        get => Owner;
        set => Owner = value;
    }

    bool ISetting.IsVisible => VisibleWhen?.Invoke() ?? true;

    bool ISetting.IsDefault => EqualityComparer<T>.Default.Equals(_value, Default);

    void ISetting.Expose() => Scribe_Values.Look(ref _value, Name, Default);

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
