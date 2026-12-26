// BackCompatHealthTabTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;
using DevTools.Testing;
using ilyvion.LaboratoryMod;
using Verse.Profile;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class BackCompatHealthTabTests
{
    private const string TabKeys = HealthKeys + "BackCompat.";
    private const string RenamedClass = "SomeMod.RenamedClass";
    private const string RemovedClass = "SomeMod.RemovedClass";
    private const string CustomClass = "SomeMod.CustomClass";

    private sealed class OldType;

    private sealed class NewType;

    private static ModContentPack Laboratory => IlyvionsLaboratoryMod._mod.Content;

    private static string TabTitle => Translated(HealthKeys + "Tab.BackCompat");

    /// <summary>Like the health window's, without any replacements.</summary>
    private static StateRestorer PinStateAndReplacements()
    {
        var restorer = PinState();
        restorer.Set(
            () => CustomBackCompatibility.TypeReplacements,
            v => CustomBackCompatibility.TypeReplacements = v,
            []
        );
        restorer.Set(
            () => CustomBackCompatibility.ProvidedClassNameReplacements,
            v => CustomBackCompatibility.ProvidedClassNameReplacements = v,
            []
        );
        restorer.Set(
            () => CustomBackCompatibility.CustomReplacements,
            v => CustomBackCompatibility.CustomReplacements = v,
            []
        );
        return restorer;
    }

    private static XmlElement Element(string className)
    {
        var node = new XmlDocument().CreateElement("thing");
        node.SetAttribute("Class", className);
        return node;
    }

    /// <summary>Has the game look up the class of a saved object, as when it loads one.</summary>
    private static void LookUp(string className, Type? baseType = null) =>
        _ = BackCompatibility.GetBackCompatibleType(
            baseType ?? typeof(object),
            className,
            Element(className)
        );

    /// <summary>Loads objects of a save through each kind of replacement.</summary>
    private static void ConvertObjects()
    {
        CustomBackCompatibility.RegisterBaseTypeReplacement(typeof(OldType), typeof(NewType));
        CustomBackCompatibility.RegisterProvidedClassNameReplacement(RenamedClass, typeof(NewType));
        CustomBackCompatibility.RegisterProvidedClassNameDummy(RemovedClass);
        CustomBackCompatibility.RegisterCustomReplacement(
            (_, name, _) => name == CustomClass ? typeof(NewType) : null
        );

        BackCompatConversions.Current.BeginLoading();
        LookUp(typeof(OldType).ToString(), typeof(OldType));
        LookUp(RenamedClass);
        LookUp(RenamedClass);
        LookUp(RemovedClass);
        LookUp(CustomClass);
        // Not converted.
        LookUp("Verse.Thing");
        BackCompatConversions.Current.EndLoading();
    }

    private static string Replaced(string className, int count) =>
        Translated(TabKeys + "Replaced", className, typeof(NewType).FullName, count);

    [Test]
    public static IEnumerator TheConversionsOfTheSelectedModAreListed()
    {
        using var restorer = PinStateAndReplacements();
        ConvertObjects();
        var window = new HealthWindow();
        window.Select(all: false, Laboratory);

        yield return Draw(window);

        Expect.AreEqual(TabTitle, string.Join(",", _tabs));
        // The tab's title is drawn after its contents.
        ExpectDetails(
            Translated(TabKeys + "Total", 5),
            Replaced(CustomClass, 1),
            Translated(TabKeys + "Dropped", RemovedClass, 1),
            Replaced(RenamedClass, 2),
            Replaced(typeof(OldType).ToString(), 1),
            TabTitle
        );
        Expect.IsTrue(_icons.All(status => status == HealthStatus.Healthy), "Everything is green");
    }

    [Test]
    public static IEnumerator OnlyTheCountIsShownWhenAllModsAreSelected()
    {
        using var restorer = PinStateAndReplacements();
        ConvertObjects();

        yield return Draw(new HealthWindow());

        ExpectDetails(Laboratory.Name, Translated(TabKeys + "Total", 5), TabTitle);
    }

    // The dummy's type is the library's own, which doesn't tell which mod registered it.
    [Test]
    public static void ADummyBelongsToTheAssemblyThatRegisteredIt()
    {
        using var restorer = PinStateAndReplacements();
        CustomBackCompatibility.RegisterBaseTypeDummy(typeof(OldType));
        CustomBackCompatibility.RegisterProvidedClassNameDummy(RemovedClass);

        TypeReplacement[] dummies =
        [
            CustomBackCompatibility.TypeReplacements[typeof(OldType)],
            CustomBackCompatibility.ProvidedClassNameReplacements[RemovedClass],
        ];
        foreach (var dummy in dummies)
        {
            Expect.AreEqual(typeof(BackCompatHealthTabTests).Assembly, dummy.Sources.Single());
        }
    }

    [Test]
    public static IEnumerator AConversionOfAnUnknownModIsListed()
    {
        using var restorer = PinStateAndReplacements();
        BackCompatConversions.Current.BeginLoading();
        BackCompatConversions.Current.Record(
            RenamedClass,
            new TypeReplacement(typeof(string), typeof(string).Assembly)
        );

        yield return Draw(new HealthWindow());

        ExpectDetails(UnknownMod, Translated(TabKeys + "Total", 1), TabTitle);
    }

    // A function can also choose the type that an object already has.
    [Test]
    public static IEnumerator ObjectsThatKeepTheirTypeAreNotListed()
    {
        using var restorer = PinStateAndReplacements();
        CustomBackCompatibility.RegisterCustomReplacement((_, _, _) => typeof(Thing));
        BackCompatConversions.Current.BeginLoading();
        LookUp("Verse.Thing");
        LookUp("Thing");

        yield return Draw(new HealthWindow());

        Expect.AreEqual(2, BackCompatConversions.Current.GetAll().Count);
        Expect.AreEqual(0, _tabs.Count, "Tabs");
    }

    [Test]
    public static void TheReportListsTheConversions()
    {
        using var restorer = PinStateAndReplacements();
        ConvertObjects();

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        var newType = typeof(NewType).FullName;
        var expected = string.Join(
            "\n  ",
            "### Back-compat conversions in the current save\n\n- ```text",
            Laboratory.Name,
            "Objects converted: 5",
            $"{CustomClass} -> {newType}: 1",
            $"{RemovedClass} -> nothing (dummy): 1",
            $"{RenamedClass} -> {newType}: 2",
            $"{typeof(OldType).FullName} -> {newType}: 1",
            "```\n"
        );
        Expect.IsTrue(report.Contains(expected, StringComparison.Ordinal), report);
    }

    [Test]
    public static void CheckingWhetherAClassIsKnownIsNotCounted()
    {
        using var restorer = PinStateAndReplacements();
        CustomBackCompatibility.RegisterProvidedClassNameReplacement(RenamedClass, typeof(NewType));
        BackCompatConversions.Current.BeginLoading();

        Expect.IsFalse(ScribeMissingUtility.IsOfUnknownClass<object>(Element(RenamedClass)));
        Expect.AreEqual(0, BackCompatConversions.Current.GetAll().Count);

        LookUp(RenamedClass);
        Expect.AreEqual(1, BackCompatConversions.Current.GetAll().Single().Count);
    }

    [Test]
    [ErrorsAllowed("Error in the custom type replacement")]
    public static IEnumerator AReplacementThatThrowsIsShownAndMakesTheModRed()
    {
        using var restorer = PinStateAndReplacements();
        // Capturing a local makes this a new delegate each run, so that it hasn't been logged yet.
        var message = $"Broken replacement {Guid.NewGuid()}";
        CustomBackCompatibility.RegisterCustomReplacement(
            (_, _, _) => throw new InvalidOperationException(message)
        );
        LookUp(RenamedClass);
        LookUp(RemovedClass);

        yield return Draw(new HealthWindow());

        var problem = DiagnosticsRegistry.Current.GetEvents().Single();
        Expect.AreEqual(
            Translated(
                "ilyvion.Laboratory.Diagnostics.BackCompatFailed",
                problem.Subject,
                RenamedClass,
                message
            ),
            problem.DisplayText
        );
        Expect.IsTrue(problem.ReportText.Contains(message, StringComparison.Ordinal));
        ExpectDetails(Laboratory.Name, problem.DisplayText, TabTitle);
        Expect.IsTrue(_labels.Contains(Translated(HealthKeys + "Summary.Broken", 1, 0)), "Red");
    }

    // Loading a real save would change scenes in the middle of the test run. With a map already
    // there, the game's method returns right after the patch has started the counting.
    [Test]
    [ErrorsAllowed(@"Called LoadGame\(\) but there already is a map")]
    public static void LoadingASaveStartsOverAndCountsUntilItIsLoaded()
    {
        using var restorer = PinStateAndReplacements();
        ConvertObjects();
        var countedWhileLoading = 0;
        CountWhileLoading = () =>
        {
            LookUp(RenamedClass);
            countedWhileLoading = BackCompatConversions.Current.GetAll().Sum(c => c.Count);
        };
        using var hook = new ScopedMethodHook(
            AccessTools.Method(typeof(Game), nameof(Game.LoadGame)),
            postfix: new HarmonyMethod(typeof(BackCompatHealthTabTests), nameof(AfterLoadGame))
        );

        LeavingGameCoroutinesTests.WithGame(_ =>
        {
            Current.Game.maps = [null];
            Current.Game.LoadGame();
        });
        LookUp(RenamedClass);

        Expect.AreEqual(1, countedWhileLoading, "While loading");
        Expect.AreEqual(1, BackCompatConversions.Current.GetAll().Sum(c => c.Count), "Afterwards");
    }

    private static Action CountWhileLoading = () => { };

    // Runs before the finalizer that ends the counting.
    private static void AfterLoadGame() => CountWhileLoading();

    [Test]
    public static void LeavingTheGameForgetsTheConversions()
    {
        using var restorer = PinStateAndReplacements();
        ConvertObjects();
        Expect.AreNotEqual(0, BackCompatConversions.Current.GetAll().Count);

        LeavingGameCoroutinesTests.WithGame(_ => MemoryUtility.ClearAllMapsAndWorld());

        Expect.AreEqual(0, BackCompatConversions.Current.GetAll().Count);
    }
}
