// SettingTypesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

/// <summary>Declared settings that hold colours, defs, lists and dictionaries.</summary>
[TestFixture(TestType.MainMenu)]
internal sealed class SettingTypesTests
{
    private const string MissingDefName = "ilyvion_Laboratory_NoSuchDef";

    private sealed class TestSettings : DeclaredSettings
    {
        public readonly Setting<Color> Tint = new("tint", Color.white);
        public readonly Setting<DefReference<ThingDef>> Material = new("material", "Steel");
        public readonly Setting<DefReference<ThingDef>> Optional = new("optional", default);
        public readonly Setting<IReadOnlyList<string>> Names = new("names", ["a", "b"]);
        public readonly Setting<IReadOnlyList<DefReference<ThingDef>>> Materials = new(
            "materials",
            []
        );
        public readonly Setting<IReadOnlyDictionary<string, int>> Counts = new(
            "counts",
            new Dictionary<string, int> { ["x"] = 1 }
        );
        public readonly Setting<IReadOnlyDictionary<DefReference<ThingDef>, float>> Weights = new(
            "weights",
            new Dictionary<DefReference<ThingDef>, float>()
        );
    }

    private static TestSettings Changed()
    {
        var settings = new TestSettings();
        settings.Tint.Value = new Color(1f, 0.5f, 0.25f, 0.75f);
        settings.Material.Value = ThingDefOf.WoodLog;
        settings.Optional.Value = ThingDefOf.Steel;
        settings.Names.Value = ["c"];
        settings.Materials.Value = [ThingDefOf.Steel, MissingDefName];
        settings.Counts.Value = new Dictionary<string, int> { ["y"] = 2, ["z"] = 3 };
        settings.Weights.Value = new Dictionary<DefReference<ThingDef>, float>
        {
            [ThingDefOf.Steel] = 0.1f,
            [MissingDefName] = 2f,
        };
        return settings;
    }

    private static void ExpectChanged(TestSettings settings)
    {
        Expect.AreEqual(new Color(1f, 0.5f, 0.25f, 0.75f), settings.Tint.Value);
        Expect.AreEqual(ThingDefOf.WoodLog, settings.Material.Value.Def);
        Expect.AreEqual(ThingDefOf.Steel, settings.Optional.Value.Def);
        Expect.AreEqual("c", settings.Names.ToString());
        Expect.AreEqual($"Steel, {MissingDefName}", settings.Materials.ToString());
        Expect.AreEqual("y: 2, z: 3", settings.Counts.ToString());
        Expect.AreEqual(2, settings.Weights.Value.Count);
        Expect.AreEqual(0.1f, settings.Weights.Value[ThingDefOf.Steel]);
        Expect.AreEqual(2f, settings.Weights.Value[MissingDefName]);
    }

    [Test]
    public static void EveryTypeIsSavedAndLoaded()
    {
        var loaded = new TestSettings();

        ScribeRoundTrip.Run(Changed(), loaded);

        ExpectChanged(loaded);
    }

    /// <summary>The same settings, saved by hand with the game's methods.</summary>
    private sealed class HandwrittenSettings : IExposable
    {
        public Color Tint = new(1f, 0.5f, 0.25f, 0.75f);
        public ThingDef? Material = ThingDefOf.WoodLog;
        public ThingDef? Optional = ThingDefOf.Steel;
        public List<string>? Names = ["c"];
        public Dictionary<string, int>? Counts = new() { ["y"] = 2, ["z"] = 3 };
        public List<ThingDef>? Materials = [ThingDefOf.Steel];

        public void ExposeData()
        {
            Scribe_Values.Look(ref Tint, "tint", Color.white);
            Scribe_Defs.Look(ref Material, "material");
            Scribe_Defs.Look(ref Optional, "optional");
            Scribe_Collections.Look(ref Names, "names", LookMode.Value);
            Scribe_Collections.Look(ref Counts, "counts", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref Materials, "materials", LookMode.Def);
        }
    }

