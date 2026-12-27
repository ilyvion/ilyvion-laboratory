// DeclaredSettings.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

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
/// To keep two settings consistent, let each correct the other once the player is done changing it,
/// in the constructor of the settings class. Loading doesn't run these callbacks, and the settings
/// file may have been edited, so also correct one of them when it is loaded:
/// </para>
/// <code>
/// Lower.OnChangeFinished = lower => Upper.Value = Math.Max(lower, Upper);
/// Upper.OnChangeFinished = upper => Lower.Value = Math.Min(upper, Lower);
/// Lower.OnLoaded = lower => Upper.Value = Math.Max(lower, Upper);
/// </code>
/// </remarks>
[SinceVersion(0, 37, 0)]
public abstract class DeclaredSettings : ModSettings
{
    private const float ResetIconSize = 20f;
    private const float ResetColumnWidth = 28f;

    private readonly List<ISetting> _settings;
    private readonly ScrollViewStatus _scrollViewStatus = new();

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
    /// Draws a scrollable page with a row for each visible setting, each with a button to reset it
    /// if it doesn't have its default value, and a button that resets all settings.
    /// </summary>
    /// <param name="inRect">The rectangle to draw the page within.</param>
    [SinceVersion(0, 37, 0)]
    public void DrawPage(Rect inRect) => DrawPage(inRect, SettingInput.Current);

    internal void DrawPage(Rect inRect, SettingInput input)
    {
        PageInput = input;
        try
        {
            DrawRows(inRect);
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

    private void DrawRows(Rect inRect)
    {
        using var scrollView = GUIScope.ScrollView(inRect, _scrollViewStatus);
        var listingRect = scrollView.ViewRect;
        listingRect.height = 99999f;

        var listing = new Listing_Standard { maxOneColumn = true };
        listing.Begin(listingRect);
        try
        {
            listing.ColumnWidth = listingRect.width - ResetColumnWidth;
            foreach (var setting in _settings)
            {
                if (setting.IsVisible)
                {
                    DrawRow(listing, setting);
                }
            }

            listing.Gap();
            DrawResetAll(listing);
            scrollView.Height = listing.CurHeight;
        }
        finally
        {
            listing.End();
        }
    }

    private static void DrawRow(Listing_Standard listing, ISetting setting)
    {
        var top = listing.CurHeight;
        setting.Draw(listing);
        var height = listing.CurHeight - top;
        if (height <= 0f)
        {
            return;
        }
        if (!setting.IsDefault)
        {
            DrawResetButton(listing, setting, top, height);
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

    private void DrawResetAll(Listing_Standard listing)
    {
        string label = LanguageData.Settings.ResetAll.Self;
        var rect = listing.GetRect(SettingRows.RowHeight);
        rect.width = Math.Min(rect.width, TextCache.Size(label).x + 32f);
        if (Widgets.ButtonText(rect, label))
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
}
