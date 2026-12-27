// MigrationDefTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;
using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// Loading saves with the old names of renamed defs and classes. The runner fails a test that logs a
/// warning or an error, so each of these also checks that nothing is logged.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class MigrationDefTests
{
    private const string OldName = "ilyvion_Laboratory_OldName";
    private const string OlderName = "ilyvion_Laboratory_OlderName";
    private const string Missing = "ilyvion_Laboratory_Missing";
    private const string OldClass = "SomeMod.OldClass";
    private const string TabKeys = HealthKeys + "BackCompat.";

    private static ModContentPack LaboratoryMod => IlyvionsLaboratoryMod._mod.Content;

    private class Item : IExposable
    {
        public int Value;

        public void ExposeData() => Scribe_Values.Look(ref Value, "value");
    }

    private sealed class NewItem : Item;

    private sealed class NewerItem : Item;

    private sealed class DefHarness : IExposable
    {
        public ThingDef? Def;

        public void ExposeData() => Scribe_Defs.Look(ref Def, "def");
    }

    private sealed class ItemHarness : IExposable
    {
        public Item? Item;

        public void ExposeData() => Scribe_Deep.Look(ref Item, "item");
    }

    internal static DefRename Rename(
        string original,
        string replacement,
        bool removeIfMissing = false,
        Type? defType = null
    ) =>
        new()
        {
            defType = defType ?? typeof(ThingDef),
            original = original,
            replacement = replacement,
            removeIfMissing = removeIfMissing,
        };

    private static MigrationDef Add(StateRestorer restorer, MigrationDef def)
    {
        def.defName = $"ilyvion_Laboratory_Test{DefDatabase<MigrationDef>.DefCount}";
        def.modContentPack = LaboratoryMod;
        DefDatabase<MigrationDef>.Add(def);
        restorer.OnDispose(() =>
        {
            DefDatabase<MigrationDef>.Remove(def);
            MigrationTable.Invalidate();
        });
        def.ResolveReferences();
        return def;
    }

    internal static MigrationDef AddDefRenames(
        StateRestorer restorer,
        params DefRename[] renames
    ) => Add(restorer, new MigrationDef { defRenames = [.. renames] });

    /// <summary>Has the game treat the loaded save as one with another mod list, or not.</summary>
    private static void SetModListChanged(StateRestorer restorer, bool changed)
    {
        restorer.Set(
            () => ScribeMetaHeaderUtility.modListChanged,
            v => ScribeMetaHeaderUtility.modListChanged = v,
            changed
        );
        restorer.Set(
            () => ScribeMetaHeaderUtility.loadedGameVersionMajor,
            v => ScribeMetaHeaderUtility.loadedGameVersionMajor = v,
            VersionControl.CurrentMajor
        );
        restorer.Set(
            () => ScribeMetaHeaderUtility.loadedGameVersionMinor,
            v => ScribeMetaHeaderUtility.loadedGameVersionMinor = v,
            VersionControl.CurrentMinor
        );
        restorer.Set(
            () => ScribeMetaHeaderUtility.loadedGameVersionBuild,
            v => ScribeMetaHeaderUtility.loadedGameVersionBuild = v,
            VersionControl.CurrentBuild
        );
    }

    private static ThingDef? LoadDef(string name)
    {
        var harness = new DefHarness();
        ScribeRoundTrip.Load($"<root><def>{name}</def></root>", harness);
        return harness.Def;
    }

    private static Item? LoadItem(string className)
    {
        var harness = new ItemHarness();
        ScribeRoundTrip.Load(
            $"<root><item Class=\"{className}\"><value>3</value></item></root>",
            harness
        );
        return harness.Item;
    }

    private sealed class EnvironmentHarness : IExposable
    {
        public bool IsIdentical;

        public void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                IsIdentical = BackCompatibility.CheckSaveIdenticalToCurrentEnvironment();
            }
        }
    }

    // The game doesn't ask any of its converters for a save with an unchanged mod list, such as one
    // from before a mod was updated.
    [TestCase(false)]
    [TestCase(true)]
    public static void ARenamedDefIsLoadedWhetherOrNotTheModListHasChanged(bool modListChanged)
    {
        using var restorer = PinState();
        SetModListChanged(restorer, modListChanged);
        _ = AddDefRenames(restorer, Rename(OldName, "Steel"));

        var environment = new EnvironmentHarness();
        ScribeRoundTrip.Load("<root></root>", environment);
        Expect.AreEqual(!modListChanged, environment.IsIdentical, "The game skips its converters");

        Expect.AreEqual(ThingDefOf.Steel, LoadDef(OldName));
        // Another def is loaded as usual.
        Expect.AreEqual(ThingDefOf.WoodLog, LoadDef("WoodLog"));
    }

    [Test]
    public static void ADefThatStillExistsIsNotReplaced()
    {
        using var restorer = PinState();
        _ = AddDefRenames(restorer, Rename("WoodLog", "Steel"));

        Expect.AreEqual(ThingDefOf.WoodLog, LoadDef("WoodLog"));
    }

    [Test]
    public static void ADefRenamedMoreThanOnceIsLoaded()
    {
        using var restorer = PinState();
        _ = AddDefRenames(restorer, Rename(OlderName, OldName));
        _ = AddDefRenames(restorer, Rename(OldName, "Steel"));

        Expect.AreEqual(ThingDefOf.Steel, LoadDef(OlderName));
    }

    [Test]
    [ErrorsAllowed("Could not load reference to Verse.ThingDef named")]
    public static void ARenameOnlyAppliesToItsTypeOfDef()
    {
        using var restorer = PinState();
        _ = AddDefRenames(restorer, Rename(OldName, "Steel", defType: typeof(HediffDef)));

        Expect.IsNull(LoadDef(OldName));
    }

    [Test]
    public static void AMissingReplacementIsRemovedWithoutAnErrorIfAskedTo()
    {
        using var restorer = PinState();
        _ = AddDefRenames(restorer, Rename(OldName, Missing, removeIfMissing: true));

        Expect.IsNull(LoadDef(OldName));
    }

    [Test]
    [ErrorsAllowed("Could not load reference to Verse.ThingDef named")]
    public static void AMissingReplacementIsAnErrorByDefault()
    {
        using var restorer = PinState();
        _ = AddDefRenames(restorer, Rename(OldName, Missing));

        var errors = LogCapture.Run(() => Expect.IsNull(LoadDef(OldName)));

        Expect.AreEqual(1, errors.Count(m => m.Type == LogType.Error));
    }

    [Test]
    public static void TheHighestPriorityWinsAndThenTheLastDef()
    {
        using var restorer = PinState();
        _ = Add(
            restorer,
            new MigrationDef { priority = 1, defRenames = [Rename(OldName, "Steel")] }
        );
        _ = AddDefRenames(restorer, Rename(OldName, "WoodLog"), Rename(OlderName, "WoodLog"));
        _ = AddDefRenames(restorer, Rename(OlderName, "Steel"));

        Expect.AreEqual(ThingDefOf.Steel, LoadDef(OldName));
        Expect.AreEqual(ThingDefOf.Steel, LoadDef(OlderName));
    }

    [Test]
    public static void ARenamedClassIsLoadedWithItsData()
    {
        using var restorer = PinState();
        SetModListChanged(restorer, false);
        _ = Add(
            restorer,
            new MigrationDef
            {
                classRenames =
                [
                    new ClassRename { original = OldClass, replacement = typeof(NewItem) },
                ],
            }
        );

        var item = LoadItem(OldClass);

        Expect.IsTrue(item is NewItem, $"Loaded {item}");
        Expect.AreEqual(3, item!.Value);
    }

    [Test]
    public static void AClassRenameForTheBaseTypeWinsAndOnlyAppliesToIt()
    {
        using var restorer = PinState();
        _ = Add(
            restorer,
            new MigrationDef
            {
                classRenames =
                [
                    new ClassRename
                    {
                        original = OldClass,
                        replacement = typeof(NewerItem),
                        baseType = typeof(Item),
                    },
                    new ClassRename { original = OldClass, replacement = typeof(NewItem) },
                ],
            }
        );

        Expect.IsTrue(LoadItem(OldClass) is NewerItem);
        Expect.AreEqual(
            typeof(NewItem),
            BackCompatibility.GetBackCompatibleType(
                typeof(IExposable),
                OldClass,
                new XmlDocument().CreateElement("item")
            )
        );
    }

    [Test]
    public static void ADefIsReadFromXml()
    {
        const string xml = $"""
            <ilyvion.Laboratory.MigrationDef>
                <defName>ilyvion_Laboratory_Test</defName>
                <priority>2</priority>
                <defRenames>
                    <li>
                        <defType>ThingDef</defType>
                        <original>{OldName}</original>
                        <replacement>Steel</replacement>
                        <removeIfMissing>true</removeIfMissing>
                    </li>
                </defRenames>
                <classRenames>
                    <li>
                        <original>{OldClass}</original>
                        <replacement>ilyvion.Laboratory.MigrationDef</replacement>
                        <baseType>Def</baseType>
                    </li>
                </classRenames>
            </ilyvion.Laboratory.MigrationDef>
            """;
        using var text = new StringReader(xml);
        using var reader = XmlReader.Create(
            text,
            new XmlReaderSettings { IgnoreWhitespace = true }
        );
        var document = new XmlDocument { XmlResolver = null };
        document.Load(reader);

        var def = DirectXmlToObject.ObjectFromXml<MigrationDef>(document.DocumentElement, false);

        Expect.AreEqual(2, def.priority);
        var defRename = def.defRenames.Single();
        Expect.AreEqual(typeof(ThingDef), defRename.defType);
        Expect.AreEqual(OldName, defRename.original);
        Expect.AreEqual("Steel", defRename.replacement);
        Expect.IsTrue(defRename.removeIfMissing);
        var classRename = def.classRenames.Single();
        Expect.AreEqual(OldClass, classRename.original);
        Expect.AreEqual(typeof(MigrationDef), classRename.replacement);
        Expect.AreEqual(typeof(Def), classRename.baseType);
        Expect.AreEqual("", string.Join("\n", def.ConfigErrors()));
    }

    private static void ExpectErrors(MigrationDef def, params string[] expected)
    {
        var errors = def.ConfigErrors().ToList();
        Expect.AreEqual(expected.Length, errors.Count, string.Join("\n", errors));
        for (var i = 0; i < expected.Length; i++)
        {
            Expect.IsTrue(errors[i].Contains(expected[i], StringComparison.Ordinal), errors[i]);
        }
    }

    private static MigrationDef Def(params DefRename[] renames) =>
        new() { defName = "Test", defRenames = [.. renames] };

    private static MigrationDef Class(ClassRename rename) =>
        new() { defName = "Test", classRenames = [rename] };

    [Test]
    public static void MistakesAreConfigErrors()
    {
        ExpectErrors(Def(), "are both empty");
        ExpectErrors(Def(Rename("Old name", "Steel")), "original that is not a valid defName");
        ExpectErrors(Def(Rename(OldName, "")), "has no replacement");
        ExpectErrors(Def(Rename("Steel", "Steel")), "doesn't change the name");
        ExpectErrors(Def(Rename(OldName, "Steel", defType: typeof(Thing))), "is not a def");
        ExpectErrors(
            Def(Rename(OldName, "Steel"), Rename(OldName, "WoodLog")),
            "is renamed more than once"
        );
        ExpectErrors(
            Def(new DefRename { original = OldName, replacement = "Steel" }),
            "has no defType"
        );
        ExpectErrors(Class(new ClassRename { original = OldClass }), "no replacement that exists");
        ExpectErrors(Class(new ClassRename { replacement = typeof(NewItem) }), "has no original");
        ExpectErrors(
            Class(
                new ClassRename
                {
                    original = OldClass,
                    replacement = typeof(NewItem),
                    baseType = typeof(Def),
                }
            ),
            "can't be loaded as its baseType"
        );
    }

    [Test]
    public static void ARenameInTwoDefsIsAConfigErrorUnlessTheirPrioritiesDiffer()
    {
        using var restorer = PinState();
        var first = AddDefRenames(restorer, Rename(OldName, "Steel"));
        var second = AddDefRenames(restorer, Rename(OldName, "WoodLog"));

        ExpectErrors(first, $"is also renamed by {second.defName}");

        second.priority = 1;
        ExpectErrors(first);
    }

    [Test]
    public static IEnumerator TheHealthWindowAndReportListWhatWasConverted()
    {
        using var restorer = PinState();
        _ = Add(
            restorer,
            new MigrationDef
            {
                defRenames =
                [
                    Rename(OldName, "Steel"),
                    Rename(OlderName, Missing, removeIfMissing: true),
                ],
                classRenames =
                [
                    new ClassRename { original = OldClass, replacement = typeof(NewItem) },
                ],
            }
        );
        BackCompatConversions.Current.BeginLoading();
        _ = LoadDef(OldName);
        _ = LoadDef(OldName);
        _ = LoadDef(OlderName);
        _ = LoadItem(OldClass);
        // Only looks the def up.
        var node = new XmlDocument().CreateElement("def");
        node.InnerText = OldName;
        Expect.IsFalse(ScribeMissingUtility.IsMissingDef<ThingDef>(node));
        BackCompatConversions.Current.EndLoading();
        var window = new HealthWindow();
        window.Select(all: false, LaboratoryMod);

        yield return Draw(window);

        ExpectDetails(
            Translated(TabKeys + "Total", 1),
            Translated(TabKeys + "Replaced", OldClass, typeof(NewItem).FullName, 1),
            Translated(TabKeys + "DefTotal", 3),
            Translated(TabKeys + "DefReplaced", OldName, "ThingDef", "Steel", 2),
            Translated(TabKeys + "DefDropped", OlderName, "ThingDef", 1),
            Translated(HealthKeys + "Tab.BackCompat")
        );
        var report = RunningHealthReport.Create(RunningModHealth.GetAll());
        foreach (
            var line in new[]
            {
                $"{OldClass} -> {typeof(NewItem).FullName}: 1",
                "Def references converted: 3",
                $"ThingDef {OldName} -> Steel: 2",
                $"ThingDef {OlderName} -> nothing (removed): 1",
            }
        )
        {
            Expect.IsTrue(report.Contains(line, StringComparison.Ordinal), report);
        }
    }
}
