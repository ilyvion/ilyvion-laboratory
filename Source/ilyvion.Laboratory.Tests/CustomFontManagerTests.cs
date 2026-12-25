// CustomFontManagerTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class CustomFontManagerTests
{
    private const string UnregisteredKeyError = "No font is registered for key";

    private bool originalFeatureEnabled;

    [SetUp]
    public void SetUp()
    {
        originalFeatureEnabled = CustomFontManager.featureEnabled;
        CustomFontManager.featureEnabled = true;
        CustomFontManager.Instance.ClearFont();
    }

    [TearDown]
    public void TearDown()
    {
        CustomFontManager.featureEnabled = true;
        CustomFontManager.Instance.ClearFont();
        CustomFontManager.featureEnabled = originalFeatureEnabled;
    }

    // Unity ignores the size asked for when the computer doesn't have the font.
    private static string InstalledFont => Font.GetOSInstalledFontNames()[0];

    // Keys stay registered, and logged as unregistered, for as long as the game runs.
    private static string UniqueKey() => Guid.NewGuid().ToString();

    private static string RegisteredKey()
    {
        var key = UniqueKey();
        CustomFontManager.Instance.AddFont(key, 14, "Arial");
        return key;
    }

    private static int ErrorCount(string key) =>
        Log.Messages.Count(m =>
            m.text.StartsWith(
                $"[ilyvion's Laboratory] {UnregisteredKeyError} '{key}'",
                StringComparison.Ordinal
            )
        );

    // The log merges identical consecutive messages, so another key is used in between.
    [Test]
    [ErrorsAllowed(UnregisteredKeyError)]
    public static void EachUnregisteredKeyIsLoggedOnce()
    {
        var manager = CustomFontManager.Instance;
        var first = UniqueKey();
        var second = UniqueKey();

        manager.UseFont(first);
        manager.UseFont(second);
        manager.UseFont(first);

        Expect.AreEqual(1, ErrorCount(first));
        Expect.AreEqual(1, ErrorCount(second));
    }

    [Test]
    [ErrorsAllowed(UnregisteredKeyError)]
    public static void UnregisteredKeyStillBecomesTheCurrentKey()
    {
        var key = UniqueKey();

        CustomFontManager.Instance.UseFont(key);

        Expect.AreEqual(key, CustomFontManager.Instance.CurrentFontKey);
    }

    [Test]
    public static void RegisteredKeyIsUsedWithoutAnError()
    {
        var key = RegisteredKey();

        CustomFontManager.Instance.UseFont(key);

        Expect.AreEqual(key, CustomFontManager.Instance.CurrentFontKey);
        Expect.AreEqual(0, ErrorCount(key));
    }

    [Test]
    public static void ScopeGoesBackToTheGameFontWhenNoCustomFontWasInUse()
    {
        var key = RegisteredKey();

        using (GUIScope.CustomFont(key))
        {
            Expect.AreEqual(key, CustomFontManager.Instance.CurrentFontKey);
        }

        Expect.IsNull(CustomFontManager.Instance.CurrentFontKey);
    }

    [Test]
    public static void NestedScopeGoesBackToTheOuterFont()
    {
        var manager = CustomFontManager.Instance;
        var outer = RegisteredKey();
        var inner = RegisteredKey();

        using (GUIScope.CustomFont(outer))
        {
            using (GUIScope.CustomFont(inner))
            {
                Expect.AreEqual(inner, manager.CurrentFontKey);
                manager.CurrentLineHeight = 123f;
                manager.CurrentFontStyle = new GUIStyle();
            }

            Expect.AreEqual(outer, manager.CurrentFontKey);
        }

        Expect.IsNull(manager.CurrentFontKey);
        Expect.IsNull(manager.CurrentFontStyle);
        Expect.IsFalse(manager.CurrentLineHeight.HasValue);
    }

    [Test]
    public static void ScopeGoesBackToThePreviousFontAfterAnException()
    {
        var key = RegisteredKey();

        try
        {
            using (GUIScope.CustomFont(key))
            {
                throw new InvalidOperationException();
            }
        }
        catch (InvalidOperationException) { }

        Expect.IsNull(CustomFontManager.Instance.CurrentFontKey);
    }

    [Test]
    public static void DisposingAScopeAgainLeavesTheCurrentFontAlone()
    {
        var key = RegisteredKey();
        var scope = GUIScope.CustomFont(RegisteredKey());
        scope.Dispose();
        CustomFontManager.Instance.UseFont(key);

        scope.Dispose();

        Expect.AreEqual(key, CustomFontManager.Instance.CurrentFontKey);
    }

    [Test]
    [ErrorsAllowed("CustomFontManager is not active")]
    public static void NothingHappensButAnErrorWhenTheFeatureIsNotEnabled()
    {
        var manager = CustomFontManager.Instance;
        var current = RegisteredKey();
        var added = UniqueKey();
        manager.UseFont(current);
        CustomFontManager.featureEnabled = false;

        var calls = new Dictionary<string, Action>
        {
            [nameof(manager.AddFont)] = () => manager.AddFont(added, 14, "Arial"),
            [nameof(manager.UseFont)] = () => manager.UseFont(added),
            [nameof(manager.ClearFont)] = manager.ClearFont,
        };
        foreach (var (name, call) in calls)
        {
            Expect.AreEqual(1, LogCapture.Errors(call).Count, $"Errors from {name}");
            Expect.AreEqual(current, manager.CurrentFontKey, $"Current key after {name}");
        }

        manager.SetCurrentFontKey(added);
        Expect.IsTrue(manager.CurrentFont is null, "The font wasn't added");
    }

    [Test]
    [WarningsAllowed("is already registered; overwriting it")]
    public static void AddingAFontForAKeyAgainWarnsAndReplacesIt()
    {
        var manager = CustomFontManager.Instance;
        var key = RegisteredKey();

        var warnings = LogCapture.Run(() => manager.AddFont(key, 40, InstalledFont));
        manager.UseFont(key);

        Expect.AreEqual(
            1,
            warnings.Count(m =>
                m.Type == LogType.Warning && m.Message.Contains(key, StringComparison.Ordinal)
            )
        );
        Expect.AreEqual(40, manager.CurrentFont?.fontSize ?? 0);
    }

    private static int _heightCalculations;

    private static void CountHeightCalculation() => _heightCalculations++;

    private static ScopedMethodHook HeightCalculationCounter()
    {
        _heightCalculations = 0;
        return new ScopedMethodHook(
            AccessTools.Method(typeof(Text), nameof(Text.CalcHeight)),
            prefix: new HarmonyMethod(
                typeof(CustomFontManagerTests),
                nameof(CountHeightCalculation)
            )
        );
    }

    private static GUIStyle?[] CurrentStyles()
    {
        var manager = CustomFontManager.Instance;
        return
        [
            manager.CurrentFontStyle,
            manager.CurrentTextFieldStyle,
            manager.CurrentTextAreaStyle,
            manager.CurrentTextAreaReadOnlyStyle,
        ];
    }

    // Styles can only be made while the game draws its UI.
    [Test]
    public static IEnumerator EachFontKeepsItsOwnCachedValues()
    {
        var manager = CustomFontManager.Instance;
        var small = UniqueKey();
        var large = UniqueKey();
        manager.AddFont(small, 20, InstalledFont);
        manager.AddFont(large, 40, InstalledFont);

        object?[] ReadValues()
        {
            return [manager.CurrentFont, .. CurrentStyles()];
        }

        return DrawingWindow.RunOnce(() =>
        {
            manager.UseFont(small);
            var smallValues = ReadValues();
            Expect.None(smallValues, value => value == null, "The small font has every value");
            Expect.AreEqual(20, manager.CurrentFont!.fontSize);
            Expect.ReferencesAreEqual(manager.CurrentFont, manager.CurrentFontStyle!.font);
            _ = manager.CurrentLineHeight;
            _ = manager.CurrentSpaceBetweenLines;

            manager.UseFont(large);
            var largeValues = ReadValues();
            Expect.AreEqual(40, manager.CurrentFont!.fontSize);
            Expect.ReferencesAreEqual(manager.CurrentFont, manager.CurrentFontStyle!.font);
            for (var i = 0; i < smallValues.Length; i++)
            {
                Expect.ReferencesAreNotEqual(smallValues[i], largeValues[i], $"Value {i}");
            }

            using (HeightCalculationCounter())
            {
                manager.UseFont(small);
                var smallAgain = ReadValues();
                Expect.IsTrue(manager.CurrentLineHeight.HasValue);
                Expect.IsTrue(manager.CurrentSpaceBetweenLines.HasValue);
                Expect.AreEqual(0, _heightCalculations, "Heights measured again");
                for (var i = 0; i < smallValues.Length; i++)
                {
                    Expect.ReferencesAreEqual(smallValues[i], smallAgain[i], $"Value {i} again");
                }

                manager.UseFont(large);
                Expect.IsTrue(manager.CurrentLineHeight.HasValue);
                Expect.AreEqual(1, _heightCalculations, "Line heights measured for a new font");
            }

            manager.ClearFont();
            Expect.All(ReadValues(), value => value == null, "No custom values without a font");
        });
    }

    // Regression guard: only the size and names used to be replaced, so a key that had already been
    // drawn with kept its old font, styles and measurements.
    [Test]
    [WarningsAllowed("is already registered; overwriting it")]
    public static IEnumerator AddingAFontAgainReplacesTheValuesOfAKeyInUse()
    {
        var manager = CustomFontManager.Instance;
        var key = UniqueKey();
        manager.AddFont(key, 20, InstalledFont);

        return DrawingWindow.RunOnce(() =>
        {
            manager.UseFont(key);
            var oldStyles = CurrentStyles();
            _ = manager.CurrentLineHeight;
            _ = manager.CurrentSpaceBetweenLines;

            manager.AddFont(key, 40, InstalledFont);

            Expect.AreEqual(key, manager.CurrentFontKey);
            Expect.AreEqual(40, manager.CurrentFont!.fontSize);
            var newStyles = CurrentStyles();
            for (var i = 0; i < newStyles.Length; i++)
            {
                Expect.ReferencesAreNotEqual(oldStyles[i], newStyles[i], $"Style {i}");
                Expect.ReferencesAreEqual(
                    manager.CurrentFont,
                    newStyles[i]!.font,
                    $"Font of style {i}"
                );
            }

            using (HeightCalculationCounter())
            {
                _ = manager.CurrentLineHeight;
                Expect.AreEqual(1, _heightCalculations, "Line height measured again");
                _ = manager.CurrentSpaceBetweenLines;
                Expect.AreEqual(3, _heightCalculations, "Space between lines measured again");
            }
        });
    }

    [Test]
    [WarningsAllowed("is already registered; overwriting it")]
    public static void AddingAFontAgainLeavesTheKeyInUseAlone()
    {
        var manager = CustomFontManager.Instance;
        var current = UniqueKey();
        var other = UniqueKey();
        manager.AddFont(current, 20, InstalledFont);
        manager.AddFont(other, 20, InstalledFont);
        manager.UseFont(other);
        _ = manager.CurrentFont;
        manager.UseFont(current);
        var font = manager.CurrentFont;

        manager.AddFont(other, 40, InstalledFont);

        Expect.AreEqual(current, manager.CurrentFontKey);
        Expect.ReferencesAreEqual(font, manager.CurrentFont);
        manager.UseFont(other);
        Expect.AreEqual(40, manager.CurrentFont!.fontSize);
    }

    // Regression guard: the game font's measurements used to be cached for the key, and were still
    // used once it had a font.
    [Test]
    public static void UnregisteredKeyHasNoMeasurementsUntilAFontIsAdded()
    {
        var manager = CustomFontManager.Instance;
        var key = UniqueKey();
        manager.SetCurrentFontKey(key);

        Expect.IsFalse(manager.CurrentLineHeight.HasValue, "Line height without a font");
        Expect.IsFalse(manager.CurrentSpaceBetweenLines.HasValue, "Space without a font");

        manager.AddFont(key, 20, InstalledFont);

        Expect.IsTrue(manager.CurrentLineHeight.HasValue, "Line height with a font");
        Expect.IsTrue(manager.CurrentSpaceBetweenLines.HasValue, "Space with a font");
    }

    // RimWorld 1.7 logs a warning of its own, which doesn't name the key.
    private const string GameMissingFontWarning = "is not installed, using the default font";

    private const string MissingFont = "ilyvion.Laboratory.Tests missing font";

    private static int MissingFontWarnings(string key, Action action) =>
        LogCapture
            .Run(action)
            .Count(m =>
                m.Type == LogType.Warning
                && m.Message.Contains(key, StringComparison.Ordinal)
                && m.Message.Contains(MissingFont, StringComparison.Ordinal)
            );

    // Regression guard: Unity gives a font that isn't installed a size of 14, whatever size was
    // asked for.
    [Test]
    [WarningsAllowed("None of the fonts", GameMissingFontWarning)]
    public static IEnumerator FontThatIsNotInstalledIsDrawnAtTheRequestedSize()
    {
        var manager = CustomFontManager.Instance;
        var small = UniqueKey();
        var large = UniqueKey();
        manager.AddFont(small, 14, MissingFont);
        manager.AddFont(large, 42, MissingFont);

        return DrawingWindow.RunOnce(() =>
        {
            var content = new GUIContent("Some text to measure");
            manager.UseFont(small);
            var smallSizes = CurrentStyles().Select(s => s!.CalcSize(content)).ToArray();
            manager.UseFont(large);
            var largeSizes = CurrentStyles().Select(s => s!.CalcSize(content)).ToArray();

            for (var i = 0; i < smallSizes.Length; i++)
            {
                Expect.GreaterThan(largeSizes[i].x, smallSizes[i].x * 2f, $"Width of style {i}");
                Expect.GreaterThan(largeSizes[i].y, smallSizes[i].y * 1.5f, $"Height of style {i}");
            }
        });
    }

    [Test]
    [WarningsAllowed("None of the fonts", GameMissingFontWarning)]
    public static void FontThatIsNotInstalledIsWarnedAboutOnce()
    {
        var manager = CustomFontManager.Instance;
        var key = UniqueKey();

        var warnings = MissingFontWarnings(
            key,
            () =>
            {
                manager.AddFont(key, 20, MissingFont);
                manager.UseFont(key);
                _ = manager.CurrentFont;
                manager.ClearFont();
                manager.UseFont(key);
                _ = manager.CurrentFont;
            }
        );

        Expect.AreEqual(1, warnings);
    }

    [Test]
    public static void MissingFontWithAnInstalledAlternativeIsNotWarnedAbout()
    {
        var manager = CustomFontManager.Instance;
        var key = UniqueKey();

        var warnings = MissingFontWarnings(
            key,
            () =>
            {
                manager.AddFont(key, 20, MissingFont, InstalledFont);
                manager.UseFont(key);
                _ = manager.CurrentFont;
            }
        );

        Expect.AreEqual(0, warnings);
    }

    [TestCase("C059", ExpectedResult = true)]
    [TestCase("C059 Roman", ExpectedResult = true)]
    [TestCase("c059 roman", ExpectedResult = true)]
    [TestCase("C05", ExpectedResult = false)]
    [TestCase("Arial", ExpectedResult = false)]
    public static bool FontIsInstalledByItsFullOrFamilyName(string font) =>
        CustomFontManager.AnyInstalled(["Missing", font], ["C059 Bold", "C059 Roman"]);

    // Compiled mods can call the constructor, so it has to stay public.
    [Test]
    public static void PublicConstructorIsKeptAsObsolete()
    {
        var constructor = typeof(CustomFontManager).GetConstructor(Type.EmptyTypes);

        Expect.IsTrue(constructor?.IsDefined(typeof(ObsoleteAttribute), false) == true);
    }
}