    [Test]
    public static void SettingsThatWereSavedByHandAreKept()
    {
        var loaded = new TestSettings();
        ScribeRoundTrip.Run(new HandwrittenSettings(), loaded);

        Expect.AreEqual(new Color(1f, 0.5f, 0.25f, 0.75f), loaded.Tint.Value);
        Expect.AreEqual(ThingDefOf.WoodLog, loaded.Material.Value.Def);
        Expect.AreEqual(ThingDefOf.Steel, loaded.Optional.Value.Def);
        Expect.AreEqual("c", loaded.Names.ToString());
        Expect.AreEqual("y: 2, z: 3", loaded.Counts.ToString());
        Expect.AreEqual("Steel", loaded.Materials.ToString());

        ScribeRoundTrip.Run(new HandwrittenSettings { Material = null, Names = null }, loaded);

        // Scribe_Defs leaves out a null, so it can't be told apart from a setting that isn't saved.
        Expect.AreEqual(ThingDefOf.Steel, loaded.Material.Value.Def, "A null def");
        Expect.AreEqual("a, b", loaded.Names.ToString(), "A null list");
    }

    [Test]
    public static void ValuesEqualToTheDefaultAreNotSaved()
    {
        var settings = new TestSettings();
        settings.Names.Value = ["c"];
        settings.Names.Value = ["a", "b"];

        var xml = ScribeRoundTrip.Save(settings);

        foreach (var name in new[] { "tint", "material", "optional", "names", "counts" })
        {
            Expect.IsFalse(xml.Contains($"<{name}", StringComparison.Ordinal), xml);
        }
    }

    [Test]
    public static void EmptyValuesAreNotMistakenForTheDefault()
    {
        var settings = new TestSettings();
        settings.Material.Value = default;
        settings.Names.Value = [];
        settings.Counts.Value = new Dictionary<string, int>();
        var loaded = new TestSettings();

        ScribeRoundTrip.Run(settings, loaded);

        Expect.IsNull(loaded.Material.Value.DefName);
        Expect.AreEqual(0, loaded.Names.Value.Count);
        Expect.AreEqual(0, loaded.Counts.Value.Count);
    }

    [Test]
    public static void ADefThatIsNotLoadedKeepsItsName()
    {
        // The state of a setting that is loaded before any defs, or whose def's mod isn't active.
        var settings = new TestSettings();
        settings.Material.Validator = material => material.Def!.IsStuff;
        settings.Materials.Validator = materials => materials.All(item => item.Def!.IsStuff);

        ScribeRoundTrip.Load(
            $"<root><material>{MissingDefName}</material>"
                + $"<materials><li>{MissingDefName}</li><li>Steel</li></materials></root>",
            settings
        );

        Expect.IsNull(settings.Material.Value.Def);
        var loadedAgain = new TestSettings();
        ScribeRoundTrip.Run(settings, loadedAgain);
        Expect.AreEqual(MissingDefName, loadedAgain.Material.Value.DefName);
        Expect.AreEqual($"{MissingDefName}, Steel", loadedAgain.Materials.ToString());
    }

    [Test]
    [WarningsAllowed("The saved value WoodLog of the setting 'material' .* isn't valid")]
    public static void ADefThatIsLoadedIsValidated()
    {
        var settings = new TestSettings();
        settings.Material.Validator = material => material.Def == ThingDefOf.Steel;

        settings.Material.Value = ThingDefOf.WoodLog;
        Expect.AreEqual(ThingDefOf.Steel, settings.Material.Value.Def, "Set");

        ScribeRoundTrip.Load("<root><material>WoodLog</material></root>", settings);
        Expect.AreEqual(ThingDefOf.Steel, settings.Material.Value.Def, "Loaded");
    }

