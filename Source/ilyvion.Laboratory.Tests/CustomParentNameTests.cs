// CustomParentNameTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Xml;
using DevTools.Testing;
using ilyvion.Laboratory.ParentNameHandlers;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

// Runs defs through the game's own inheritance steps, which it has finished and cleared by the
// time the main menu shows.
[TestFixture(TestType.MainMenu)]
internal sealed class CustomParentNameTests
{
    private const string TypeNotFound = "could not be found";
    private const string NotInstantiable = "could not be instantiated";
    private const string NotAHandler = "does not implement the ICustomParentNameHandler interface";
    private const string ReturnedNull = "returned null for ParentName=";
    private const string HandlerThrew = "Error while resolving custom parent name";
    private const string BadFormat = "does not follow the expected custom parent name";
    private const string VanillaParentNotFound = "Could not find parent node named";

    private const string XPathHandler = "::ilyvion.Laboratory.ParentNameHandlers.XPathParent:";

    /// <summary>Returns the first registered node, and records how it was called.</summary>
    private sealed class RecordingHandler : ICustomParentNameHandler
    {
        public static int Created;
        public static List<(XmlNode Node, string Data, List<XmlNode> Registered)> Calls = [];

        public RecordingHandler()
        {
            Created++;
        }

        public XmlNode? GetBestParentFor(
            XmlNode node,
            string parentNameData,
            List<XmlNode> allRegisteredNodes
        )
        {
            Calls.Add((node, parentNameData, [.. allRegisteredNodes]));
            return allRegisteredNodes[0];
        }
    }

    private sealed class NullHandler : ICustomParentNameHandler
    {
        public XmlNode? GetBestParentFor(XmlNode node, string data, List<XmlNode> registered) =>
            null;
    }

    private sealed class ThrowingHandler : ICustomParentNameHandler
    {
        public XmlNode? GetBestParentFor(XmlNode node, string data, List<XmlNode> registered) =>
            throw new InvalidOperationException("expected");
    }

    private sealed class ThrowingConstructorHandler : ICustomParentNameHandler
    {
        public ThrowingConstructorHandler()
        {
            throw new InvalidOperationException("expected");
        }

        public XmlNode? GetBestParentFor(XmlNode node, string data, List<XmlNode> registered) =>
            null;
    }

    private sealed class NoHandler;

    [SetUp]
    public static void SetUp()
    {
        XmlInheritance.Clear();
        XmlInheritance_GetResolvedNodeFor_Patches._customParentNameHandlers.Clear();
        RecordingHandler.Created = 0;
        RecordingHandler.Calls = [];
    }

    [TearDown]
    public static void TearDown()
    {
        XmlInheritance.Clear();
        XmlInheritance_GetResolvedNodeFor_Patches._customParentNameHandlers.Clear();
        RecordingHandler.Calls = [];
    }

    private static string Uses(Type handler, string data = "") => $"::{handler.FullName}:{data}";

    private static string Child(string parentName, string name = "Child") =>
        $"<ThingDef ParentName=\"{parentName}\"><defName>{name}</defName></ThingDef>";

    // The defs in this XML, and what each one is after inheritance.
    private static (List<XmlNode> Defs, List<XmlNode> Resolved) Resolve(string defsXml)
    {
        var defs = XPathParentTests.CreateDefs(defsXml);
        foreach (var def in defs)
        {
            XmlInheritance.TryRegister(def, null);
        }
        XmlInheritance.Resolve();
        return (defs, [.. defs.Select(XmlInheritance.GetResolvedNodeFor)]);
    }

    private static (List<XmlNode> Resolved, List<string> Problems) ResolveWithLog(string defsXml)
    {
        List<XmlNode> resolved = [];
        var problems = LogCapture
            .Run(() => resolved = Resolve(defsXml).Resolved)
            .Where(m => m.Type != LogType.Log)
            .Select(m => m.Message)
            .ToList();
        return (resolved, problems);
    }

    private static void ExpectOneProblem(List<string> problems, params string[] parts)
    {
        Expect.AreEqual(1, problems.Count);
        foreach (var part in parts)
        {
            Expect.IsTrue(
                problems.Any(p => p.Contains(part, StringComparison.Ordinal)),
                $"'{part}' not in: {string.Join("\n", problems)}"
            );
        }
    }

    // What a def that found no parent is left with: only its own content.
    private static void ExpectNothingInherited(XmlNode resolved, string name = "Child") =>
        Expect.AreEqual($"<defName>{name}</defName>", resolved.InnerXml);

