// DeclaredSettingsPageTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;
using ilyvion.Laboratory.UI.ColorPicker;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class DeclaredSettingsPageTests
{
    private const string Prefix = "ilyvion.Laboratory.Tests.Settings.";

    private enum Mode
    {
        Slow,
        Fast,
    }

    private sealed class PageSettings : DeclaredSettings
    {
        public readonly Setting<bool> Flag = new("flag", false);
        public readonly Setting<int> Slider = new("slider", 2) { Min = 0, Max = 10 };
        public readonly Setting<float> Stepped = new("stepped", 1.5f)
        {
            Min = 1,
            Max = 3,
            Step = 0.05,
        };
        public readonly Setting<int> Field = new("field", 600) { Min = 0 };
        public readonly Setting<Mode> Mode = new("mode", DeclaredSettingsPageTests.Mode.Slow);
        public readonly Setting<int> Hours = new("hours", 5000)
        {
            Min = 2500,
            Max = 25000,
            Step = 2500,
            ValueLabel = ticks => $"{ticks / 2500} hours",
        };
        public readonly Setting<bool> Custom = new("custom", false);

        public PageSettings()
        {
            Custom.VisibleWhen = () => Flag;
            Custom.DrawRow = (listing, setting) =>
            {
                setting.DrawDefaultRow(listing);
                _ = listing.Label("Warning");
            };
        }
    }

    // What the hooks below saw, and what they answer in place of the player.
    private static readonly List<string> _labels = [];
    private static readonly List<string> _buttons = [];
    private static readonly List<(float Min, float Max)> _sliders = [];
    private static string? _clickedCheckbox;
    private static string? _clickedButton;
    private static float? _sliderPosition;
    private static string? _typedText;
    private static string? _shownText;
    private static bool _clickResetIcon;
    private static int _resetIcons;
    private static readonly List<string> _disabledControls = [];
    private static readonly List<string> _tooltips = [];
    private static readonly List<Rect> _marks = [];
    private static int _searchBoxes;
    private static bool _clickOtherTab;

    private static void OnTooltip(TipSignal tip) => _tooltips.Add(tip.text);

    private static void OnBox(Rect rect, Color color)
    {
        if (color == DeclaredSettings.ChangedMarkColor)
        {
            _marks.Add(rect);
        }
    }

    private static void OnSearchBox() => _searchBoxes++;

    // With every tab clicked, the first one that isn't selected becomes the selected one.
    private static void OnButtonInvisible(ref bool __result) => __result |= _clickOtherTab;

    private static bool OnLabel(string label)
    {
        _labels.Add(label);
        return true;
    }

    private static bool OnCheckbox(string label, ref bool checkOn, bool disabled)
    {
        _labels.Add(label);
        if (disabled)
        {
            _disabledControls.Add(label);
        }
        if (label == _clickedCheckbox)
        {
            checkOn = !checkOn;
        }
        return false;
    }

    private static bool OnSlider(float value, float min, float max, ref float __result)
    {
        _sliders.Add((min, max));
        __result = _sliderPosition ?? value;
        return false;
    }

    private static bool OnTextField(string text, ref string __result)
    {
        _shownText = text;
        __result = _typedText ?? text;
        return false;
    }

    private static bool OnButtonText(string label, bool active, ref bool __result)
    {
        _buttons.Add(label);
        if (!active)
        {
            _disabledControls.Add(label);
        }
        __result = label == _clickedButton;
        return false;
    }

    private static bool OnButtonImage(Texture2D tex, ref bool __result)
    {
        if (tex != TexUI.RotLeftTex)
        {
            return true;
        }
        _resetIcons++;
        __result = _clickResetIcon;
        return false;
    }

    private static ScopedMethodHook Hook(string method, string prefix, params Type[] parameters)
    {
        // The last parameters differ between game versions, so only the first ones are given, and
        // the shortest overload with them is used.
        var original = typeof(Widgets)
            .GetMethods()
            .OrderBy(candidate => candidate.GetParameters().Length)
            .First(candidate =>
                candidate.Name == method
                && candidate
                    .GetParameters()
                    .Take(parameters.Length)
                    .Select(parameter => parameter.ParameterType)
                    .SequenceEqual(parameters)
            );
        return new(original, prefix: new HarmonyMethod(typeof(DeclaredSettingsPageTests), prefix));
    }

    /// <summary>
    /// Draws the page of <paramref name="settings"/> once while the hooks stand in for the player.
    /// </summary>
    private static void DrawPage(DeclaredSettings settings) =>
        DrawHooked(() => settings.DrawPage(new Rect(0f, 0f, 800f, 600f)));

    private static void DrawHooked(Action draw)
    {
        _labels.Clear();
        _buttons.Clear();
        _sliders.Clear();
        _resetIcons = 0;
        _disabledControls.Clear();
        _tooltips.Clear();
        _marks.Clear();
        _searchBoxes = 0;

        using var tooltip = new ScopedMethodHook(
            AccessTools.Method(
                typeof(TooltipHandler),
                nameof(TooltipHandler.TipRegion),
                [typeof(Rect), typeof(TipSignal)]
            ),
            prefix: new HarmonyMethod(typeof(DeclaredSettingsPageTests), nameof(OnTooltip))
        );
        using var box = new ScopedMethodHook(
            AccessTools.Method(typeof(Widgets), nameof(Widgets.DrawBoxSolid)),
            prefix: new HarmonyMethod(typeof(DeclaredSettingsPageTests), nameof(OnBox))
        );
        using var searchBox = new ScopedMethodHook(
            AccessTools.Method(typeof(QuickSearchWidget), nameof(QuickSearchWidget.OnGUI)),
            prefix: new HarmonyMethod(typeof(DeclaredSettingsPageTests), nameof(OnSearchBox))
        );
        using var buttonInvisible = new ScopedMethodHook(
            AccessTools.Method(typeof(Widgets), nameof(Widgets.ButtonInvisible)),
            postfix: new HarmonyMethod(typeof(DeclaredSettingsPageTests), nameof(OnButtonInvisible))
        );
        using var label = Hook(
            nameof(Widgets.Label),
            nameof(OnLabel),
            typeof(Rect),
            typeof(string)
        );
        using var checkbox = Hook(nameof(Widgets.CheckboxLabeled), nameof(OnCheckbox));
        using var slider = Hook(
            nameof(Widgets.HorizontalSlider),
            nameof(OnSlider),
            typeof(Rect),
            typeof(float)
        );
        using var textField = Hook(
            nameof(Widgets.TextField),
            nameof(OnTextField),
            typeof(Rect),
            typeof(string)
        );
        using var buttonText = Hook(
            nameof(Widgets.ButtonText),
            nameof(OnButtonText),
            typeof(Rect),
            typeof(string),
            typeof(bool),
            typeof(bool),
            typeof(bool)
        );
        using var buttonImage = Hook(
            nameof(Widgets.ButtonImage),
            nameof(OnButtonImage),
            typeof(Rect),
            typeof(Texture2D),
            typeof(bool)
        );
        draw();
    }

    private static StateRestorer _restorer = null!;

    [SetUp]
    public static void TranslateSettings()
    {
        _clickedCheckbox = null;
        _clickedButton = null;
        _sliderPosition = null;
        _typedText = null;
        _clickResetIcon = false;
        _clickOtherTab = false;

        _restorer = new StateRestorer();
        for (var number = 0; number < DeclaredSettings.MinSettingsForSearch; number++)
        {
            _restorer.SetTranslation($"{Prefix}Many{number}", $"Many {number}");
        }
        _restorer.SetTranslation(Prefix + "Section.Advanced", "Advanced title");
        foreach (
            var name in new[]
            {
                "Flag",
                "Slider",
                "Stepped",
                "Field",
                "Mode",
                "Mode.Slow",
                "Mode.Fast",
                "Hours",
                "Custom",
            }
        )
        {
            _restorer.SetTranslation(Prefix + name, $"{name} text");
        }
        _restorer.SetTranslation(Prefix + "Flag.Tip", "Flag tip");
    }

    [TearDown]
    public static void CloseWindowsAndRestoreTranslations()
    {
        _restorer.Dispose();
        foreach (
            var window in Find
                .WindowStack.Windows.Where(window =>
                    window
                        is FloatMenu
                            or Dialog_MessageBox
                            or Dialog_ColorPicker
                            or ChooseDefWindow
                )
                .ToList()
        )
        {
            _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
        }
    }

    [Test]
    public static IEnumerator RowsAreDrawnInTheOrderOfDeclarationWithTheirTranslations() =>
        DrawingWindow.RunOnce(() =>
        {
            DrawPage(new PageSettings());

            var stepped = 1.5f.ToString(CultureInfo.CurrentCulture);
            Expect.AreEqual(
                $"Flag text|Slider text|2|Stepped text|{stepped}|Field text|Mode text|Hours text|2 hours",
                string.Join("|", _labels)
            );
            Expect.AreEqual("Mode.Slow text", _buttons[0]);
        });

    [Test]
    public static IEnumerator ASettingIsOnlyDrawnWhileItsConditionIsMet() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            DrawPage(settings);
            Expect.IsFalse(_labels.Contains("Custom text"), "Hidden");

            settings.Flag.Value = true;
            DrawPage(settings);
            Expect.IsTrue(_labels.Contains("Custom text"), "Visible");
        });

    [Test]
    public static IEnumerator ACustomRowCanAddToTheDefaultRow() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            settings.Flag.Value = true;

            DrawPage(settings);

            Expect.AreEqual(
                "Custom text,Warning",
                string.Join(",", _labels.Skip(_labels.Count - 2))
            );
        });

    [Test]
    public static IEnumerator LabelsAndTooltipsCanBeReplaced() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            Expect.AreEqual("Flag tip", settings.Flag.TooltipText);
            Expect.IsNull(settings.Slider.TooltipText, "No tooltip is translated");

            settings.Flag.Label = () => "Other label";
            settings.Flag.Tooltip = () => "Other tip";

            Expect.AreEqual("Other tip", settings.Flag.TooltipText);
            DrawPage(settings);
            Expect.AreEqual("Other label", _labels[0]);
        });

    [Test]
    public static IEnumerator ClickingACheckboxChangesTheSetting() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            _clickedCheckbox = "Flag text";

            DrawPage(settings);

            Expect.IsTrue(settings.Flag.Value);
        });

    [Test]
    public static IEnumerator MovingASliderChangesTheSettingInSteps() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            _sliderPosition = 2.62f;

            DrawPage(settings);

            Expect.AreEqual("(0, 10),(1, 3),(2500, 25000)", string.Join(",", _sliders));
            Expect.AreEqual(3, settings.Slider.Value);
            Expect.AreEqual(2.6f, settings.Stepped.Value);

            _sliderPosition = 11000f;
            DrawPage(settings);
            Expect.AreEqual(10000, settings.Hours.Value);
        });

    [Test]
    public static IEnumerator DrawingThePageDoesNotChangeValuesOutsideTheLimitsOrBetweenSteps() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            settings.Slider.Value = 50;
            settings.Stepped.Value = 1.2345f;
            settings.Field.Value = -5;

            DrawPage(settings);

            Expect.AreEqual(50, settings.Slider.Value);
            Expect.AreEqual(1.2345f, settings.Stepped.Value);
            Expect.AreEqual(-5, settings.Field.Value);
        });

    [Test]
    public static IEnumerator TypingANumberChangesTheSetting() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            _typedText = "750";

            DrawPage(settings);
            Expect.AreEqual(750, settings.Field.Value);

            // The text has to follow the reset, or it would be read back as the value.
            _typedText = null;
            settings.Field.Reset();
            DrawPage(settings);
            Expect.AreEqual(600, settings.Field.Value);
        });

    [Test]
    public static IEnumerator TheDropdownListsTheValuesAndSetsTheChosenOne() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            _clickedButton = "Mode.Slow text";

            DrawPage(settings);

            var options = Find.WindowStack.Windows.OfType<FloatMenu>().Single().options;
            Expect.AreEqual(
                "Mode.Slow text,Mode.Fast text",
                string.Join(",", options.Select(option => option.Label))
            );
            options[1].action();
            Expect.AreEqual(Mode.Fast, settings.Mode.Value);
        });

    [Test]
    public static IEnumerator OnlySettingsThatDifferFromTheirDefaultHaveAResetButton() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            DrawPage(settings);
            Expect.AreEqual(0, _resetIcons);

            settings.Slider.Value = 7;
            _clickResetIcon = true;
            DrawPage(settings);

            Expect.AreEqual(1, _resetIcons);
            Expect.AreEqual(2, settings.Slider.Value);
        });

    [Test]
    public static IEnumerator ResettingAllSettingsAsksForConfirmation() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            settings.Slider.Value = 7;
            settings.Custom.Value = true;
            _clickedButton = "ilyvion.Laboratory.Settings.ResetAll".Translate();

            DrawPage(settings);

            Expect.AreEqual(7, settings.Slider.Value, "Not confirmed yet");
            Find.WindowStack.Windows.OfType<Dialog_MessageBox>().Single().buttonAAction();
            Expect.AreEqual(2, settings.Slider.Value);
            Expect.IsFalse(settings.Custom.Value, "A hidden setting is reset too");
        });

    [Test]
    public static IEnumerator ThePageHasButtonsThatCopyAndPasteAllSettings() =>
        DrawingWindow.RunOnce(() =>
        {
            var clipboard = "";
            _restorer.Set(
                () => SettingsClipboard.Clipboard,
                value => SettingsClipboard.Clipboard = value,
                (() => clipboard, text => clipboard = text)
            );
            var settings = new PageSettings();
            settings.Slider.Value = 7;
            _clickedButton = "ilyvion.Laboratory.Settings.Copy".Translate();
            DrawPage(settings);
            Expect.IsTrue(clipboard.Contains("<slider>7<", StringComparison.Ordinal), clipboard);

            settings.Reset();
            _clickedButton = "ilyvion.Laboratory.Settings.Paste".Translate();
            DrawPage(settings);
            Find.WindowStack.Windows.OfType<Dialog_MessageBox>().Single().buttonAAction();
            Expect.AreEqual(7, settings.Slider.Value);
        });

    /// <summary>
    /// Records the calls of the callbacks of <see cref="PageSettings.Slider"/> and
    /// <see cref="PageSettings.Field"/>.
    /// </summary>
    private static List<string> RecordChanges(PageSettings settings)
    {
        var calls = new List<string>();
        foreach (var setting in new[] { settings.Slider, settings.Field })
        {
            setting.OnChanged = value => calls.Add($"{value}");
            setting.OnChangeFinished = value => calls.Add($"finished {value}");
        }
        return calls;
    }

    private static void DrawPage(DeclaredSettings settings, SettingInput input) =>
        DrawHooked(() => settings.DrawPage(new Rect(0f, 0f, 800f, 600f), input));

    [Test]
    public static IEnumerator DraggingASliderFinishesTheChangeWhenTheMouseIsReleased() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            var calls = RecordChanges(settings);
            var held = new SettingInput(IsMouseHeld: true, IsTyping: false, FocusedControl: 0);

            _sliderPosition = 5f;
            DrawPage(settings, held);
            _sliderPosition = 7f;
            DrawPage(settings, held);
            Expect.AreEqual("5,7", string.Join(",", calls));

            _sliderPosition = null;
            DrawPage(settings, held with { IsMouseHeld = false });
            DrawPage(settings, held with { IsMouseHeld = false });
            Expect.AreEqual("5,7,finished 7", string.Join(",", calls));
        });

    [Test]
    public static IEnumerator ASliderThatIsDraggedBackDoesNotFinishAChange() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            var calls = RecordChanges(settings);
            var held = new SettingInput(IsMouseHeld: true, IsTyping: false, FocusedControl: 0);

            _sliderPosition = 5f;
            DrawPage(settings, held);
            _sliderPosition = 2f;
            DrawPage(settings, held);
            _sliderPosition = null;
            DrawPage(settings, held with { IsMouseHeld = false });

            Expect.AreEqual("5,2", string.Join(",", calls));
        });

    [Test]
    public static IEnumerator TypingANumberFinishesTheChangeWhenTheFieldIsLeft() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            var calls = RecordChanges(settings);
            var typing = new SettingInput(IsMouseHeld: false, IsTyping: true, FocusedControl: 7);

            _typedText = "7";
            DrawPage(settings, typing);
            _typedText = "75";
            DrawPage(settings, typing);
            _typedText = null;
            DrawPage(settings, typing with { IsTyping = false });
            Expect.AreEqual("7,75", string.Join(",", calls));

            DrawPage(settings, new SettingInput(false, false, FocusedControl: 0));
            Expect.AreEqual("7,75,finished 75", string.Join(",", calls));
        });

    [Test]
    public static IEnumerator SavingTheSettingsFinishesAChangeFirst() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            settings.Field.OnChangeFinished = _ => settings.Slider.Value = 9;
            _typedText = "75";
            DrawPage(settings, new SettingInput(false, IsTyping: true, FocusedControl: 7));
            Expect.AreEqual(2, settings.Slider.Value, "Not finished");

            const string Identifier = "ilyvion.Laboratory.Tests";
            const string Handle = nameof(SavingTheSettingsFinishesAChangeFirst);
            try
            {
                LoadedModManager.WriteModSettings(Identifier, Handle, settings);
                Expect.AreEqual(9, settings.Slider.Value, "Finished");

                var saved = LoadedModManager.ReadModSettings<PageSettings>(Identifier, Handle);
                Expect.AreEqual(75, saved.Field.Value);
                Expect.AreEqual(9, saved.Slider.Value, "Saved what the callback changed");
            }
            finally
            {
                File.Delete(LoadedModManager.GetSettingsFilename(Identifier, Handle));
            }
        });

    [Test]
    public static IEnumerator ATypedNumberThatIsNotValidStaysInTheFieldUntilItIsLeft() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            settings.Field.Validator = value => value % 100 == 0;
            var focusedControl = GUIUtility.keyboardControl;
            try
            {
                GUIUtility.keyboardControl = 7;
                _typedText = "75";
                DrawPage(settings);
                Expect.AreEqual(600, settings.Field.Value, "Refused");

                // The field would show the setting's value again if it had dropped the number.
                _typedText = null;
                DrawPage(settings);
                Expect.AreEqual("75", _shownText, "While typing");

                GUIUtility.keyboardControl = 8;
                DrawPage(settings);
                Expect.AreEqual("600", _shownText, "After leaving the field");

                _typedText = "700";
                DrawPage(settings);
                Expect.AreEqual(700, settings.Field.Value, "Accepted");
            }
            finally
            {
                GUIUtility.keyboardControl = focusedControl;
            }
        });

    [Test]
    public static IEnumerator ChoicesThatAreNotValidCanNotBeSelected() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            settings.Mode.Validator = mode => mode != Mode.Fast;
            _clickedButton = "Mode.Slow text";

            DrawPage(settings);

            var options = Find.WindowStack.Windows.OfType<FloatMenu>().Single().options;
            Expect.IsFalse(options[0].Disabled, "Slow");
            Expect.IsTrue(options[1].Disabled, "Fast");
        });

    [Test]
    public static IEnumerator AChangeThatNeedsARestartIsToldBelowItsRow() =>
        DrawingWindow.RunOnce(() =>
        {
            string notice = "ilyvion.Laboratory.Settings.NeedsRestart".Translate();
            var settings = new PageSettings();
            settings.Slider.NeedsRestart = true;
            DrawPage(settings);
            Expect.IsFalse(_labels.Contains(notice), "Unchanged");

            settings.Slider.Value = 7;
            DrawPage(settings);

            Expect.AreEqual(
                $"Slider text,7,{notice},Stepped text",
                string.Join(",", _labels.Skip(1).Take(4))
            );
        });

    private sealed class NoDefaultRowSettings : DeclaredSettings
    {
        public readonly Setting<long> Big = new("big", 1L);
        public readonly Setting<bool> Flag = new("flag", false);
    }

    [Test]
    [ErrorsAllowed("The setting 'big' has no DrawRow")]
    public static IEnumerator ATypeWithoutADefaultRowIsReportedAndTheOthersAreDrawn() =>
        DrawingWindow.RunOnce(() =>
        {
            var errors = LogCapture
                .Run(() => DrawPage(new NoDefaultRowSettings()))
                .Count(message => message.Type == LogType.Error);

            Expect.AreEqual(1, errors);
            Expect.AreEqual("Flag text", string.Join(",", _labels));
        });

    /// <summary>As many settings as a page needs to have a search box, without sections.</summary>
    private sealed class ManySettings : DeclaredSettings
    {
        public readonly Setting<bool> Many0 = new("many0", false);
        public readonly Setting<bool> Many1 = new("many1", false);
        public readonly Setting<bool> Many2 = new("many2", false);
        public readonly Setting<bool> Many3 = new("many3", false);
        public readonly Setting<bool> Many4 = new("many4", false);
        public readonly Setting<bool> Many5 = new("many5", false);
        public readonly Setting<bool> Many6 = new("many6", false);
        public readonly Setting<bool> Many7 = new("many7", false);
        public readonly Setting<bool> Many8 = new("many8", false);
        public readonly Setting<bool> Many9 = new("many9", false);
    }

    private static string GeneralTitle => "ilyvion.Laboratory.Settings.GeneralSection".Translate();

    [Test]
    public static IEnumerator SettingsOfSeveralSectionsAreDividedIntoTabs() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            settings.Mode.Section = "advanced";
            settings.Field.Section = "advanced";

            DrawPage(settings);
            Expect.IsTrue(_labels.Contains("Flag text"), "The first tab is selected");
            Expect.IsFalse(_labels.Contains("Field text"), "The other tab's settings");
            Expect.IsTrue(_labels.Contains(GeneralTitle), "Title of settings without a section");
            Expect.IsTrue(_labels.Contains("Advanced title"), "Title of a section");

            _clickOtherTab = true;
            DrawPage(settings);
            _clickOtherTab = false;
            DrawPage(settings);
            Expect.IsFalse(_labels.Contains("Flag text"), "The first tab is left");
            Expect.IsTrue(_labels.Contains("Field text"), "The clicked tab is selected");
            Expect.IsTrue(_labels.Contains("Mode text"), "All settings of the section");
        });

    [Test]
    public static IEnumerator ThereAreNoTabsWhileOnlyOneSectionHasVisibleSettings() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            settings.Custom.Section = "advanced";

            DrawPage(settings);
            Expect.IsFalse(_labels.Contains("Advanced title"), "Hidden");
            Expect.IsFalse(_labels.Contains(GeneralTitle), "The only section");
            Expect.IsTrue(_labels.Contains("Flag text"), "The settings are drawn");

            settings.Flag.Value = true;
            DrawPage(settings);
            Expect.IsTrue(_labels.Contains("Advanced title"), "Visible");
        });

    [Test]
    public static IEnumerator OnlyAPageWithManySettingsHasASearchBox() =>
        DrawingWindow.RunOnce(() =>
        {
            DrawPage(new PageSettings());
            Expect.AreEqual(0, _searchBoxes, "Few");

            DrawPage(new ManySettings());
            Expect.AreEqual(1, _searchBoxes, "Many");
        });

    [Test]
    public static IEnumerator SearchingFindsSettingsOfAllSectionsByLabelAndTooltip() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new ManySettings();
            settings.Many3.Section = "advanced";
            settings.Many4.Section = "advanced";
            // A setting that draws its own row is found by its texts too.
            settings.Many4.DrawRow = (listing, _) =>
                Widgets.Label(listing.GetRect(30f), "Custom row");
            settings.Many4.Tooltip = () => "Has a NEEDLE in it";
            settings.Many5.Tooltip = () => "Another needle";
            settings.Many5.VisibleWhen = () => false;
            settings.Many1.Label = () => "Needle";
            DrawPage(settings);

            settings.Search!.filter.Text = "needle";
            DrawPage(settings);

            Expect.AreEqual(
                $"{GeneralTitle}|Needle|Advanced title|Custom row",
                string.Join("|", _labels)
            );
            Expect.IsFalse(settings.Search.noResultsMatched);
        });

    [Test]
    public static IEnumerator ASearchWithoutResultsSaysSo() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new ManySettings();
            DrawPage(settings);

            settings.Search!.filter.Text = "no such setting";
            DrawPage(settings);

            Expect.AreEqual(
                "ilyvion.Laboratory.Settings.NoSearchResults".Translate().ToString(),
                string.Join("|", _labels)
            );
            Expect.IsTrue(settings.Search.noResultsMatched);
        });

    [Test]
    public static IEnumerator SettingsThatDifferFromTheirDefaultAreMarked() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            DrawPage(settings);
            Expect.AreEqual(0, _marks.Count, "Unchanged");

            settings.Flag.Value = true;
            settings.Mode.Value = Mode.Fast;
            DrawPage(settings);
            Expect.AreEqual(2, _marks.Count, "Changed");
            Expect.IsTrue(_marks[0].y < _marks[1].y, "Each beside its own row");

            settings.Reset();
            DrawPage(settings);
            Expect.AreEqual(0, _marks.Count, "Reset");
        });

    [Test]
    public static IEnumerator ASettingIsDisabledWhileTheOneItDependsOnIsOff() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            settings.Slider.DependsOn = settings.Flag;
            settings.Mode.DependsOn = settings.Flag;
            string reason = "ilyvion.Laboratory.Settings.DependsOn".Translate("Flag text");
            _sliderPosition = 5f;

            DrawPage(settings);
            Expect.AreEqual(2, settings.Slider.Value, "The slider can't be moved");
            Expect.AreEqual("Mode.Slow text", string.Join(",", _disabledControls));
            Expect.AreEqual(2, _tooltips.Count(tooltip => tooltip == reason), "Tooltips");

            settings.Flag.Value = true;
            DrawPage(settings);
            Expect.AreEqual(5, settings.Slider.Value, "The slider can be moved");
            Expect.IsEmpty(_disabledControls);
            Expect.IsFalse(_tooltips.Contains(reason));
        });

    // The game used to capitalize what comes after a colon in the label, and to remove what is in
    // angle brackets.
    [Test]
    public static IEnumerator TheReasonASettingIsDisabledShowsTheOtherLabelUnchanged() =>
        DrawingWindow.RunOnce(() =>
        {
            const string label = "author: lowerCase.Name<Item>";
            var settings = new PageSettings();
            settings.Flag.Label = () => label;
            settings.Slider.DependsOn = settings.Flag;

            DrawPage(settings);

            var reason = HealthWindowTests.Translated(
                "ilyvion.Laboratory.Settings.DependsOn",
                label
            );
            Expect.IsTrue(_tooltips.Contains(reason), string.Join("\n---\n", _tooltips));
        });

    [Test]
    public static IEnumerator ASettingCanBeDisabledForAnyReason() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new PageSettings();
            var reason = "Another mod is in control";
            settings.Flag.DisabledReason = () => reason;
            settings.Flag.Value = true;
            var enabledInCustomRow = true;
            settings.Custom.DisabledReason = () => reason;
            settings.Custom.DrawRow = (listing, setting) =>
            {
                enabledInCustomRow = GUI.enabled;
                listing.Gap(30f);
            };

            DrawPage(settings);
            Expect.AreEqual("Flag text", string.Join(",", _disabledControls));
            Expect.IsTrue(_tooltips.Contains(reason));
            Expect.IsFalse(enabledInCustomRow, "A custom row can tell");
            Expect.AreEqual(1, _marks.Count, "It is still marked as changed");
            Expect.AreEqual(0, _resetIcons, "It can't be reset by itself");

            reason = null;
            DrawPage(settings);
            Expect.IsEmpty(_disabledControls);
            Expect.IsTrue(enabledInCustomRow);
            Expect.AreEqual(1, _resetIcons);
        });

    private sealed class TypesSettings : DeclaredSettings
    {
        public readonly Setting<Color> Tint = new("tint", Color.white) { Label = () => "Tint" };
        public readonly Setting<DefReference<ThingDef>> Material = new("material", default)
        {
            Label = () => "Material",
            Validator = material => material.Def!.IsStuff,
        };
        public readonly Setting<IReadOnlyList<string>> Names = new("names", [])
        {
            Label = () => "Names",
        };
        public readonly Setting<IReadOnlyList<string>> Others = new("others", [])
        {
            Label = () => "Others",
        };
        public readonly Setting<bool> Flag = new("flag", false);

        public void Register<T>(Action<Listing_Standard, Setting<T>> drawRow)
            where T : notnull => RegisterEditor(drawRow);
    }

    [Test]
    public static IEnumerator AColorIsChosenInAWindow() =>
        DrawingWindow.RunOnce(() =>
        {
            Dialog_ColorPickerTests.RestoreRecentColors(_restorer);
            var settings = new TypesSettings();
            settings.Tint.Validator = color => color.a == 1f;
            // This clicks every invisible button, and the colour is one.
            _clickOtherTab = true;
            DrawPage(settings);
            _clickOtherTab = false;
            var picker = Find.WindowStack.Windows.OfType<Dialog_ColorPicker>().Single();
            var rect = new Rect(0f, 0f, 520f, 300f);

            picker.SetColor(new Color(1f, 0f, 0f, 0.5f));
            _clickedButton = "OK".Translate();
            DrawHooked(() => picker.DoWindowContents(rect));
            Expect.AreEqual(Color.white, settings.Tint.Value, "Not valid");
            Expect.AreEqual(
                $"{"ilyvion.Laboratory.Settings.Color.Apply".Translate()},{_clickedButton}",
                string.Join(",", _disabledControls)
            );

            picker.SetColor(Color.red);
            DrawHooked(() => picker.DoWindowContents(rect));
            Expect.AreEqual(Color.red, settings.Tint.Value, "Valid");
            Expect.IsFalse(Find.WindowStack.Windows.Contains(picker), "Closed");
        });

    [Test]
    public static IEnumerator ADefIsChosenFromTheValidOnes() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new TypesSettings();
            _clickedButton = "None".Translate();
            DrawPage(settings);
            _clickedButton = null;

            var window = Find.WindowStack.Windows.OfType<ChooseDefWindow>().Single();
            Expect.IsNull(window.Matches[0].Def, "No def is the default, so it is a choice");
            Expect.IsTrue(window.Matches[0].IsChosen);
            Expect.IsTrue(window.Matches.Any(choice => choice.Def == ThingDefOf.Steel));
            Expect.IsTrue(window.Matches.Skip(1).All(choice => ((ThingDef)choice.Def!).IsStuff));
            DrawHooked(() => window.DoWindowContents(new Rect(0f, 0f, 420f, 560f)));
            Expect.IsTrue(_labels.Contains(window.Matches[1].Label), "Drawn");

            // Found by the name of the def and not only by its label.
            window.Search.filter.Text = "woodlog";
            window.UpdateMatches();
            window.Matches.Single(choice => choice.Def == ThingDefOf.WoodLog).Choose();
            Expect.AreEqual(ThingDefOf.WoodLog, settings.Material.Value.Def);

            DrawPage(settings);
            Expect.IsTrue(_buttons.Contains(ThingDefOf.WoodLog.LabelCap), "The label is shown");

            window.Search.filter.Text = "no such def";
            window.UpdateMatches();
            DrawHooked(() => window.DoWindowContents(new Rect(0f, 0f, 420f, 560f)));
            Expect.IsTrue(
                _labels.Contains("ilyvion.Laboratory.Settings.NoDefsFound".Translate()),
                "No results"
            );
        });

    [Test]
    public static IEnumerator ADefThatIsNotLoadedIsShownByItsName() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new TypesSettings();
            settings.Material.Value = "ilyvion_Laboratory_NoSuchDef";

            DrawPage(settings);

            Expect.IsTrue(
                _buttons.Contains(
                    "ilyvion.Laboratory.Settings.MissingDef".Translate(
                        "ilyvion_Laboratory_NoSuchDef"
                    )
                )
            );
        });

    // The game used to capitalize what comes after a colon in the name, and to remove what is in
    // angle brackets.
    [Test]
    public static void TheNameOfADefThatIsNotLoadedIsShownUnchanged()
    {
        const string defName = "author: lowerCase.Name<Item>";
        var material = new TypesSettings().Material;

        Expect.AreEqual(
            HealthWindowTests.Translated("ilyvion.Laboratory.Settings.MissingDef", defName),
            material.ValueText(defName)
        );
    }

    [Test]
    public static IEnumerator ACollectionIsOnlyOnThePageIfTheModDrawsIt() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new TypesSettings();
            var drawn = new List<string>();
            settings.Others.DrawRow = (_, setting) => drawn.Add($"row {setting.Name}");
            DrawPage(settings);
            Expect.AreEqual("row others", string.Join(",", drawn), "Without an editor");

            drawn.Clear();
            settings.Register<IReadOnlyList<string>>(
                (_, setting) => drawn.Add($"editor {setting.Name}")
            );
            DrawPage(settings);
            Expect.AreEqual("editor names,row others", string.Join(",", drawn), "With an editor");
        });

    [Test]
    public static IEnumerator AnEditorCanAddToTheDefaultRow() =>
        DrawingWindow.RunOnce(() =>
        {
            var settings = new TypesSettings();
            settings.Register<bool>(
                (listing, setting) =>
                {
                    setting.DrawDefaultRow(listing);
                    _ = listing.Label("Editor");
                }
            );
            settings.Flag.DrawRow = (listing, setting) =>
            {
                setting.DrawDefaultRow(listing);
                _ = listing.Label("Row");
            };

            DrawPage(settings);

            Expect.AreEqual("Flag text,Editor,Row", string.Join(",", _labels.Skip(2)));
        });

    private sealed class PageMod(ModContentPack content) : IlyvionMod(content);

    [Test]
    public static IEnumerator AModDrawsItsDeclaredSettingsOnceTheyAreLoaded() =>
        DrawingWindow.RunOnce(() =>
        {
            var mod = new PageMod(IlyvionModTests.CreateMod().Content);
            var rect = new Rect(0f, 0f, 800f, 600f);

            DrawHooked(() => mod.DoSettingsWindowContents(rect));
            Expect.IsEmpty(_labels);

            _ = mod.GetSettings<PageSettings>();
            DrawHooked(() => mod.DoSettingsWindowContents(rect));
            Expect.IsTrue(_labels.Contains("Flag text"), string.Join(",", _labels));
        });
}
