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
            return
            [
                manager.CurrentFont,
                manager.CurrentFontStyle,
                manager.CurrentTextFieldStyle,
                manager.CurrentTextAreaStyle,
                manager.CurrentTextAreaReadOnlyStyle,
            ];
        }

        var done = false;
        var window = new DrawingWindow(() =>
        {
            if (done)
            {
                return;
            }
            done = true;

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

            using (
                new ScopedMethodHook(
                    AccessTools.Method(typeof(Text), nameof(Text.CalcHeight)),
                    prefix: new HarmonyMethod(
                        typeof(CustomFontManagerTests),
                        nameof(CountHeightCalculation)
                    )
                )
            )
            {
                _heightCalculations = 0;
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
        Find.WindowStack.Add(window);
        try
        {
            for (var frame = 0; frame < 300 && !done; frame++)
            {
                yield return null;
            }
        }
        finally
        {
            _ = Find.WindowStack.TryRemove(window, doCloseSound: false);
        }

        Expect.IsTrue(done, "The window was drawn");
    }

    private sealed class DrawingWindow(Action draw) : Window
    {
        public override void DoWindowContents(Rect inRect) => draw();
    }

    // Compiled mods can call the constructor, so it has to stay public.
    [Test]
    public static void PublicConstructorIsKeptAsObsolete()
    {
        var constructor = typeof(CustomFontManager).GetConstructor(Type.EmptyTypes);

        Expect.IsTrue(constructor?.IsDefined(typeof(ObsoleteAttribute), false) == true);
    }
}