    [Test]
    public static void ChangingACollectionThatWasAssignedDoesNotChangeTheSetting()
    {
        var defaultNames = new List<string> { "a" };
        var setting = new Setting<IReadOnlyList<string>>("names", defaultNames);
        defaultNames.Add("b");
        Expect.AreEqual("a", setting.ToString(), "The default");

        var names = new List<string> { "c" };
        setting.Value = names;
        names.Add("d");
        Expect.AreEqual("c", setting.ToString(), "The value");

        var counts = new Dictionary<string, int> { ["x"] = 1 };
        var dictionary = new Setting<IReadOnlyDictionary<string, int>>("counts", counts);
        counts["x"] = 2;
        Expect.AreEqual("x: 1", dictionary.ToString(), "A dictionary");
    }

    [Test]
    public static void TheDefaultCanNotBeChangedThroughTheValueAfterAReset()
    {
        var settings = Changed();
        settings.Reset();

        _ = Expect.Throws<NotSupportedException>(() =>
            ((IList<string>)settings.Names.Value).Add("d")
        );
        _ = Expect.Throws<NotSupportedException>(() =>
            ((IDictionary<string, int>)settings.Counts.Value).Add("d", 1)
        );
        Expect.AreEqual("a, b", settings.Names.ToString());
        Expect.AreEqual("x: 1", settings.Counts.ToString());
    }

    [Test]
    public static void OnlyACollectionWithOtherContentsCountsAsAChange()
    {
        var settings = Changed();
        var changes = new List<string>();
        settings.Names.OnChanged = _ => changes.Add("names");
        settings.Counts.OnChanged = _ => changes.Add("counts");

        settings.Names.Value = ["c"];
        settings.Counts.Value = new Dictionary<string, int> { ["z"] = 3, ["y"] = 2 };
        Expect.IsEmpty(changes);

        settings.Names.Value = [.. settings.Names.Value, "d"];
        settings.Counts.Value = new Dictionary<string, int> { ["z"] = 3, ["y"] = 5 };
        Expect.AreEqual("names,counts", string.Join(",", changes));
    }

    [Test]
    [WarningsAllowed("can't be read, so it is left out", "keys, but 1 values")]
    public static void ItemsThatCanNotBeReadAreLeftOut()
    {
        var settings = new TestSettings();
        var warnings = LogCapture
            .Run(() =>
                ScribeRoundTrip.Load(
                    "<root><counts><keys><li>p</li><li>q</li></keys>"
                        + "<values><li>oops</li><li>5</li></values></counts></root>",
                    settings
                )
            )
            .Count(message => message.Type == LogType.Warning);

        Expect.AreEqual(1, warnings);
        Expect.AreEqual("q: 5", settings.Counts.ToString());

        ScribeRoundTrip.Load(
            "<root><counts><keys><li>p</li><li>q</li></keys>"
                + "<values><li>5</li></values></counts></root>",
            settings
        );
        Expect.AreEqual("x: 1", settings.Counts.ToString(), "Keys and values that don't match");
    }

    private static void ExpectNotSupported(Action create, string expectedInMessage)
    {
        var exception = Expect.Throws<NotSupportedException>(create);
        Expect.IsTrue(
            exception.Message.Contains(expectedInMessage, StringComparison.Ordinal),
            exception.Message
        );
    }

    [Test]
    public static void TypesThatASettingCanNotHoldAreRejected()
    {
        ExpectNotSupported(
            () => _ = new Setting<ThingDef>("def", ThingDefOf.Steel),
            "DefReference<ThingDef>"
        );
        ExpectNotSupported(() => _ = new Setting<List<int>>("list", []), "IReadOnlyList");
        ExpectNotSupported(
            () => _ = new Setting<IReadOnlyList<IReadOnlyList<int>>>("nested", []),
            "itself a collection"
        );
        _ = Expect.Throws<ArgumentException>(() =>
            _ = new Setting<IReadOnlyList<string>>("names", [null!])
        );
        _ = Expect.Throws<ArgumentNullException>(() => new TestSettings().Names.Value = null!);
    }

    private const string OldName = "ilyvion_Laboratory_OldName";
    private const string OlderName = "ilyvion_Laboratory_OlderName";

