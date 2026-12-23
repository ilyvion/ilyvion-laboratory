// ScribeMissingUtilityTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;
using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// Loading saved defs and classes that aren't loaded. The runner fails a test that logs a warning
/// or an error, so each of these also checks that nothing is logged.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class ScribeMissingUtilityTests
{
    private const string Label = "defs";

    private sealed class SavedBase { }

    private sealed class SetHarness : IExposable
    {
        public HashSet<ThingDef> Defs = [];
        public List<List<string>> Missing = [];

        public void ExposeData() =>
            ScribeMissingUtility.LookLoadedDefs(
                ref Defs,
                Label,
                missing => Missing.Add([.. missing])
            );
    }

    private sealed class ListHarness : IExposable
    {
        public List<ThingDef> Defs = [];
        public List<List<string>> Missing = [];

        public void ExposeData() =>
            ScribeMissingUtility.LookLoadedDefs(
                ref Defs,
                Label,
                missing => Missing.Add([.. missing])
            );
    }

    private sealed class NoCallbackHarness : IExposable
    {
        public HashSet<ThingDef> Defs = [];

        public void ExposeData() => ScribeMissingUtility.LookLoadedDefs(ref Defs, Label);
    }

    private sealed class ValuesHarness(bool withCallback = true) : IExposable
    {
        public Dictionary<ThingDef, int> Values = [];
        public List<List<string>> Missing = [];

        public void ExposeData() =>
            ScribeMissingUtility.LookValuesByDef(
                ref Values,
                Label,
                withCallback ? missing => Missing.Add([.. missing]) : null
            );
    }

    private sealed class DefHarness : IExposable
    {
        public ThingDef? Def;
        public List<string> Missing = [];

        public void ExposeData()
        {
            if (ScribeMissingUtility.LookDefOrMissingName(ref Def, "def") is { } missing)
            {
                Missing.Add(missing);
            }
        }
    }

    private sealed class SavedEntry : IExposable
    {
        public int Value;

        public void ExposeData() => Scribe_Values.Look(ref Value, "value");
    }

    private sealed class EntriesHarness(bool withCallback = true) : IExposable
    {
        public List<SavedEntry> Entries = [];
        public List<List<string>> Removed = [];

        public void ExposeData()
        {
            ScribeMissingUtility.RemoveEntriesOfUnknownClass<SavedEntry>(
                "entries",
                withCallback ? removed => Removed.Add([.. removed]) : null
            );
            Scribe_Collections.Look(ref Entries, "entries", LookMode.Deep);
        }
    }

    private static readonly string EntriesWithUnknownClasses =
        "<root><entries>"
        + "<li Class=\"RemovedMod.A\"><value>1</value></li>"
        + "<li><value>2</value></li>"
        + "<li Class=\"RemovedMod.B\"><value>3</value></li>"
        + $"<li Class=\"{typeof(SavedEntry).FullName}\"><value>4</value></li>"
        + "</entries></root>";

    private static string Document(params string[] defNames) =>
        $"<root><{Label}>{string.Concat(defNames.Select(n => $"<li>{n}</li>"))}</{Label}></root>";

    private static XmlElement Element(string name, string? text = null, string? className = null)
    {
        var element = new XmlDocument { XmlResolver = null }.CreateElement(name);
        if (text != null)
        {
            element.InnerText = text;
        }
        if (className != null)
        {
            element.SetAttribute("Class", className);
        }
        return element;
    }

    [Test]
    public static void SetLeavesOutMissingDefsAndReportsThemOnce()
    {
        var loaded = new SetHarness();

        ScribeRoundTrip.Load(Document("Removed_A", "Steel", "Removed_B", "WoodLog"), loaded);

        Expect.IsTrue(loaded.Defs.SetEquals([ThingDefOf.Steel, ThingDefOf.WoodLog]));
        Expect.AreEqual(1, loaded.Missing.Count);
        Expect.AreEqual("Removed_A, Removed_B", string.Join(", ", loaded.Missing[0]));
    }

    [Test]
    public static void ListLeavesOutMissingDefsKeepsTheOrderAndReportsThemOnce()
    {
        var loaded = new ListHarness();

        ScribeRoundTrip.Load(Document("WoodLog", "Removed_A", "Steel", "Removed_B"), loaded);

        Expect.IsTrue(loaded.Defs.SequenceEqual([ThingDefOf.WoodLog, ThingDefOf.Steel]));
        Expect.AreEqual(1, loaded.Missing.Count);
        Expect.AreEqual("Removed_A, Removed_B", string.Join(", ", loaded.Missing[0]));
    }

    [Test]
    public static void SavedNullIsLeftOutWithoutBeingReported()
    {
        var loaded = new SetHarness();

        ScribeRoundTrip.Load(Document("null", "Steel"), loaded);

        Expect.IsTrue(loaded.Defs.SetEquals([ThingDefOf.Steel]));
        Expect.AreEqual(0, loaded.Missing.Count);
    }

    [Test]
    public static void MissingDefsAreLeftOutWithoutACallback()
    {
        var loaded = new NoCallbackHarness();

        ScribeRoundTrip.Load(Document("Removed_A", "Steel"), loaded);

        Expect.IsTrue(loaded.Defs.SetEquals([ThingDefOf.Steel]));
    }

    [Test]
    public static void LoadedDefsRoundTripWithoutAReport()
    {
        var savedSet = new SetHarness { Defs = [ThingDefOf.Steel, ThingDefOf.WoodLog] };
        var loadedSet = new SetHarness();
        var savedList = new ListHarness { Defs = [ThingDefOf.WoodLog, ThingDefOf.Steel] };
        var loadedList = new ListHarness();

        ScribeRoundTrip.Run(savedSet, loadedSet);
        ScribeRoundTrip.Run(savedList, loadedList);

        Expect.IsTrue(loadedSet.Defs.SetEquals(savedSet.Defs));
        Expect.IsTrue(loadedList.Defs.SequenceEqual(savedList.Defs));
        Expect.AreEqual(0, loadedSet.Missing.Count + loadedList.Missing.Count);
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void ValuesOfMissingDefsAreLeftOutAndReportedOnce(bool withCallback)
    {
        var loaded = new ValuesHarness(withCallback);

        ScribeRoundTrip.Load(
            $"<root><{Label}>"
                + "<keys><li>Removed_A</li><li>Steel</li><li>null</li><li>Removed_B</li><li>WoodLog</li></keys>"
                + "<values><li>1</li><li>2</li><li>3</li><li>4</li><li>5</li></values>"
                + $"</{Label}></root>",
            loaded
        );

        Expect.AreEqual(2, loaded.Values.Count);
        Expect.AreEqual(2, loaded.Values[ThingDefOf.Steel]);
        Expect.AreEqual(5, loaded.Values[ThingDefOf.WoodLog]);
        Expect.AreEqual(
            withCallback ? "Removed_A, Removed_B" : "",
            string.Join(" | ", loaded.Missing.Select(m => string.Join(", ", m)))
        );
    }

    [Test]
    public static void ValuesOfLoadedDefsRoundTripWithoutAReport()
    {
        var loaded = new ValuesHarness();

        ScribeRoundTrip.Run(
            new ValuesHarness
            {
                Values = new() { [ThingDefOf.Steel] = 1, [ThingDefOf.WoodLog] = 2 },
            },
            loaded
        );

        Expect.AreEqual(2, loaded.Values.Count);
        Expect.AreEqual(1, loaded.Values[ThingDefOf.Steel]);
        Expect.AreEqual(2, loaded.Values[ThingDefOf.WoodLog]);
        Expect.AreEqual(0, loaded.Missing.Count);
    }

    [TestCase("<def>Removed_A</def>", "Removed_A")]
    [TestCase("<def>null</def>", "")]
    [TestCase("", "")]
    public static void DefThatIsNotLoadedLoadsAsNullAndIsNamedOnce(string xml, string expected)
    {
        var loaded = new DefHarness { Def = ThingDefOf.Steel };

        ScribeRoundTrip.Load($"<root>{xml}</root>", loaded);

        Expect.IsNull(loaded.Def);
        Expect.AreEqual(expected, string.Join(", ", loaded.Missing));
    }

    [Test]
    public static void LoadedDefRoundTripsWithoutAMissingName()
    {
        var loaded = new DefHarness();

        ScribeRoundTrip.Run(new DefHarness { Def = ThingDefOf.Steel }, loaded);

        Expect.AreEqual(ThingDefOf.Steel, loaded.Def);
        Expect.AreEqual(0, loaded.Missing.Count);
    }

    [TestCase("Steel", false)]
    [TestCase("Removed_A", true)]
    [TestCase("null", true)]
    public static void IsMissingDefTellsWhetherTheNamedDefIsLoaded(string defName, bool expected) =>
        Expect.AreEqual(
            expected,
            ScribeMissingUtility.IsMissingDef<ThingDef>(Element("li", defName))
        );

    [Test]
    public static void IsMissingDefLooksOnlyAmongDefsOfTheGivenType() =>
        Expect.IsTrue(ScribeMissingUtility.IsMissingDef<PawnKindDef>(Element("li", "Steel")));

    [TestCase("def", "Steel", false)]
    [TestCase("def", "Removed_A", true)]
    [TestCase("other", "Removed_A", false)]
    public static void HasMissingDefChecksTheNamedChildElement(
        string childName,
        string defName,
        bool expected
    )
    {
        var node = Element("li");
        var child = node.OwnerDocument.CreateElement(childName);
        child.InnerText = defName;
        _ = node.AppendChild(child);

        Expect.AreEqual(expected, ScribeMissingUtility.HasMissingDef<ThingDef>(node));
        Expect.AreEqual(
            defName == "Removed_A",
            ScribeMissingUtility.HasMissingDef<ThingDef>(node, childName)
        );
    }

    private sealed class DefEntriesHarness(string defLabel, bool withCallback) : IExposable
    {
        public List<SavedEntry> Entries = [];
        public List<List<string>> Removed = [];

        public void ExposeData()
        {
            ScribeMissingUtility.RemoveEntriesOfMissingDef<ThingDef>(
                "entries",
                defLabel,
                withCallback ? removed => Removed.Add([.. removed]) : null
            );
            Scribe_Collections.Look(ref Entries, "entries", LookMode.Deep);
        }
    }

    [TestCase("def", true)]
    [TestCase("def", false)]
    [TestCase("thing", true)]
    public static void EntriesOfMissingDefsAreRemovedAndReportedOnce(
        string defLabel,
        bool withCallback
    )
    {
        var loaded = new DefEntriesHarness(defLabel, withCallback);

        ScribeRoundTrip.Load(
            "<root><entries>"
                + $"<li><{defLabel}>Removed_A</{defLabel}><value>1</value></li>"
                + $"<li><{defLabel}>Steel</{defLabel}><value>2</value></li>"
                + $"<li><{defLabel}>null</{defLabel}><value>3</value></li>"
                + "<li><other>Removed_B</other><value>4</value></li>"
                + $"<li><{defLabel}>Removed_C</{defLabel}><value>5</value></li>"
                + "</entries></root>",
            loaded
        );

        Expect.AreEqual("2, 4", string.Join(", ", loaded.Entries.Select(e => e.Value)));
        Expect.AreEqual(
            withCallback ? "Removed_A, null, Removed_C" : "",
            string.Join(" | ", loaded.Removed.Select(r => string.Join(", ", r)))
        );
    }

    [Test]
    public static void EntriesWithoutMissingDefsRoundTripWithoutAReport()
    {
        var loaded = new DefEntriesHarness("def", withCallback: true);

        ScribeRoundTrip.Run(
            new DefEntriesHarness("def", withCallback: true) { Entries = [new() { Value = 7 }] },
            loaded
        );

        Expect.AreEqual(7, loaded.Entries.Single().Value);
        Expect.AreEqual(0, loaded.Removed.Count);
    }

    [TestCase(true)]
    [TestCase(false)]
    public static void EntriesOfUnknownClassesAreRemovedAndReportedOnce(bool withCallback)
    {
        var loaded = new EntriesHarness(withCallback);

        ScribeRoundTrip.Load(EntriesWithUnknownClasses, loaded);

        Expect.AreEqual("2, 4", string.Join(", ", loaded.Entries.Select(e => e.Value)));
        Expect.AreEqual(
            withCallback ? "RemovedMod.A, RemovedMod.B" : "",
            string.Join(" | ", loaded.Removed.Select(r => string.Join(", ", r)))
        );
    }

    [Test]
    public static void EntriesOfLoadedClassesRoundTripWithoutAReport()
    {
        var loaded = new EntriesHarness();

        ScribeRoundTrip.Run(
            new EntriesHarness { Entries = [new() { Value = 1 }, new() { Value = 2 }] },
            loaded
        );

        Expect.AreEqual("1, 2", string.Join(", ", loaded.Entries.Select(e => e.Value)));
        Expect.AreEqual(0, loaded.Removed.Count);
    }

    [Test]
    public static void IsOfUnknownClassIsTrueOnlyForAClassThatIsNotLoaded()
    {
        Expect.IsTrue(
            ScribeMissingUtility.IsOfUnknownClass<SavedBase>(
                Element("li", className: "RemovedMod.RemovedClass")
            )
        );
        Expect.IsFalse(
            ScribeMissingUtility.IsOfUnknownClass<SavedBase>(
                Element("li", className: typeof(SavedBase).FullName)
            )
        );
        Expect.IsFalse(ScribeMissingUtility.IsOfUnknownClass<SavedBase>(Element("li")));
    }
}
