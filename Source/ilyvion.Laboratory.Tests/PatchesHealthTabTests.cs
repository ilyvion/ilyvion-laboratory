// PatchesHealthTabTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;
using static ilyvion.Laboratory.Tests.HealthWindowTests;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// What the health window and the report say about each patched method.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class PatchesHealthTabTests
{
    private const string OtherModId = "ilyvion.laboratory.tests.othermod";
    private const string UnknownModId = "ilyvion.laboratory.tests.unknownmod";
    private const string ObsoleteMethod =
        "ilyvion.Laboratory.Tests.PatchesHealthTabTests.ObsoleteTarget(): postfix";

    /// <summary>The descriptions of the methods that the Laboratory itself has patched.</summary>
    internal static List<string> PatchedMethods() =>
        [
            .. new RunningModPatches()
                .PatchedMethodsOf(HealthWindowTests.Laboratory)
                .Select(method => method.Text),
        ];

    /// <summary>
    /// The descriptions of the methods that the Laboratory's active integration has patched.
    /// </summary>
    internal static List<string> MethodsPatchedByTheIntegration()
    {
        var patches = new RunningModPatches();
        return
        [
            .. patches
                .PatchedMethodsOf(
                    patches
                        .IntegrationsOf(HealthWindowTests.Laboratory)
                        .Single(result => result.Integration.Status == ModIntegrationStatus.Active)
                )
                .Select(method => method.Text),
        ];
    }

    [Obsolete("Use another method.")]
    internal static void ObsoleteTarget() { }

    private static void EmptyPostfix() { }

    // Harmony's assembly belongs to a mod of its own, and the game's to none. The patched method
    // isn't called, so what the patch methods do doesn't matter.
    private static string OtherMod =>
        RunningModHealth.ModOf(typeof(FileLog).Assembly)?.Name
        ?? throw new InvalidOperationException("Harmony belongs to no mod");

    /// <summary>
    /// Adds patches of another mod and of an unknown one to a method that the Laboratory patches,
    /// and has the Laboratory patch an obsolete method, after <see cref="ApplyPatches"/>.
    /// </summary>
    private static void ApplyAllPatches(StateRestorer restorer)
    {
        ApplyPatches(restorer);
        restorer.OnDispose(() =>
        {
            RemoveOnlyPatchesOf(OtherModId);
            RemoveOnlyPatchesOf(UnknownModId);
        });
        var target = AccessTools.Method(
            typeof(IlyvionModTests),
            nameof(IlyvionModTests.PatchTarget)
        )!;
        HarmonyMethod otherPatch = new(typeof(FileLog), nameof(FileLog.FlushBuffer));
        _ = new Harmony(OtherModId).Patch(target, prefix: otherPatch, postfix: otherPatch);
        _ = new Harmony(UnknownModId).Patch(
            target,
            postfix: new HarmonyMethod(typeof(GenUI), nameof(GenUI.ResetLabelAlign))
        );
        _ = new Harmony(IlyvionModTests.CustomHarmonyId).Patch(
            AccessTools.Method(typeof(PatchesHealthTabTests), "ObsoleteTarget")!,
            postfix: new HarmonyMethod(typeof(PatchesHealthTabTests), nameof(EmptyPostfix))
        );
    }

    // The integration and the mod itself have both patched the method, so everything about it is
    // shown twice, and expanding it in one place expands it in the other.
    [Test]
    public static IEnumerator OtherModsPatchesOnAMethodAreListedOnceItIsExpanded()
    {
        using var restorer = PinState();
        ApplyAllPatches(restorer);
        var toggle = Translated(HealthKeys + "Patches.OtherMods", 2);
        string[] others =
        [
            $"{OtherMod} [{OtherModId}]: prefix, postfix",
            $"{UnknownMod} [{UnknownModId}]: postfix",
        ];
        var window = new HealthWindow();
        window.Select(all: false, HealthWindowTests.Laboratory);

        yield return Draw(window);

        Expect.AreEqual(2, _labels.Count(label => label == toggle), "Methods of other mods");
        Expect.AreEqual(HealthWindowTests.PatchedMethod, _labels[_labels.IndexOf(toggle) - 1]);
        Expect.IsFalse(_labels.Exists(others.Contains), "Lists the other mods");
        Expect.IsTrue(_icons.All(status => status == HealthStatus.Healthy), "Everything is green");

        // The rows of the list, which come first, are all mods and each mod.
        var toggleButton = RunningModHealth.GetAll().Count + 1;
        yield return Draw(window, clickRow: toggleButton);

        Expect.AreEqual(
            string.Join("\n", others),
            string.Join("\n", _labels.Skip(_labels.IndexOf(toggle) + 1).Take(others.Length))
        );

        yield return Draw(window, clickRow: toggleButton);

        Expect.IsFalse(_labels.Exists(others.Contains), "Still lists the other mods");
    }

    [Test]
    public static IEnumerator APatchedMethodThatIsObsoleteIsMarkedWithoutChangingTheStatus()
    {
        using var restorer = PinState();
        ApplyAllPatches(restorer);
        var obsolete = Translated(HealthKeys + "Patches.Obsolete");
        var window = new HealthWindow();
        window.Select(all: false, HealthWindowTests.Laboratory);

        yield return Draw(window);

        Expect.AreEqual(1, _labels.Count(label => label == obsolete), "Obsolete methods");
        Expect.AreEqual(ObsoleteMethod, _labels[_labels.IndexOf(obsolete) - 1]);
        Expect.IsTrue(_icons.All(status => status == HealthStatus.Healthy), "Everything is green");
    }

#if v1_7_OR_GREATER
    private static bool ReplacingPrefix() => false;

    // The game's own code belongs to no mod, and this getter always returns false on 1.7.
    private static MethodInfo ReplacingPrefixOfAnUnknownMod =>
        AccessTools.PropertyGetter(
            typeof(ResolutionUtility),
            nameof(ResolutionUtility.BorderlessFullscreen)
        )!;

    /// <summary>
    /// Has the Laboratory and an unknown mod replace a method each, after
    /// <see cref="ApplyAllPatches"/>.
    /// </summary>
    private static void ApplyReplacingPrefixes(StateRestorer restorer)
    {
        ApplyAllPatches(restorer);
        _ = new Harmony(IlyvionModTests.CustomHarmonyId).Patch(
            AccessTools.Method(typeof(PatchesHealthTabTests), "ObsoleteTarget")!,
            prefix: new HarmonyMethod(typeof(PatchesHealthTabTests), nameof(ReplacingPrefix))
        );
        _ = new Harmony(UnknownModId).Patch(
            AccessTools.Method(typeof(IlyvionModTests), nameof(IlyvionModTests.PatchTarget))!,
            prefix: new HarmonyMethod(ReplacingPrefixOfAnUnknownMod)
        );
    }

    [Test]
    public static IEnumerator ModsThatAlwaysReplaceAMethodAreNamedWithoutChangingTheStatus()
    {
        using var restorer = PinState();
        ApplyReplacingPrefixes(restorer);
        var own = Translated(
            HealthKeys + "Patches.AlwaysReplaced",
            HealthWindowTests.Laboratory.Name
        );
        var unknown = Translated(
            HealthKeys + "Patches.AlwaysReplaced",
            $"{UnknownMod} [{UnknownModId}]"
        );
        var window = new HealthWindow();
        window.Select(all: false, HealthWindowTests.Laboratory);

        yield return Draw(window);

        Expect.AreEqual(1, _labels.Count(label => label == own), "Replaced by the mod itself");
        Expect.AreEqual(
            Translated(HealthKeys + "Patches.Obsolete"),
            _labels[_labels.IndexOf(own) - 1]
        );
        // The integration and the mod itself have both patched the method.
        Expect.AreEqual(2, _labels.Count(label => label == unknown), "Replaced by another mod");
        Expect.AreEqual(HealthWindowTests.PatchedMethod, _labels[_labels.IndexOf(unknown) - 1]);
        Expect.IsTrue(_icons.All(status => status == HealthStatus.Healthy), "Everything is green");
    }

    // Regression guard: the game capitalized what comes after a colon in the name, and removed what
    // is in angle brackets.
    [Test]
    public static IEnumerator TheNameOfAModThatAlwaysReplacesAMethodIsShownUnchanged()
    {
        const string name = "author: lower-case <b>mod</b>";
        using var restorer = PinState();
        ApplyReplacingPrefixes(restorer);
        var laboratory = HealthWindowTests.Laboratory;
        restorer.Set(() => laboratory.nameInt, v => laboratory.nameInt = v, name);
        var window = new HealthWindow();
        window.Select(all: false, laboratory);

        yield return Draw(window);

        var expected = Translated(HealthKeys + "Patches.AlwaysReplaced", name);
        Expect.IsTrue(_labels.Contains(expected), string.Join("\n", _labels));
    }

    [Test]
    public static void TheReportSaysWhichPrefixesAlwaysReturnFalse()
    {
        using var restorer = PinState();
        ApplyReplacingPrefixes(restorer);

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        string[] expected =
        [
            "\n    Always replaced: a prefix always returns false\n",
            $"Unknown mod [{UnknownModId}] (prefix, postfix; a prefix always returns false)\n",
            // The patches of the other mod, which don't always return false.
            $"{OtherMod} [{OtherModId}] (prefix, postfix); ",
        ];
        foreach (var part in expected)
        {
            Expect.IsTrue(report.Contains(part, StringComparison.Ordinal), report);
        }
    }
#endif

    [Test]
    public static void TheReportListsObsoleteMethodsAndTheOtherModsThatPatchAMethod()
    {
        using var restorer = PinState();
        ApplyAllPatches(restorer);

        var report = RunningHealthReport.Create(RunningModHealth.GetAll());

        var others =
            $"Also patched by: {OtherMod} [{OtherModId}] (prefix, postfix); "
            + $"Unknown mod [{UnknownModId}] (postfix)";
        string[] expected =
        [
            // Below the integration, and below the mod itself.
            $"\n    {HealthWindowTests.PatchedMethod}\n      {others}\n",
            $"\n  {HealthWindowTests.PatchedMethod}\n    {others}\n",
            $"\n  {ObsoleteMethod}\n    Marked as obsolete: Use another method.\n",
        ];
        foreach (var part in expected)
        {
            Expect.IsTrue(report.Contains(part, StringComparison.Ordinal), report);
        }
    }
}