    private static StateRestorer RenameDefs()
    {
        var restorer = HealthWindowTests.PinState();
        _ = MigrationDefTests.AddDefRenames(
            restorer,
            MigrationDefTests.Rename(OldName, "Steel"),
            MigrationDefTests.Rename(OlderName, "Steel"),
            MigrationDefTests.Rename("ilyvion_Laboratory_ToMissing", MissingDefName)
        );
        return restorer;
    }

    [Test]
    public static void RenamedDefsAreFoundAndSavedUnderTheirNewNames()
    {
        using var restorer = RenameDefs();
        var settings = new TestSettings();

        ScribeRoundTrip.Load(
            $"<root><optional>{OldName}</optional>"
                + $"<materials><li>{OldName}</li><li>WoodLog</li></materials>"
                + $"<weights><keys><li>{OldName}</li></keys>"
                + "<values><li>3</li></values></weights></root>",
            settings
        );

        Expect.AreEqual(ThingDefOf.Steel, settings.Optional.Value.Def);
        Expect.AreEqual("Steel, WoodLog", settings.Materials.ToString());
        Expect.AreEqual(3f, settings.Weights.Value[ThingDefOf.Steel]);
        var xml = ScribeRoundTrip.Save(settings);
        Expect.IsFalse(xml.Contains(OldName, StringComparison.Ordinal), xml);
    }

    [Test]
    public static void TheEntryForTheNewNameOfADefIsKept()
    {
        using var restorer = RenameDefs();
        var settings = new TestSettings();

        ScribeRoundTrip.Load(
            $"<root><weights><keys><li>{OldName}</li><li>Steel</li><li>{OlderName}</li></keys>"
                + "<values><li>1</li><li>2</li><li>3</li></values></weights></root>",
            settings
        );

        Expect.AreEqual("Steel: 2", settings.Weights.ToString());
    }

    [Test]
    public static void ADefThatIsRenamedToOneThatIsNotLoadedKeepsItsName()
    {
        using var restorer = RenameDefs();
        var settings = new TestSettings();

        ScribeRoundTrip.Load(
            "<root><optional>ilyvion_Laboratory_ToMissing</optional></root>",
            settings
        );

        Expect.AreEqual("ilyvion_Laboratory_ToMissing", settings.Optional.Value.DefName);
    }

    private sealed class RenamedDefaultSettings : DeclaredSettings
    {
        public readonly Setting<DefReference<ThingDef>> Material = new("material", OldName)
        {
            NeedsRestart = true,
        };
    }

    [Test]
    public static void ANewNameDoesNotCountAsAChange()
    {
        using var restorer = RenameDefs();
        var settings = new RenamedDefaultSettings();
        var changes = 0;
        settings.Material.OnChanged = _ => changes++;
        ISetting setting = settings.Material;

        ScribeRoundTrip.Load("<root><material>Steel</material></root>", settings);
        Expect.IsTrue(setting.IsDefault, "The default is renamed too");
        Expect.IsFalse(setting.IsWaitingForRestart);

        settings.Material.Value = OlderName;
        settings.Reset();
        Expect.AreEqual(0, changes);

        settings.Material.Value = ThingDefOf.WoodLog;
        Expect.AreEqual(1, changes, "Another def");
    }

    [Test]
    public static void ARenamedDefThatIsAssignedIsValidated()
    {
        using var restorer = RenameDefs();
        var settings = new TestSettings();
        settings.Optional.Validator = material => material.Def != ThingDefOf.Steel;

        settings.Optional.Value = OldName;

        Expect.IsNull(settings.Optional.Value.DefName);
    }

    [Test]
    public static void ReferencesAreEqualIfTheyHaveTheSameName()
    {
        DefReference<ThingDef> byName = "Steel";
        DefReference<ThingDef> byDef = ThingDefOf.Steel;

        Expect.IsTrue(byName == byDef);
        Expect.AreEqual(byName.GetHashCode(), byDef.GetHashCode());
        Expect.IsTrue(byName != default);
        Expect.IsTrue(new DefReference<ThingDef>("") == default, "An empty name");
        Expect.IsNull(default(DefReference<ThingDef>).Def);
    }
}
