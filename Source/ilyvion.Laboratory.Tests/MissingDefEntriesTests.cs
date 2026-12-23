// MissingDefEntriesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// Keeping the entries of defs that aren't loaded and saving them again. The runner fails a test
/// that logs a warning or an error, so each of these also checks that nothing is logged.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class MissingDefEntriesTests
{
    private const string Label = "defs";
    private const string Removed = "Removed_A";

    private sealed class SetHarness : IExposable
    {
        public HashSet<ThingDef> Defs = [];
        public readonly MissingDefEntries Entries = new();
        public readonly List<string> Reports = [];

        public void ExposeData() =>
            Entries.Look(ref Defs, Label, missing => Reports.Add(string.Join(", ", missing)));
    }

    private sealed class ValuesHarness : IExposable
    {
        public Dictionary<ThingDef, int> Values = [];
        public readonly MissingDefEntries Entries = new();
        public readonly List<string> Reports = [];

        public void ExposeData() =>
            Entries.Look(
                ref Values,
                Label,
                LookMode.Value,
                missing => Reports.Add(string.Join(", ", missing))
            );
    }

    private class SavedValue : IExposable
    {
        public int Number;
        public List<int> Numbers = [];

        public virtual void ExposeData()
        {
            Scribe_Values.Look(ref Number, "number");
            Scribe_Collections.Look(ref Numbers, "numbers", LookMode.Value);
        }
    }

    private sealed class DerivedSavedValue : SavedValue { }

    private sealed class DeepHarness : IExposable
    {
        public Dictionary<ThingDef, SavedValue> Values = [];
        public readonly MissingDefEntries Entries = new();

        public void ExposeData() => Entries.Look(ref Values, Label, LookMode.Deep);
    }

    private static string Rename(string xml, string from, string to)
    {
        Expect.IsTrue(xml.Contains($">{from}<", StringComparison.Ordinal), $"{from} was not saved");
        return xml.Replace($">{from}<", $">{to}<", StringComparison.Ordinal);
    }

    /// <summary>
    /// Saves <paramref name="saved"/>, loads it with Steel missing, saves and loads it again
    /// <paramref name="extraSaves"/> times, and saves the result.
    /// </summary>
    private static (T Loaded, string Xml) WithoutSteel<T>(T saved, int extraSaves = 1)
        where T : IExposable, new()
    {
        var xml = Rename(ScribeRoundTrip.Save(saved), "Steel", Removed);
        for (var i = 0; ; i++)
        {
            var loaded = new T();
            ScribeRoundTrip.Load(xml, loaded);
            xml = ScribeRoundTrip.Save(loaded);
            if (i == extraSaves)
            {
                return (loaded, xml);
            }
        }
    }

    private static T WithSteelBack<T>(string xml)
        where T : IExposable, new()
    {
        var loaded = new T();
        ScribeRoundTrip.Load(Rename(xml, Removed, "Steel"), loaded);
        return loaded;
    }

    [Test]
    public static void SetKeepsMissingDefsUntilTheyAreBack()
    {
        var saved = new SetHarness { Defs = [ThingDefOf.Steel, ThingDefOf.WoodLog] };

        var (without, xml) = WithoutSteel(saved);

        Expect.IsTrue(without.Defs.SetEquals([ThingDefOf.WoodLog]));
        Expect.AreEqual(Removed, string.Join(", ", without.Entries.DefNames));
        Expect.AreEqual(Removed, string.Join(" | ", without.Reports));

        var back = WithSteelBack<SetHarness>(xml);

        Expect.IsTrue(back.Defs.SetEquals(saved.Defs));
        Expect.IsFalse(back.Entries.DefNames.Any());
        Expect.AreEqual(0, back.Reports.Count);
    }

    [Test]
    public static void ValuesOfMissingDefsAreKeptUntilTheyAreBack()
    {
        var saved = new ValuesHarness
        {
            Values = new()
            {
                [ThingDefOf.Steel] = 7,
                [ThingDefOf.WoodLog] = 0,
                [ThingDefOf.Gold] = 3,
            },
        };

        var (without, xml) = WithoutSteel(saved);

        Expect.AreEqual(2, without.Values.Count);
        Expect.AreEqual(0, without.Values[ThingDefOf.WoodLog]);
        Expect.AreEqual(3, without.Values[ThingDefOf.Gold]);
        Expect.AreEqual(Removed, string.Join(" | ", without.Reports));

        var back = WithSteelBack<ValuesHarness>(xml);

        Expect.AreEqual(3, back.Values.Count);
        Expect.AreEqual(7, back.Values[ThingDefOf.Steel]);
        Expect.AreEqual(0, back.Values[ThingDefOf.WoodLog]);
        Expect.AreEqual(3, back.Values[ThingDefOf.Gold]);
    }

    [Test]
    public static void DeepValuesOfMissingDefsAreKeptWithTheirClassUntilTheyAreBack()
    {
        var saved = new DeepHarness
        {
            Values = new()
            {
                [ThingDefOf.Steel] = new DerivedSavedValue { Number = 7, Numbers = [1, 2, 3] },
                [ThingDefOf.WoodLog] = new DerivedSavedValue { Number = 4 },
                [ThingDefOf.Gold] = new SavedValue { Number = 5 },
            },
        };

        var (without, xml) = WithoutSteel(saved);

        Expect.AreEqual(2, without.Values.Count);
        Expect.IsTrue(without.Values[ThingDefOf.WoodLog] is DerivedSavedValue { Number: 4 });
        Expect.AreEqual(5, without.Values[ThingDefOf.Gold].Number);

        var back = WithSteelBack<DeepHarness>(xml);

        Expect.AreEqual(3, back.Values.Count);
        var steel = back.Values[ThingDefOf.Steel];
        Expect.IsTrue(steel is DerivedSavedValue { Number: 7 });
        Expect.AreEqual("1, 2, 3", string.Join(", ", steel.Numbers));
        Expect.IsTrue(back.Values[ThingDefOf.WoodLog] is DerivedSavedValue { Number: 4 });
    }

    [Test]
    public static void CollectionWithOnlyMissingDefsLoadsEmptyAndKeepsThem()
    {
        var (set, setXml) = WithoutSteel(new SetHarness { Defs = [ThingDefOf.Steel] });
        var (values, valuesXml) = WithoutSteel(
            new ValuesHarness { Values = new() { [ThingDefOf.Steel] = 7 } }
        );

        Expect.AreEqual(0, set.Defs.Count);
        Expect.AreEqual(0, values.Values.Count);
        Expect.IsTrue(WithSteelBack<SetHarness>(setXml).Defs.SetEquals([ThingDefOf.Steel]));
        Expect.AreEqual(7, WithSteelBack<ValuesHarness>(valuesXml).Values[ThingDefOf.Steel]);
    }

    [Test]
    public static void SavedXmlIsTheSameAsWithEveryDefLoaded()
    {
        var saved = new DeepHarness
        {
            Values = new()
            {
                [ThingDefOf.WoodLog] = new SavedValue { Number = 4 },
                [ThingDefOf.Steel] = new DerivedSavedValue { Number = 7, Numbers = [1, 2] },
            },
        };

        var (_, xml) = WithoutSteel(saved);

        Expect.AreEqual(ScribeRoundTrip.Save(saved), Rename(xml, Removed, "Steel"));
    }

    [Test]
    public static void SavedNullIsDroppedWithoutBeingReported()
    {
        var set = new SetHarness();
        var values = new ValuesHarness();

        ScribeRoundTrip.Load($"<root><{Label}><li>null</li><li>Steel</li></{Label}></root>", set);
        ScribeRoundTrip.Load(
            $"<root><{Label}><keys><li>null</li><li>Steel</li></keys>"
                + $"<values><li>1</li><li>2</li></values></{Label}></root>",
            values
        );

        Expect.IsTrue(set.Defs.SetEquals([ThingDefOf.Steel]));
        Expect.AreEqual(1, values.Values.Count);
        Expect.AreEqual(2, values.Values[ThingDefOf.Steel]);
        Expect.IsFalse(set.Entries.DefNames.Concat(values.Entries.DefNames).Any());
        Expect.AreEqual(0, set.Reports.Count + values.Reports.Count);
    }

    [Test]
    public static void LoadingAgainReplacesTheEntries()
    {
        var harness = new SetHarness();

        ScribeRoundTrip.Load($"<root><{Label}><li>{Removed}</li></{Label}></root>", harness);
        ScribeRoundTrip.Load($"<root><{Label}><li>Removed_B</li></{Label}></root>", harness);

        Expect.AreEqual("Removed_B", string.Join(", ", harness.Entries.DefNames));
    }

    [Test]
    public static void CopiedEntriesAreSavedWithTheirNewCollection()
    {
        var (without, _) = WithoutSteel(
            new ValuesHarness { Values = new() { [ThingDefOf.Steel] = 7 } }
        );
        var copy = new ValuesHarness { Values = new() { [ThingDefOf.Gold] = 3 } };

        copy.Entries.CopyFrom(without.Entries);
        copy.Entries.CopyFrom(copy.Entries);

        var back = WithSteelBack<ValuesHarness>(ScribeRoundTrip.Save(copy));
        Expect.AreEqual(2, back.Values.Count);
        Expect.AreEqual(7, back.Values[ThingDefOf.Steel]);
        Expect.AreEqual(3, back.Values[ThingDefOf.Gold]);
    }

    [Test]
    public static void OtherWaysToSaveValuesAreRefused()
    {
        var entries = new MissingDefEntries();
        Dictionary<ThingDef, ThingDef> values = [];
        Exception? thrown = null;

        try
        {
            entries.Look(ref values, Label, LookMode.Def);
        }
        catch (ArgumentOutOfRangeException e)
        {
            thrown = e;
        }

        Expect.IsNotNull(thrown);
    }
}
