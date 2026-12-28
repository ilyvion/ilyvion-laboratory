// FakePatchProblems.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
#if !v1_3 && !v1_4
using LudeonTK;
#endif

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Made-up patch problems, for checking how the <see cref="HealthWindow"/> and the settings page
/// show them. They are shown in place of the ones in the <see cref="DiagnosticsRegistry"/>, which
/// stay recorded.
/// </summary>
internal static class FakePatchProblems
{
    private const int ManyProblemsPerMod = 8;

    /// <summary>
    /// What is shown, or <see langword="null"/> for the real problems.
    /// </summary>
    internal static List<DiagnosticEvent>? Shown { get; set; }

    /// <summary>
    /// The lists that can be shown, by the label they have in the debug menu.
    /// </summary>
    internal static IReadOnlyList<(
        string Label,
        Func<List<DiagnosticEvent>?> Create
    )> Scenarios { get; } =
    [
        ("Real problems (stop faking)", () => null),
        ("No problems", () => []),
        ("One problem", () => [Fallback("Fake.Single", OwnAssembly)]),
        ("Every kind, one mod", () => EveryKind(OwnAssembly)),
        ("Every kind, unknown mod", () => EveryKind()),
        (
            "Every kind, several mods and unknown mod",
            () =>
                [
                    .. EveryKind(),
                    .. ModAssemblies().Take(3).SelectMany(assembly => EveryKind(assembly)),
                ]
        ),
        ("Long texts", () => LongTexts(OwnAssembly)),
        ("Many problems, every mod with code and unknown mod", ManyProblems),
    ];

    /// <summary>
    /// Lets the player pick one of the <see cref="Scenarios"/>, then opens the
    /// <see cref="HealthWindow"/>.
    /// </summary>
    internal static void OpenMenu() =>
        Find.WindowStack.Add(
            new Dialog_DebugOptionListLister(
                Scenarios.Select(scenario => new DebugMenuOption(
                    scenario.Label,
                    DebugMenuOptionMode.Action,
                    () =>
                    {
                        Shown = scenario.Create();
                        HealthWindow.Open();
                    }
                ))
            )
        );

    private static Assembly OwnAssembly => typeof(FakePatchProblems).Assembly;

    // One assembly for each running mod that has any.
    private static IEnumerable<Assembly> ModAssemblies() =>
        LoadedModManager
            .RunningMods.Select(mod => mod.assemblies.loadedAssemblies.FirstOrDefault())
            .OfType<Assembly>()
            .Distinct();

    private static TranspilerFallbackEvent Fallback(string method, params Assembly[] sources) =>
        new($"patch {method}", "call to Fake.Helper not found.", null, sources);

    private static List<DiagnosticEvent> EveryKind(params Assembly[] sources) =>
        [
            Fallback("Fake.Fallback", sources),
            new TranspilerFallbackEvent(
                "reverse patch Fake.ReversePatch",
                "instantiation of FakeStream not found.",
                "FakeFeature",
                sources
            ),
            new SkippedPatchEvent("patch Fake.NoMethod", [], sources),
            new SkippedPatchEvent("patch Fake.SeveralMethods", GameMethods(2), sources),
            // This one always belongs to the mod with the patches, so it is left out of the
            // unknown mod's.
            .. sources.Select(assembly => new PatchAllFailedEvent(
                new PatchSet(assembly, "fake.id"),
                FakeException()
            )),
            new IntegrationFailedEvent("fake.broken", "Fake broken mod", FakeException(), sources),
            new IntegrationNotBoundEvent(
                "fake.changed",
                "Fake changed mod",
                new MissingMethodException(
                    "Fake changed mod: Fake.Trader has no method named PriceOf"
                ),
                sources
            ),
            new IntegrationTooOldEvent("fake.old", "Fake old mod", "2.0.0", "1.9.3", sources),
            new FailedXmlPatchEvent(
                "Verse.PatchOperationReplace(/Defs/ThingDef[defName=\"Fake\"]/label)",
                "/Fake/Patches/Fake.xml",
                sources
            ),
        ];

    private static InvalidOperationException FakeException() =>
        new(
            "Patching exception in method Fake.Broken",
            new MissingMethodException("Fake.Helper not found")
        );

    private static List<DiagnosticEvent> LongTexts(params Assembly[] sources)
    {
        var words = string.Join(" ", Enumerable.Repeat("a long description", 25));
        // Without spaces, there is nowhere to wrap the line between words.
        var name = string.Concat(Enumerable.Repeat("VeryLongName", 15));
        return
        [
            new TranspilerFallbackEvent($"patch Fake.{name}", $"{words} not found.", null, sources),
            new TranspilerFallbackEvent(
                $"reverse patch {words}",
                "first line\nsecond line\nthird line",
                name,
                sources
            ),
            new SkippedPatchEvent($"patch {words}", [], sources),
            new SkippedPatchEvent("patch Fake.ManyMethods", GameMethods(30), sources),
        ];
    }

    private static List<DiagnosticEvent> ManyProblems() =>
        [
            .. ModAssemblies()
                .Select(assembly => new[] { assembly })
                .Append([])
                .SelectMany(sources =>
                    Enumerable
                        .Range(1, ManyProblemsPerMod)
                        .Select(i => Fallback($"Fake.Method{i}", sources))
                ),
        ];

    private static List<MethodBase> GameMethods(int count) =>
        [.. AccessTools.GetDeclaredMethods(typeof(Widgets)).Take(count)];
}
