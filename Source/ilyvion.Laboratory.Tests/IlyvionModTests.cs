// IlyvionModTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class IlyvionModTests
{
    internal const string CustomHarmonyId = "ilyvion.laboratory.tests.ilyvionmod";

    internal sealed class TestMod(ModContentPack content) : IlyvionMod(content)
    {
        public Harmony CallPatchAll(string? harmonyId = null) => PatchAll(harmonyId);

        public ModIntegration CallPatchIntegration(
            string packageId,
            string? harmonyId = null,
            Version? minVersion = null
        ) => PatchIntegration(packageId, minVersion, harmonyId: harmonyId);

        public ModIntegration CallBindIntegration(
            string packageId,
            Action<OtherModMembers> bind,
            Version? minVersion = null,
            Assembly? patchAssembly = null
        ) => BindIntegration(packageId, bind, minVersion, patchAssembly, CustomHarmonyId);

        public void CallLoadSettingsWhenFinished() => LoadSettingsWhenFinished<TestSettings>();
    }

    private sealed class TestSettings : ModSettings
    {
        public static int CreatedCount { get; set; }

        public TestSettings()
        {
            CreatedCount++;
        }
    }

    internal static TestMod CreateMod() =>
        new(
            LoadedModManager.RunningModsListForReading.First(m =>
                m.PackageId == "ilyvion.laboratory"
            )
        );

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static int PatchTarget() => 1;

    [HarmonyPatch(typeof(IlyvionModTests), nameof(PatchTarget))]
    private static class PatchTargetPatch
    {
        internal static void Postfix(ref int __result) => __result = 2;
    }

    [Test]
    public static void PatchAllAppliesThePatchesInTheModClassAssembly()
    {
        var harmony = CreateMod().CallPatchAll(CustomHarmonyId);
        try
        {
            Expect.AreEqual(2, PatchTarget());
        }
        finally
        {
            harmony.UnpatchAll(CustomHarmonyId);
        }
    }

    [Test]
    public static void PatchAllUsesTheGivenHarmonyId()
    {
        var harmony = CreateMod().CallPatchAll(CustomHarmonyId);
        try
        {
            Expect.AreEqual(CustomHarmonyId, harmony.Id);
        }
        finally
        {
            harmony.UnpatchAll(CustomHarmonyId);
        }
    }

    [Test]
    public static void PatchAllDefaultsToThePackageIdAsHarmonyId()
    {
        var mod = CreateMod();
        var harmony = mod.CallPatchAll();
        try
        {
            Expect.AreEqual(mod.Content.PackageId, harmony.Id);
        }
        finally
        {
            RemovePatchesOfThisAssembly(harmony);
        }

        Expect.IsTrue(Harmony.HasAnyPatches(harmony.Id), "The mod's own patches remain");
    }

    // The mod's own patches have the same Harmony id, and later tests need them, so UnpatchAll
    // can't be used.
    private static void RemovePatchesOfThisAssembly(Harmony harmony)
    {
        foreach (var original in harmony.GetPatchedMethods().ToList())
        {
            var info = Harmony.GetPatchInfo(original)!;
            var patchMethods = info
                .Prefixes.Concat(info.Postfixes)
                .Concat(info.Transpilers)
                .Concat(info.Finalizers)
                .Where(p => p.owner == harmony.Id)
                .Select(p => p.PatchMethod)
                .Where(m => m.DeclaringType?.Assembly == typeof(IlyvionModTests).Assembly)
                .ToList();
            foreach (var patchMethod in patchMethods)
            {
                harmony.Unpatch(original, patchMethod);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static int BreakablePatchTarget() => 1;

    private static bool _breakPatch;
    private static int _valueWhenPatchBroke;

    [HarmonyPatch(typeof(IlyvionModTests), nameof(BreakablePatchTarget))]
    private static class BreakablePatch
    {
        internal static bool Prepare()
        {
            if (_breakPatch)
            {
                _valueWhenPatchBroke = PatchTarget();
                throw new InvalidOperationException("The patch is broken");
            }
            return true;
        }

        internal static void Postfix(ref int __result) => __result = 2;
    }

    // Upper case, because a mod's package id is matched in any casing.
    private const string ActiveModId = "ILYVION.LABORATORY";

    [Test]
    public static void PatchIntegrationAppliesThePatchesWhenTheModIsActive()
    {
        var mod = CreateMod();
        var assemblyName = typeof(IlyvionModTests).Assembly.GetName().Name!;
        ModIntegration integration;
        try
        {
            integration = mod.CallPatchIntegration(ActiveModId);

            Expect.AreEqual(2, PatchTarget());
            Expect.IsTrue(Harmony.HasAnyPatches(assemblyName), "Patches under the assembly's name");
        }
        finally
        {
            new Harmony(assemblyName).UnpatchAll(assemblyName);
        }

        Expect.AreEqual(ModIntegrationStatus.Active, integration.Status);
        Expect.AreEqual("ilyvion's Laboratory", integration.ModName);
        Expect.IsNull(integration.Failure);
        Expect.IsTrue(mod.Integrations.Single() == integration, "The integration is recorded");
    }

    [Test]
    public static void PatchIntegrationAppliesNothingWhenTheModIsNotActive()
    {
        var mod = CreateMod();

        var integration = mod.CallPatchIntegration("ilyvion.no.such.mod", CustomHarmonyId);

        Expect.AreEqual(1, PatchTarget());
        Expect.IsFalse(Harmony.HasAnyPatches(CustomHarmonyId), "Patches");
        Expect.AreEqual(ModIntegrationStatus.ModNotActive, integration.Status);
        Expect.IsTrue(mod.Integrations.Single() == integration, "The integration is recorded");
    }

    /// <summary>
    /// Integrates with an active mod of version <paramref name="installedVersion"/> that has to be
    /// at least version 1.2.0.
    /// </summary>
    /// <returns>
    /// The integration, what <see cref="PatchTarget"/> returned with it, and what it logged.
    /// </returns>
    private static (
        ModIntegration Integration,
        int PatchedValue,
        List<string> Messages
    ) IntegrateWithVersion(string? installedVersion)
    {
        using var restorer = new StateRestorer();
        var meta = Utils.FindActiveMod(ActiveModId)!.meta;
        restorer.Set(() => meta.modVersion, v => meta.modVersion = v, installedVersion);
        restorer.OnDispose(() => new Harmony(CustomHarmonyId).UnpatchAll(CustomHarmonyId));

        var mod = CreateMod();
        ModIntegration? integration = null;
        var messages = LogCapture
            .Run(() =>
                integration = mod.CallPatchIntegration(
                    ActiveModId,
                    CustomHarmonyId,
                    new Version(1, 2, 0)
                )
            )
            .Select(m => m.Message)
            .ToList();

        Expect.IsTrue(mod.Integrations.Single() == integration, "The integration is recorded");
        return (integration!, PatchTarget(), messages);
    }

    [Test]
    [WarningsAllowed("Integration with ilyvion's Laboratory: skipped")]
    public static void PatchIntegrationAppliesNothingWhenTheModIsTooOld()
    {
        var (integration, patchedValue, messages) = IntegrateWithVersion("1.1.9-beta.1");

        Expect.AreEqual(ModIntegrationStatus.ModTooOld, integration.Status);
        Expect.AreEqual("ilyvion's Laboratory", integration.ModName);
        Expect.IsNull(integration.Failure);
        Expect.AreEqual(1, patchedValue);
        Expect.IsTrue(
            messages.Any(m =>
                m.Contains(
                    "at least version 1.2.0 of the mod, but 1.1.9-beta.1 is installed",
                    StringComparison.Ordinal
                )
            ),
            string.Join("\n", messages)
        );
    }

    [TestCase("1.2")]
    [TestCase("1.2.0-beta.1")]
    [TestCase("2.0.0")]
    public static void PatchIntegrationAppliesThePatchesWhenTheModIsNewEnough(
        string installedVersion
    )
    {
        var (integration, patchedValue, messages) = IntegrateWithVersion(installedVersion);

        Expect.AreEqual(ModIntegrationStatus.Active, integration.Status);
        Expect.AreEqual(2, patchedValue);
        Expect.IsFalse(
            messages.Any(m => m.Contains("can't check", StringComparison.Ordinal)),
            string.Join("\n", messages)
        );
    }

    [TestCase("")]
    [TestCase("not-a-version")]
    public static void PatchIntegrationAppliesThePatchesWhenTheVersionIsNotKnown(
        string installedVersion
    )
    {
        var (integration, patchedValue, messages) = IntegrateWithVersion(installedVersion);

        Expect.AreEqual(ModIntegrationStatus.Active, integration.Status);
        Expect.AreEqual(2, patchedValue);
        Expect.IsTrue(
            messages.Any(m =>
                m.Contains(
                    "can't check that the mod is at least version 1.2.0",
                    StringComparison.Ordinal
                )
            ),
            string.Join("\n", messages)
        );
    }

    [Test]
    [ErrorsAllowed("Integration with ilyvion's Laboratory: disabled")]
    public static void PatchIntegrationRemovesTheAppliedPatchesWhenOneFails()
    {
        var mod = CreateMod();
        using var restorer = new StateRestorer();
        restorer.Set(() => _breakPatch, v => _breakPatch = v, true);
        restorer.OnDispose(() => new Harmony(CustomHarmonyId).UnpatchAll(CustomHarmonyId));
        _valueWhenPatchBroke = 0;

        ModIntegration? integration = null;
        var errors = LogCapture
            .Run(() => integration = mod.CallPatchIntegration(ActiveModId, CustomHarmonyId))
            .Where(m => m.Type == LogType.Error)
            .Select(m => m.Message)
            .ToList();

        Expect.AreEqual(2, _valueWhenPatchBroke, "An earlier patch was applied");
        Expect.AreEqual(1, PatchTarget());
        Expect.IsFalse(Harmony.HasAnyPatches(CustomHarmonyId), "Patches");
        Expect.AreEqual(ModIntegrationStatus.Failed, integration!.Status);
        Expect.IsNotNull(integration.Failure);
        Expect.AreEqual(1, errors.Count, "Errors");
        Expect.IsTrue(
            errors[0].Contains("The patch is broken", StringComparison.Ordinal),
            errors[0]
        );
        Expect.IsTrue(mod.Integrations.Single() == integration, "The integration is recorded");
    }

    [Test]
    [ErrorsAllowed("Integration with ilyvion's Laboratory: disabled")]
    public static void AFailedIntegrationLeavesTheSamePatchesOfAnotherHarmonyIdInPlace()
    {
        const string IntegrationId = CustomHarmonyId + ".integration";
        var mod = CreateMod();
        using var restorer = new StateRestorer();
        restorer.OnDispose(() =>
        {
            new Harmony(IntegrationId).UnpatchAll(IntegrationId);
            new Harmony(CustomHarmonyId).UnpatchAll(CustomHarmonyId);
        });
        _ = mod.CallPatchAll(CustomHarmonyId);
        restorer.Set(() => _breakPatch, v => _breakPatch = v, true);

        var integration = mod.CallPatchIntegration(ActiveModId, IntegrationId);

        Expect.AreEqual(ModIntegrationStatus.Failed, integration.Status);
        Expect.IsFalse(Harmony.HasAnyPatches(IntegrationId), "The integration's patches");
        Expect.AreEqual(2, PatchTarget(), "The mod's own patch is still applied");
    }

    private DiagnosticsRegistry? _originalRegistry;

    // Keeps what the test mods do out of the health window.
    [SetUp]
    public void ReplaceRegistry()
    {
        _originalRegistry = DiagnosticsRegistry.Current;
        DiagnosticsRegistry.Current = new DiagnosticsRegistry();
    }

    [TearDown]
    public void RestoreRegistry() => DiagnosticsRegistry.Current = _originalRegistry!;

    [Test]
    public static void PatchAllThatFailsIsRecordedAndStillThrows()
    {
        using var restorer = new StateRestorer();
        restorer.Set(() => _breakPatch, v => _breakPatch = v, true);
        restorer.OnDispose(() => new Harmony(CustomHarmonyId).UnpatchAll(CustomHarmonyId));

        Exception? thrown = null;
        try
        {
            _ = CreateMod().CallPatchAll(CustomHarmonyId);
        }
#pragma warning disable CA1031 // Do not catch general exception types - Harmony may wrap the exception
        catch (Exception e)
        {
            thrown = e;
        }
#pragma warning restore CA1031

        Expect.IsNotNull(thrown, "The exception reaches the caller");
        var recorded = DiagnosticsRegistry.Current.GetEvents().Single();
        Expect.AreEqual(typeof(PatchAllFailedEvent), recorded.GetType());
        Expect.IsTrue(
            recorded.ReportText.Contains(thrown!.ToString(), StringComparison.Ordinal),
            recorded.ReportText
        );
        Expect.IsTrue(
            recorded.DisplayText.Contains("The patch is broken", StringComparison.Ordinal),
            recorded.DisplayText
        );
        ExpectOnlyOwnPatchSet();
    }

    private static void ExpectOnlyOwnPatchSet() =>
        Expect.AreEqual(
            new PatchSet(typeof(IlyvionModTests).Assembly, CustomHarmonyId),
            DiagnosticsRegistry.Current.GetPatchSets().Single()
        );

    [Test]
    public static void PatchAllThatSucceedsIsRecordedWithoutAProblem()
    {
        using var restorer = new StateRestorer();
        restorer.OnDispose(() => new Harmony(CustomHarmonyId).UnpatchAll(CustomHarmonyId));

        _ = CreateMod().CallPatchAll(CustomHarmonyId);

        ExpectOnlyOwnPatchSet();
        Expect.AreEqual(0, DiagnosticsRegistry.Current.GetEvents().Count, "Problems");
    }

    [Test]
    public static void AnIntegrationWithAnInactiveModIsRecordedWithoutAProblem()
    {
        var integration = CreateMod().CallPatchIntegration("ilyvion.no.such.mod", CustomHarmonyId);

        var recorded = DiagnosticsRegistry.Current.GetIntegrations().Single();
        Expect.IsTrue(recorded.Integration == integration, "The integration is recorded");
        Expect.AreEqual(typeof(IlyvionModTests).Assembly, recorded.Source);
        Expect.AreEqual(0, DiagnosticsRegistry.Current.GetEvents().Count, "Problems");
    }

    [Test]
    [WarningsAllowed("Integration with ilyvion's Laboratory: skipped")]
    public static void AnIntegrationWithATooOldModIsAProblem()
    {
        _ = IntegrateWithVersion("1.1.9-beta.1");

        var recorded = DiagnosticsRegistry.Current.GetEvents().Single();
        Expect.AreEqual(HealthStatus.Degraded, recorded.Status);
        Expect.AreEqual(
            (string)
                "ilyvion.Laboratory.Diagnostics.Integration.TooOld".Translate(
                    "ilyvion's Laboratory",
                    "1.2.0",
                    "1.1.9-beta.1"
                ),
            recorded.DisplayText
        );
    }

    [Test]
    [ErrorsAllowed("Integration with ilyvion's Laboratory: disabled")]
    public static void AnIntegrationThatFailsIsAProblem()
    {
        using var restorer = new StateRestorer();
        restorer.Set(() => _breakPatch, v => _breakPatch = v, true);
        restorer.OnDispose(() => new Harmony(CustomHarmonyId).UnpatchAll(CustomHarmonyId));

        _ = CreateMod().CallPatchIntegration(ActiveModId, CustomHarmonyId);

        var recorded = DiagnosticsRegistry.Current.GetEvents().Single();
        Expect.AreEqual(typeof(IntegrationFailedEvent), recorded.GetType());
        Expect.AreEqual(HealthStatus.Degraded, recorded.Status);
        Expect.IsTrue(
            recorded.DisplayText.Contains("The patch is broken", StringComparison.Ordinal),
            recorded.DisplayText
        );
    }

    [Test]
    public static void BindIntegrationLooksUpMembersOfTheOtherModWithoutPatching()
    {
        var mod = CreateMod();
        Type? found = null;

        var integration = mod.CallBindIntegration(
            ActiveModId,
            members => found = members.RequireType("ilyvion.Laboratory.IlyvionMod")
        );

        Expect.AreEqual(typeof(IlyvionMod), found);
        Expect.AreEqual(ModIntegrationStatus.Active, integration.Status);
        Expect.AreEqual("ilyvion's Laboratory", integration.ModName);
        Expect.IsFalse(Harmony.HasAnyPatches(CustomHarmonyId), "Patches");
        Expect.IsTrue(mod.Integrations.Single() == integration, "The integration is recorded");
        Expect.IsNull(DiagnosticsRegistry.Current.GetIntegrations().Single().Patches);
        Expect.AreEqual(0, DiagnosticsRegistry.Current.GetEvents().Count, "Problems");
    }

    [Test]
    public static void BindIntegrationAppliesThePatchesAfterTheLookups()
    {
        using var restorer = new StateRestorer();
        restorer.OnDispose(() => new Harmony(CustomHarmonyId).UnpatchAll(CustomHarmonyId));
        var valueDuringLookups = 0;

        var integration = CreateMod()
            .CallBindIntegration(
                ActiveModId,
                _ => valueDuringLookups = PatchTarget(),
                patchAssembly: typeof(IlyvionModTests).Assembly
            );

        Expect.AreEqual(ModIntegrationStatus.Active, integration.Status);
        Expect.AreEqual(1, valueDuringLookups, "Patched during the lookups");
        Expect.AreEqual(2, PatchTarget());
    }

    // The type exists, but in the game and not in the other mod.
    [Test]
    [ErrorsAllowed("Integration with ilyvion's Laboratory: disabled")]
    public static void AMissingMemberTurnsOffOnlyItsIntegrationAndIsNamed()
    {
        var mod = CreateMod();

        var broken = mod.CallBindIntegration(
            ActiveModId,
            members => members.RequireType("Verse.Pawn"),
            patchAssembly: typeof(IlyvionModTests).Assembly
        );
        var working = mod.CallBindIntegration(ActiveModId, _ => { });

        Expect.AreEqual(ModIntegrationStatus.Failed, broken.Status);
        Expect.AreEqual(typeof(TypeLoadException), broken.Failure?.GetType());
        Expect.IsFalse(Harmony.HasAnyPatches(CustomHarmonyId), "Patches");
        Expect.AreEqual(ModIntegrationStatus.Active, working.Status);
        var recorded = DiagnosticsRegistry.Current.GetEvents().Single();
        Expect.AreEqual(HealthStatus.Degraded, recorded.Status);
        Expect.AreEqual(
            HealthWindowTests.Translated(
                "ilyvion.Laboratory.Diagnostics.Integration.NotBound",
                "ilyvion's Laboratory",
                "ilyvion's Laboratory has no type named Verse.Pawn"
            ),
            recorded.DisplayText
        );
    }

    [Test]
    [ErrorsAllowed("Integration with ilyvion's Laboratory: disabled")]
    public static void AllMissingExpectedMembersAreNamedInTheProblemAndTheLog()
    {
        string[] missing =
        [
            "ilyvion's Laboratory has no type named Verse.Pawn",
            "ilyvion's Laboratory: ilyvion.Laboratory.IlyvionMod has no field named noSuchField",
        ];
        ModIntegration? integration = null;

        var errors = LogCapture
            .Run(() =>
                integration = CreateMod()
                    .CallBindIntegration(
                        ActiveModId,
                        members =>
                        {
                            _ = members.ExpectType("Verse.Pawn");
                            var type = members.ExpectType("ilyvion.Laboratory.IlyvionMod");
                            _ = members.ExpectField(type, "noSuchField");
                        },
                        patchAssembly: typeof(IlyvionModTests).Assembly
                    )
            )
            .Where(m => m.Type == LogType.Error)
            .Select(m => m.Message)
            .ToList();

        Expect.AreEqual(ModIntegrationStatus.Failed, integration!.Status);
        Expect.AreEqual(string.Join("\n", missing), integration.Failure?.Message);
        Expect.IsFalse(Harmony.HasAnyPatches(CustomHarmonyId), "Patches");
        Expect.AreEqual(1, errors.Count, "Errors");
        var recorded = DiagnosticsRegistry.Current.GetEvents().Single();
        foreach (var text in new[] { errors[0], recorded.ReportText, recorded.DisplayText })
        {
            Expect.IsTrue(missing.All(m => text.Contains(m, StringComparison.Ordinal)), text);
        }
    }

    [Test]
    [ErrorsAllowed("Integration with ilyvion's Laboratory: disabled")]
    public static void BindIntegrationRemovesTheAppliedPatchesWhenOneFails()
    {
        using var restorer = new StateRestorer();
        restorer.Set(() => _breakPatch, v => _breakPatch = v, true);
        restorer.OnDispose(() => new Harmony(CustomHarmonyId).UnpatchAll(CustomHarmonyId));

        var integration = CreateMod()
            .CallBindIntegration(
                ActiveModId,
                _ => { },
                patchAssembly: typeof(IlyvionModTests).Assembly
            );

        Expect.AreEqual(ModIntegrationStatus.Failed, integration.Status);
        Expect.IsFalse(Harmony.HasAnyPatches(CustomHarmonyId), "Patches");
        Expect.AreEqual(
            typeof(IntegrationFailedEvent),
            DiagnosticsRegistry.Current.GetEvents().Single().GetType()
        );
    }

    [Test]
    [WarningsAllowed("Integration with ilyvion's Laboratory: skipped")]
    public static void BindIntegrationLooksUpNothingWhenTheModIsNotActiveOrTooOld()
    {
        using var restorer = new StateRestorer();
        var meta = Utils.FindActiveMod(ActiveModId)!.meta;
        restorer.Set(() => meta.modVersion, v => meta.modVersion = v, "1.1.9");
        var mod = CreateMod();
        var lookedUp = false;

        var notActive = mod.CallBindIntegration("ilyvion.no.such.mod", _ => lookedUp = true);
        var tooOld = mod.CallBindIntegration(
            ActiveModId,
            _ => lookedUp = true,
            new Version(1, 2, 0)
        );

        Expect.AreEqual(ModIntegrationStatus.ModNotActive, notActive.Status);
        Expect.AreEqual(ModIntegrationStatus.ModTooOld, tooOld.Status);
        Expect.IsFalse(lookedUp, "Looked up members");
    }

    [Test]
    public static void OurOwnPatchesUseThePackageIdAsHarmonyId()
    {
        var content = CreateMod().Content;

        var owners = Harmony
            .GetPatchInfo(
                AccessTools.Method(typeof(MainMenuDrawer), nameof(MainMenuDrawer.MainMenuOnGUI))!
            )!
            .Owners;

        Expect.IsTrue(owners.Contains(content.PackageId), string.Join(", ", owners));
        Expect.IsFalse(Harmony.HasAnyPatches(content.Name), "Patches under the mod's name");
    }

    [Test]
    public static void LoadSettingsWhenFinishedLoadsTheSettingsOutsideALongEvent()
    {
        TestSettings.CreatedCount = 0;
        var mod = CreateMod();

        mod.CallLoadSettingsWhenFinished();

        Expect.AreEqual(1, TestSettings.CreatedCount);
        _ = mod.GetSettings<TestSettings>();
        Expect.AreEqual(1, TestSettings.CreatedCount);
    }

    // The log merges identical messages, so each test logs a message no other run has logged.
    private static string UniqueMessage() => Guid.NewGuid().ToString();

    private sealed class ProducerOverridingMod(ModContentPack content) : IlyvionMod(content)
    {
        public List<string> DevMessages { get; } = [];

        public List<string> VerboseMessages { get; } = [];

        public override void LogDevMessage(Func<string> produceMsg) =>
            DevMessages.Add(produceMsg());

        public override void LogVerboseMessage(Func<string> produceMsg) =>
            VerboseMessages.Add(produceMsg());
    }

    [Test]
    public static void StringMessagesReachOverriddenProducerOverloads()
    {
        var mod = new ProducerOverridingMod(CreateMod().Content);

        _ = LogCapture.Run(
            logVerbose: true,
            devMode: true,
            () =>
            {
                mod.LogDevMessage("dev");
                mod.LogVerboseMessage("verbose");
            }
        );

        Expect.AreEqual("dev", string.Join(",", mod.DevMessages));
        Expect.AreEqual("verbose", string.Join(",", mod.VerboseMessages));
    }

#if v1_7_OR_GREATER
    private static long AllocatedBytesPerThousandCalls(Action<string> log)
    {
        // The first call may allocate for one-time initialization.
        log("message");

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            log("message");
        }
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Test]
    public static void LogDevMessageAllocatesNothingWithDevModeOff()
    {
        var mod = CreateMod();
        var allocated = -1L;

        _ = LogCapture.Run(
            logVerbose: true,
            devMode: false,
            () => allocated = AllocatedBytesPerThousandCalls(mod.LogDevMessage)
        );

        Expect.AreEqual(0L, allocated);
    }

    [Test]
    public static void LogVerboseMessageAllocatesNothingWithVerboseLoggingOff()
    {
        var mod = CreateMod();
        var allocated = -1L;

        _ = LogCapture.Run(
            logVerbose: false,
            devMode: true,
            () => allocated = AllocatedBytesPerThousandCalls(mod.LogVerboseMessage)
        );

        Expect.AreEqual(0L, allocated);
    }
#endif

    [Test]
    [WarningsAllowed("^\\[ilyvion's Laboratory\\] prefixed warning ")]
    [ErrorsAllowed("^\\[ilyvion's Laboratory\\] prefixed error ")]
    public static void MessagesWarningsAndErrorsStartWithTheModName()
    {
        var mod = CreateMod();
        var message = UniqueMessage();
        var warning = $"prefixed warning {UniqueMessage()}";
        var error = $"prefixed error {UniqueMessage()}";

        mod.LogMessage(message);
        mod.LogWarning(warning);
        mod.LogError(error);

        LogAssertions.ExpectLoggedOnce($"[{mod.Content.Name}]", message);
        LogAssertions.ExpectLoggedOnce($"[{mod.Content.Name}]", warning);
        LogAssertions.ExpectLoggedOnce($"[{mod.Content.Name}]", error);
    }

    [Test]
    public static void LogDevMessageLogsWithDevModeOnAndVerboseLoggingOff()
    {
        var mod = CreateMod();
        var message = UniqueMessage();
        var producedMessage = UniqueMessage();

        _ = LogCapture.Run(
            logVerbose: false,
            devMode: true,
            () =>
            {
                mod.LogDevMessage(message);
                mod.LogDevMessage(() => producedMessage);
            }
        );

        LogAssertions.ExpectLoggedOnce($"[{mod.Content.Name}][DEV]", message);
        LogAssertions.ExpectLoggedOnce($"[{mod.Content.Name}][DEV]", producedMessage);
    }

    [Test]
    public static void LogDevMessageLogsNothingWithDevModeOffAndVerboseLoggingOn()
    {
        var mod = CreateMod();
        var message = UniqueMessage();
        var produced = false;

        _ = LogCapture.Run(
            logVerbose: true,
            devMode: false,
            () =>
            {
                mod.LogDevMessage(message);
                mod.LogDevMessage(() =>
                {
                    produced = true;
                    return message;
                });
            }
        );

        Expect.IsEmpty(LogAssertions.LoggedTexts(message));
        Expect.IsFalse(produced);
    }

    [Test]
    public static void LogVerboseMessageLogsWithVerboseLoggingOnAndDevModeOff()
    {
        var mod = CreateMod();
        var message = UniqueMessage();
        var producedMessage = UniqueMessage();

        _ = LogCapture.Run(
            logVerbose: true,
            devMode: false,
            () =>
            {
                mod.LogVerboseMessage(message);
                mod.LogVerboseMessage(() => producedMessage);
            }
        );

        LogAssertions.ExpectLoggedOnce($"[{mod.Content.Name}][VERBOSE]", message);
        LogAssertions.ExpectLoggedOnce($"[{mod.Content.Name}][VERBOSE]", producedMessage);
    }

    [Test]
    public static void LogVerboseMessageLogsNothingWithVerboseLoggingOffAndDevModeOn()
    {
        var mod = CreateMod();
        var message = UniqueMessage();
        var produced = false;

        _ = LogCapture.Run(
            logVerbose: false,
            devMode: true,
            () =>
            {
                mod.LogVerboseMessage(message);
                mod.LogVerboseMessage(() =>
                {
                    produced = true;
                    return message;
                });
            }
        );

        Expect.IsEmpty(LogAssertions.LoggedTexts(message));
        Expect.IsFalse(produced);
    }

    [Test]
    public static void LogVerboseMessageOnceLogsOnlyTheFirstMessage()
    {
        var mod = CreateMod();
        var first = UniqueMessage();
        var second = UniqueMessage();
        var hasLogged = false;

        _ = LogCapture.Run(
            logVerbose: true,
            devMode: false,
            () =>
            {
                mod.LogVerboseMessageOnce(first, ref hasLogged);
                mod.LogVerboseMessageOnce(second, ref hasLogged);
            }
        );

        Expect.IsTrue(hasLogged);
        LogAssertions.ExpectLoggedOnce($"[{mod.Content.Name}][VERBOSE]", first);
        Expect.IsEmpty(LogAssertions.LoggedTexts(second));
    }

    /// <summary>
    /// Logs three times: once, then too soon, then without an interval, so that the last one is
    /// logged and says that one was left out.
    /// </summary>
    private static void ExpectThrottled(
        LogType type,
        Action<IlyvionMod, string, float> log,
        string afterMessage = ""
    )
    {
        var mod = CreateMod();
        var id = UniqueMessage();

        var logged = LogCapture
            .Run(() =>
            {
                log(mod, $"throttled first {id}", 3600f);
                log(mod, $"throttled second {id}", 3600f);
                log(mod, $"throttled third {id}", 0f);
            })
            .Where(m => m.Message.Contains(id, StringComparison.Ordinal))
            .ToList();

        Expect.AreEqual(2, logged.Count, "Logged messages");
        Expect.IsTrue(logged.All(m => m.Type == type), "The type of the messages");
        Expect.AreEqual(
            $"[{mod.Content.Name}] throttled first {id}{afterMessage}",
            logged[0].Message
        );
        Expect.AreEqual(
            $"[{mod.Content.Name}] throttled third {id} (left out since this was last logged: 1)"
                + afterMessage,
            logged[1].Message
        );
    }

    [Test]
    [WarningsAllowed("^\\[ilyvion's Laboratory\\] throttled ")]
    public static void AThrottledWarningSaysHowManyWereLeftOut()
    {
        LogThrottle throttle = default;
        ExpectThrottled(
            LogType.Warning,
            (mod, msg, interval) => mod.LogWarningThrottled(msg, ref throttle, interval)
        );
    }

    [Test]
    [ErrorsAllowed("^\\[ilyvion's Laboratory\\] throttled ")]
    public static void AThrottledErrorSaysHowManyWereLeftOut()
    {
        LogThrottle throttle = default;
        ExpectThrottled(
            LogType.Error,
            (mod, msg, interval) => mod.LogErrorThrottled(msg, ref throttle, interval)
        );
    }

    [Test]
    [ErrorsAllowed("^\\[ilyvion's Laboratory\\] throttled ")]
    public static void AThrottledExceptionSaysHowManyWereLeftOutBeforeTheException()
    {
        LogThrottle throttle = default;
        var exception = new InvalidOperationException("expected");
        ExpectThrottled(
            LogType.Error,
            (mod, msg, interval) =>
                mod.LogExceptionThrottled(msg, exception, ref throttle, interval),
            $"\n{exception}"
        );
    }

    [Test]
    [ErrorsAllowed("^\\[ilyvion's Laboratory\\] named ")]
    public static void EveryWayToLogAnExceptionNamesTheOtherModThatThrewIt()
    {
        var mod = CreateMod();
        var id = UniqueMessage();
        // Stands in for the other mod.
        var throwingAssembly = typeof(CancellationToken).Assembly;
        using var restorer = new StateRestorer();
        restorer.Set(
            () => InvolvedPatches.NameOfMod,
            v => InvolvedPatches.NameOfMod = v,
            assembly => assembly == throwingAssembly ? "Throwing mod" : mod.Content.Name
        );
        LogThrottle throttle = default;
        var hasLogged = false;

        var logged = LogCapture
            .Run(() =>
            {
                try
                {
                    new CancellationToken(canceled: true).ThrowIfCancellationRequested();
                }
                catch (OperationCanceledException e)
                {
                    mod.LogException($"named {id}", e);
                    mod.LogExceptionOnce($"named {id}", e, ref hasLogged);
                    mod.LogExceptionThrottled($"named {id}", e, ref throttle);
                }
            })
            .Where(m => m.Message.Contains(id, StringComparison.Ordinal))
            .ToList();

        Expect.AreEqual(3, logged.Count, "Logged messages");
        foreach (var message in logged.Select(m => m.Message))
        {
            Expect.IsTrue(
                message.StartsWith(
                    $"[{mod.Content.Name}] named {id}\n{typeof(OperationCanceledException).FullName}: ",
                    StringComparison.Ordinal
                )
                    && message.EndsWith(
                        "\nOther mods with methods above, which may be involved: Throwing mod",
                        StringComparison.Ordinal
                    ),
                message
            );
        }
    }

#if v1_6_OR_GREATER
#pragma warning disable CA1032, CA1064 // Only this test uses the exception, and nothing catches it
    private sealed class CountingException : Exception
    {
        public int TextsMade { get; private set; }

        public override string ToString()
        {
            TextsMade++;
            return base.ToString();
        }
    }
#pragma warning restore CA1032, CA1064

    private sealed class ModWithOwnErrorLog(ModContentPack content) : IlyvionMod(content)
    {
        public List<string> Errors { get; } = [];

        public override void LogError(string msg) => Errors.Add(msg);
    }

    [Test]
    public static void AnExceptionCostsNothingWhileTheGameLogsNothing()
    {
        var mod = CreateMod();
        CountingException exception = new();

        using (Log.LockMessages())
        {
            mod.LogException("not logged", exception);
        }

        Expect.AreEqual(0, exception.TextsMade, "Times the text of the exception was made");
    }

    [Test]
    public static void AModWithItsOwnErrorLogGetsTheWholeTextWhileTheGameLogsNothing()
    {
        ModWithOwnErrorLog mod = new(CreateMod().Content);
        // Stands in for the other mod.
        var throwingAssembly = typeof(CancellationToken).Assembly;
        using var restorer = new StateRestorer();
        restorer.Set(
            () => InvolvedPatches.NameOfMod,
            v => InvolvedPatches.NameOfMod = v,
            assembly => assembly == throwingAssembly ? "Throwing mod" : mod.Content.Name
        );

        using (Log.LockMessages())
        {
            try
            {
                new CancellationToken(canceled: true).ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException e)
            {
                mod.LogException("own log", e);
            }
        }

        Expect.AreEqual(1, mod.Errors.Count, "Errors in the mod's own log");
        Expect.IsTrue(
            mod.Errors[0]
                .StartsWith(
                    $"own log\n{typeof(OperationCanceledException).FullName}: ",
                    StringComparison.Ordinal
                )
                && mod.Errors[0]
                    .EndsWith("may be involved: Throwing mod", StringComparison.Ordinal),
            mod.Errors[0]
        );
    }
#endif

    [Test]
    public static void LoggerLogVerboseFollowsVerboseLoggingAndNotDevMode()
    {
        var enabled = UniqueMessage();
        var disabled = UniqueMessage();

        _ = LogCapture.Run(logVerbose: true, devMode: false, () => Logger.LogVerbose(enabled));
        _ = LogCapture.Run(logVerbose: false, devMode: true, () => Logger.LogVerbose(disabled));

        LogAssertions.ExpectLoggedOnce("[ilyvion's Laboratory][VERBOSE]", enabled);
        Expect.IsEmpty(LogAssertions.LoggedTexts(disabled));
    }
}
