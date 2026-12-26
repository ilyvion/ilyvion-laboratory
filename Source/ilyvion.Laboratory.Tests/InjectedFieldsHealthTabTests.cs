// InjectedFieldsHealthTabTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class InjectedFieldsHealthTabTests
{
    private const string FieldKeys = HealthKeys + "InjectedFields.";

    private static ModContentPack Laboratory => IlyvionsLaboratoryMod._mod.Content;

    private static Assembly OwnAssembly => typeof(IlyvionsLaboratoryMod).Assembly;

    private static string TabTitle => Translated(HealthKeys + "Tab.InjectedFields");

    /// <summary>Gives the Laboratory two injected fields.</summary>
    private static void PretendFields(bool bindingIsKnown) =>
        RunningInjectedFields.Current = new RunningInjectedFields(
            [new InjectedField(OwnAssembly, "Some.B"), new InjectedField(OwnAssembly, "Some.A")],
            bindingIsKnown
        );

    [TestCase(true, "Bound")]
    [TestCase(false, "Unknown")]
    public static IEnumerator TheFieldsOfTheSelectedModAreListed(bool bindingIsKnown, string key)
    {
        using var restorer = PinState();
        PretendFields(bindingIsKnown);
        var window = new HealthWindow();
        window.Select(all: false, Laboratory);

        yield return Draw(window);

        Expect.AreEqual(TabTitle, string.Join(",", _tabs));
        // The tab's title is drawn after its contents.
        ExpectDetails(Translated(FieldKeys + key, 2), "Some.A", "Some.B", TabTitle);
    }

    // A check mark would claim that the fields work.
    [Test]
    public static IEnumerator FieldsOnlyHaveACheckMarkWhenTheyAreKnownToBeBound()
    {
        using var restorer = PinState();
        PretendFields(bindingIsKnown: false);
        yield return Draw(new HealthWindow());
        var unknown = _icons.Count;

        PretendFields(bindingIsKnown: true);
        yield return Draw(new HealthWindow());

        Expect.AreEqual(unknown + 1, _icons.Count);
    }

    [Test]
    public static IEnumerator OnlyTheCountIsShownWhenAllModsAreSelected()
    {
        using var restorer = PinState();
        PretendFields(bindingIsKnown: false);

        yield return Draw(new HealthWindow());

        ExpectDetails(Laboratory.Name, Translated(FieldKeys + "Unknown", 2), TabTitle);
    }

    [Test]
    public static IEnumerator AFieldThatIsNotBoundIsShownAndMakesTheModRed()
    {
        using var restorer = PinState();
        var problem = new InjectedFieldNotBoundEvent(
            "Some.Field: binding failed.",
            new InvalidOperationException("outer", new ArgumentException("inner")),
            OwnAssembly
        );
        DiagnosticsRegistry.Current.Record(problem);

        yield return Draw(new HealthWindow());

        Expect.AreEqual(
            Translated(
                "ilyvion.Laboratory.Diagnostics.InjectedField.NotBound",
                "Some.Field: binding failed.\nouter\ninner"
            ),
            problem.DisplayText
        );
        ExpectDetails(Laboratory.Name, problem.DisplayText, TabTitle);
        Expect.IsTrue(_labels.Contains(Translated(HealthKeys + "Summary.Broken", 1, 0)), "Red");
    }

    [TestCase(true, "Bound: 2")]
    [TestCase(
        false,
        "Declared: 2. RimWorld binds them itself and logs errors as 'Field injection: ...'"
    )]
    public static void TheReportListsTheFields(bool bindingIsKnown, string summary)
    {
        using var restorer = PinState();
        PretendFields(bindingIsKnown);

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        var expected = string.Join(
            "\n  ",
            "### Injected fields\n\n- ```text",
            Laboratory.Name,
            summary,
            "Some.A",
            "Some.B",
            "```\n"
        );
        Expect.IsTrue(report.Contains(expected, StringComparison.Ordinal), report);
    }

    [Test]
    public static void WhetherFieldsAreBoundIsOnlyKnownWhereTheLibraryBindsThem()
    {
        using var restorer = PinState();

        RunningInjectedFields.Forget();

#if v1_7_OR_GREATER
        Expect.IsFalse(RunningInjectedFields.Current.BindingIsKnown);
#else
        Expect.IsTrue(RunningInjectedFields.Current.BindingIsKnown);
#endif
    }

    [Test]
    public static void TheFieldsAreFoundAgainAfterTheGameHasReloadedTheMods()
    {
        using var restorer = PinState();
        PretendFields(bindingIsKnown: true);
        var before = RunningInjectedFields.Current;

        PretendModsAreReloaded();

        Expect.IsFalse(ReferenceEquals(before, RunningInjectedFields.Current), "Kept the fields");
    }
}