    [Test]
    public static void AnOrdinaryParentNameStillFindsTheNamedParent()
    {
        var (_, resolved) = Resolve(
            "<ThingDef Name=\"Base\"><label>base</label></ThingDef>" + Child("Base")
        );

        Expect.AreEqual("base", resolved[1]["label"]?.InnerText);
        Expect.AreEqual("Child", resolved[1]["defName"]?.InnerText);
    }

    // The parent's own parent counts too, wherever the parent is in the load order.
    [Test]
    public static void XPathParentInheritsWhatTheParentItselfInherits()
    {
        var (_, resolved) = Resolve(
            Child($"{XPathHandler}[defName='Middle']")
                + "<ThingDef ParentName=\"Base\"><defName>Middle</defName><label>middle</label></ThingDef>"
                + "<ThingDef Name=\"Base\"><description>base</description></ThingDef>"
        );

        Expect.AreEqual("Child", resolved[0]["defName"]?.InnerText);
        Expect.AreEqual("middle", resolved[0]["label"]?.InnerText);
        Expect.AreEqual("base", resolved[0]["description"]?.InnerText);
    }

    // The game only registers defs with a Name or a ParentName. A parent with neither used to
    // make its children fail with a cyclic inheritance error.
    [Test]
    public static void ADefWithNeitherNameNorParentNameCanBeAParent()
    {
        var parentName = $"{XPathHandler}[defName='Plain']";
        var (defs, resolved) = Resolve(
            "<ThingDef><defName>Plain</defName><label>plain</label></ThingDef>"
                + Child(parentName, "First")
                + Child(parentName, "Second")
        );

        Expect.AreEqual("First", resolved[1]["defName"]?.InnerText);
        Expect.AreEqual("plain", resolved[1]["label"]?.InnerText);
        Expect.AreEqual("Second", resolved[2]["defName"]?.InnerText);
        Expect.AreEqual("plain", resolved[2]["label"]?.InnerText);
        Expect.AreEqual("Plain", defs[0]["defName"]?.InnerText);
    }

    [Test]
    public static void AParentResolvedEarlierKeepsWhatItInherited()
    {
        var defs = XPathParentTests.CreateDefs(
            "<ThingDef Name=\"Base\"><label>base</label></ThingDef>"
                + "<ThingDef ParentName=\"Base\"><defName>Middle</defName></ThingDef>"
                + Child($"{XPathHandler}[defName='Middle']")
        );
        XmlInheritance.TryRegister(defs[0], null);
        XmlInheritance.TryRegister(defs[1], null);
        XmlInheritance.Resolve();

        XmlInheritance.TryRegister(defs[2], null);
        XmlInheritance.Resolve();

        var resolved = XmlInheritance.GetResolvedNodeFor(defs[2]);
        Expect.AreEqual("Child", resolved["defName"]?.InnerText);
        Expect.AreEqual("base", resolved["label"]?.InnerText);
    }

    [Test]
    public static void TheHandlerIsCreatedOnceAndGetsTheNodeDataAndRegisteredNodes()
    {
        var (defs, resolved) = Resolve(
            "<ThingDef Name=\"Base\"><label>base</label></ThingDef>"
                + Child(Uses(typeof(RecordingHandler), "a:b"), "First")
                + Child(Uses(typeof(RecordingHandler)), "Second")
        );

        Expect.AreEqual(1, RecordingHandler.Created);
        Expect.AreEqual(2, RecordingHandler.Calls.Count);
        Expect.ReferencesAreEqual(defs[1], RecordingHandler.Calls[0].Node);
        Expect.AreEqual("a:b", RecordingHandler.Calls[0].Data);
        Expect.IsTrue(RecordingHandler.Calls[0].Registered.SequenceEqual(defs));
        Expect.ReferencesAreEqual(defs[2], RecordingHandler.Calls[1].Node);
        Expect.AreEqual("", RecordingHandler.Calls[1].Data);
        Expect.AreEqual("base", resolved[1]["label"]?.InnerText);
        Expect.AreEqual("base", resolved[2]["label"]?.InnerText);
    }

    [Test]
    public static void ClearingInheritanceForgetsTheRegisteredNodes()
    {
        _ = Resolve("<ThingDef Name=\"Old\"><label>old</label></ThingDef>");
        XmlInheritance.Clear();

        var (defs, _) = Resolve(
            "<ThingDef Name=\"New\"><label>new</label></ThingDef>"
                + Child(Uses(typeof(RecordingHandler)))
        );

        Expect.IsTrue(RecordingHandler.Calls.Single().Registered.SequenceEqual(defs));
    }

