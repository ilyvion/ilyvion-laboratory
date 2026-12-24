namespace ilyvion.Laboratory;

[SinceVersion(0, 2, 0)]
public class CustomFontManager
{
    internal static bool featureEnabled;

    [SinceVersion(0, 2, 0)]
    public static void EnableFeature() => featureEnabled = true;

    [SinceVersion(0, 2, 0)]
    public static CustomFontManager Instance
    {
        get
        {
            if (field != null)
            {
                return field;
            }
            field = new CustomFontManager([]);
            return field;
        }
    }

    private readonly HashSet<string> loggedUnregisteredKeys;
    private readonly Dictionary<string, (int size, string[] fonts)> customFontParams = [];
    private readonly Dictionary<string, Font> customFonts = [];
    private readonly Dictionary<string, float> customFontLineHeights = [];
    private readonly Dictionary<string, float> customFontSpaceBetweenLines = [];
    private readonly Dictionary<string, GUIStyle> customFontStyles = [];
    private readonly Dictionary<string, GUIStyle> customTextFieldStyles = [];
    private readonly Dictionary<string, GUIStyle> customTextAreaStyles = [];
    private readonly Dictionary<string, GUIStyle> customTextAreaReadOnlyStyles = [];

    [SinceVersion(0, 2, 0)]
    [Obsolete(
        "Fonts used through any instance other than CustomFontManager.Instance have no effect. "
            + "Use CustomFontManager.Instance instead. Will be removed in 0.38.0."
    )]
    public CustomFontManager()
        : this([]) { }

    private CustomFontManager(HashSet<string> loggedUnregisteredKeys)
    {
        this.loggedUnregisteredKeys = loggedUnregisteredKeys;
    }

    [SinceVersion(0, 2, 0)]
    public string? CurrentFontKey { get; private set; }

    internal Font? CurrentFont
    {
        get
        {
            if (field != null)
            {
                return field;
            }

            if (CurrentFontKey == null)
            {
                return null;
            }

            if (!customFonts.TryGetValue(CurrentFontKey, out field))
            {
                if (customFontParams.TryGetValue(CurrentFontKey, out var fontParams))
                {
                    field = Font.CreateDynamicFontFromOSFont(fontParams.fonts, fontParams.size);
                    customFonts.Add(CurrentFontKey, field);
                }
            }

            return field;
        }
        private set;
    }

    internal float? CurrentLineHeight
    {
        get
        {
            if (field.HasValue)
            {
                return field;
            }

            if (CurrentFontKey == null)
            {
                return null;
            }

            if (customFontLineHeights.TryGetValue(CurrentFontKey, out var currentLineHeight))
            {
                field = currentLineHeight;
            }
            else
            {
                currentLineHeight = Text.CalcHeight("W", 999f);
                field = currentLineHeight;
                customFontLineHeights.Add(CurrentFontKey, currentLineHeight);
            }

            return field;
        }
        set;
    }

    internal float? CurrentSpaceBetweenLines
    {
        get
        {
            if (field.HasValue)
            {
                return field;
            }

            if (CurrentFontKey == null)
            {
                return null;
            }

            if (
                customFontSpaceBetweenLines.TryGetValue(
                    CurrentFontKey,
                    out var currentSpaceBetweenLines
                )
            )
            {
                field = currentSpaceBetweenLines;
            }
            else
            {
                currentSpaceBetweenLines =
                    Text.CalcHeight("W\nW", 999f) - (Text.CalcHeight("W", 999f) * 2f);
                field = currentSpaceBetweenLines;
                customFontSpaceBetweenLines.Add(CurrentFontKey, currentSpaceBetweenLines);
            }

            return field;
        }
        set;
    }

    internal GUIStyle? CurrentFontStyle
    {
        get
        {
            if (field != null)
            {
                return field;
            }

            if (CurrentFontKey == null)
            {
                return null;
            }

            if (!customFontStyles.TryGetValue(CurrentFontKey, out field))
            {
                var currentFont = CurrentFont;
                if (currentFont != null)
                {
                    field = new(GUI.skin.label) { font = currentFont };
                    customFontStyles.Add(CurrentFontKey, field);
                }
            }

            return field;
        }
        set;
    }

