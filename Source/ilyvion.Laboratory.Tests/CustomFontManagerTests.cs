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

    // Compiled mods can call the constructor, so it has to stay public.
    [Test]
    public static void PublicConstructorIsKeptAsObsolete()
    {
        var constructor = typeof(CustomFontManager).GetConstructor(Type.EmptyTypes);

        Expect.IsTrue(constructor?.IsDefined(typeof(ObsoleteAttribute), false) == true);
    }
}