    // Every def that used a broken handler type used to repeat the search for it and its error.
    [Test]
    [ErrorsAllowed(TypeNotFound)]
    public static void AMissingHandlerTypeIsLoggedOnce()
    {
        var typeName = $"Missing{Guid.NewGuid():N}";

        var (resolved, problems) = ResolveWithLog(
            Child($"::{typeName}:a", "First") + Child($"::{typeName}:b", "Second")
        );

        ExpectOneProblem(problems, TypeNotFound, typeName);
        ExpectNothingInherited(resolved[0], "First");
        ExpectNothingInherited(resolved[1], "Second");
    }

    [Test]
    [ErrorsAllowed(NotInstantiable)]
    public static void AHandlerWhoseConstructorThrowsIsLoggedOnce()
    {
        var parentName = Uses(typeof(ThrowingConstructorHandler));

        var (resolved, problems) = ResolveWithLog(
            Child(parentName, "First") + Child(parentName, "Second")
        );

        ExpectOneProblem(problems, NotInstantiable, nameof(ThrowingConstructorHandler), "expected");
        ExpectNothingInherited(resolved[0], "First");
        ExpectNothingInherited(resolved[1], "Second");
    }

    [Test]
    [ErrorsAllowed(NotAHandler)]
    public static void ATypeThatIsNotAHandlerIsLoggedOnce()
    {
        var parentName = Uses(typeof(NoHandler));

        var (resolved, problems) = ResolveWithLog(
            Child(parentName, "First") + Child(parentName, "Second")
        );

        ExpectOneProblem(problems, NotAHandler, nameof(NoHandler));
        ExpectNothingInherited(resolved[0], "First");
        ExpectNothingInherited(resolved[1], "Second");
    }

    // Unlike a broken type, these depend on the def, so each one is logged.
    [Test]
    [ErrorsAllowed(ReturnedNull)]
    public static void EveryDefItsHandlerFindsNoParentForIsLogged()
    {
        var parentName = Uses(typeof(NullHandler), "data");

        var (resolved, problems) = ResolveWithLog(
            Child(parentName, "First") + Child(parentName, "Second")
        );

        Expect.AreEqual(2, problems.Count);
        Expect.IsTrue(problems[0].Contains(ReturnedNull, StringComparison.Ordinal));
        Expect.IsTrue(problems[0].Contains("First", StringComparison.Ordinal));
        Expect.IsTrue(problems[1].Contains("Second", StringComparison.Ordinal));
        ExpectNothingInherited(resolved[0], "First");
        ExpectNothingInherited(resolved[1], "Second");
    }

    [Test]
    [ErrorsAllowed(HandlerThrew)]
    public static void AThrowingHandlerOnlyAffectsTheDefThatUsesIt()
    {
        var (resolved, problems) = ResolveWithLog(
            Child(Uses(typeof(ThrowingHandler)))
                + "<ThingDef Name=\"Base\"><label>base</label></ThingDef>"
                + Child("Base", "Other")
        );

        ExpectOneProblem(problems, HandlerThrew, nameof(ThrowingHandler), "expected");
        ExpectNothingInherited(resolved[0]);
        Expect.AreEqual("base", resolved[2]["label"]?.InnerText);
    }

    [Test]
    [WarningsAllowed(BadFormat)]
    [ErrorsAllowed(VanillaParentNotFound)]
    public static void AParentNameWithoutDataSeparatorIsLeftToTheGame()
    {
        var (resolved, problems) = ResolveWithLog(Child("::NoSeparator"));

        Expect.AreEqual(2, problems.Count);
        Expect.IsTrue(problems[0].Contains(BadFormat, StringComparison.Ordinal), problems[0]);
        Expect.IsTrue(
            problems[1]
                .Contains($"{VanillaParentNotFound} \"::NoSeparator\"", StringComparison.Ordinal),
            problems[1]
        );
        ExpectNothingInherited(resolved[0]);
    }

    [Test]
    [WarningsAllowed(BadFormat)]
    public static void ANameThatStartsWithTwoColonsCanStillBeAnOrdinaryParent()
    {
        var (_, resolved) = Resolve(
            "<ThingDef Name=\"::Base\"><label>base</label></ThingDef>" + Child("::Base")
        );

        Expect.AreEqual("base", resolved[1]["label"]?.InnerText);
    }
}