    internal GUIStyle? CurrentTextFieldStyle
    {
        get
        {
            if (field != null)
            {
                return field;
            }

            if (CurrentFontKey == null)
            {
                return null;
            }

            if (!customTextFieldStyles.TryGetValue(CurrentFontKey, out field))
            {
                var currentFont = CurrentFont;
                if (currentFont != null)
                {
                    field = new(GUI.skin.textField)
                    {
                        font = currentFont,
                        alignment = TextAnchor.MiddleLeft,
                    };
                    customTextFieldStyles.Add(CurrentFontKey, field);
                }
            }

            return field;
        }
        set;
    }

    internal GUIStyle? CurrentTextAreaStyle
    {
        get
        {
            if (field != null)
            {
                return field;
            }

            if (CurrentFontKey == null)
            {
                return null;
            }

            if (!customTextAreaStyles.TryGetValue(CurrentFontKey, out field))
            {
                var currentFont = CurrentFont;
                if (currentFont != null)
                {
                    field = new(GUI.skin.textField)
                    {
                        font = currentFont,
                        alignment = TextAnchor.UpperLeft,
                        wordWrap = true,
                    };
                    customTextAreaStyles.Add(CurrentFontKey, field);
                }
            }

            return field;
        }
        set;
    }

    internal GUIStyle? CurrentTextAreaReadOnlyStyle
    {
        get
        {
            if (field != null)
            {
                return field;
            }

            if (CurrentFontKey == null)
            {
                return null;
            }

            if (!customTextAreaReadOnlyStyles.TryGetValue(CurrentFontKey, out field))
            {
                var currentFont = CurrentFont;
                if (currentFont != null)
                {
                    field = new(GUI.skin.textField)
                    {
                        font = currentFont,
                        alignment = TextAnchor.UpperLeft,
                        wordWrap = true,
                    };
                    field.normal.background = null;
                    field.active.background = null;
                    field.onHover.background = null;
                    field.hover.background = null;
                    field.onFocused.background = null;
                    field.focused.background = null;
                    customTextAreaReadOnlyStyles.Add(CurrentFontKey, field);
                }
            }

            return field;
        }
        set;
    }

    private static void LogFeatureNotEnabled() =>
        Logger.LogError(
            "CustomFontManager is not active. Make sure you call CustomFontManager.EnableFeature() in your mod's constructor to enable it."
        );

    [SinceVersion(0, 2, 0)]
    public void AddFont(string key, int size, params string[] fonts)
    {
        if (!featureEnabled)
        {
            LogFeatureNotEnabled();
            return;
        }
        if (customFontParams.ContainsKey(key))
        {
            Logger.LogWarning($"A font for key '{key}' is already registered; overwriting it.");
        }
        customFontParams[key] = (size, fonts);
    }

    /// <summary>
    /// Draws text in the font registered for <paramref name="key"/> until <see cref="ClearFont"/>
    /// is called. A key without a registered font is logged as an error once, and leaves text in
    /// the game's own font. Use <see cref="UI.GUIScope.CustomFont"/> to go back to the previous
    /// font automatically.
    /// </summary>
    [SinceVersion(0, 2, 0)]
    public void UseFont(string key)
    {
        if (!featureEnabled)
        {
            LogFeatureNotEnabled();
            return;
        }

        // Consumers without nullable checks can pass null, which acts like ClearFont.
        if (key != null && !customFontParams.ContainsKey(key) && loggedUnregisteredKeys.Add(key))
        {
            Logger.LogError(
                $"No font is registered for key '{key}', so text is drawn in the game's own font. Make sure you call CustomFontManager.Instance.AddFont() with this key first."
            );
        }

        SetCurrentFontKey(key);
    }

    [SinceVersion(0, 2, 0)]
    public void ClearFont()
    {
        if (!featureEnabled)
        {
            LogFeatureNotEnabled();
            return;
        }

        SetCurrentFontKey(null);
    }

    /// <summary>
    /// Makes <paramref name="key"/> the current key without any checks, and drops the values
    /// cached for the previous one.
    /// </summary>
    internal void SetCurrentFontKey(string? key)
    {
        CurrentFontKey = key;
        CurrentFont = null;
        CurrentFontStyle = null;
        CurrentTextFieldStyle = null;
        CurrentTextAreaStyle = null;
        CurrentTextAreaReadOnlyStyle = null;
        CurrentLineHeight = null;
        CurrentSpaceBetweenLines = null;
    }
}
