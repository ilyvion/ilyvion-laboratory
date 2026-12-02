// IlyvionModTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class IlyvionModTests
{
    private const string CustomHarmonyId = "ilyvion.laboratory.tests.ilyvionmod";

    private sealed class TestMod(ModContentPack content) : IlyvionMod(content)
    {
        public Harmony CallPatchAll(string? harmonyId = null) => PatchAll(harmonyId);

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

    private static TestMod CreateMod() =>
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
            harmony.UnpatchAll(harmony.Id);
        }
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

    // Sets the fields directly because turning Prefs.DevMode off also turns Prefs.LogVerbose off
    // and resets other dev-only preferences.
    internal static void WithPrefs(bool logVerbose, bool devMode, Action action)
    {
        var originalLogVerbose = Prefs.data.logVerbose;
        var originalDevMode = Prefs.data.devMode;
        try
        {
            Prefs.data.logVerbose = logVerbose;
            Prefs.data.devMode = devMode;
            action();
        }
        finally
        {
            Prefs.data.logVerbose = originalLogVerbose;
            Prefs.data.devMode = originalDevMode;
        }
    }

    // The log merges identical messages, so each test logs a message no other run has logged.
    private static string UniqueMessage() => Guid.NewGuid().ToString();

    internal static List<string> LoggedTexts(string message) =>
        [
            .. Log
                .Messages.Select(m => m.text)
                .Where(t => t.EndsWith(message, StringComparison.Ordinal)),
        ];

    internal static void ExpectLoggedOnce(string expectedPrefix, string message)
    {
        var texts = LoggedTexts(message);
        Expect.AreEqual(1, texts.Count);
        Expect.AreEqual($"{expectedPrefix} {message}", texts.FirstOrDefault());
    }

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

        WithPrefs(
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

        WithPrefs(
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

        WithPrefs(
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

        ExpectLoggedOnce($"[{mod.Content.Name}]", message);
        ExpectLoggedOnce($"[{mod.Content.Name}]", warning);
        ExpectLoggedOnce($"[{mod.Content.Name}]", error);
    }

    [Test]
    public static void LogDevMessageLogsWithDevModeOnAndVerboseLoggingOff()
    {
        var mod = CreateMod();
        var message = UniqueMessage();
        var producedMessage = UniqueMessage();

        WithPrefs(
            logVerbose: false,
            devMode: true,
            () =>
            {
                mod.LogDevMessage(message);
                mod.LogDevMessage(() => producedMessage);
            }
        );

        ExpectLoggedOnce($"[{mod.Content.Name}][DEV]", message);
        ExpectLoggedOnce($"[{mod.Content.Name}][DEV]", producedMessage);
    }

    [Test]
    public static void LogDevMessageLogsNothingWithDevModeOffAndVerboseLoggingOn()
    {
        var mod = CreateMod();
        var message = UniqueMessage();
        var produced = false;

        WithPrefs(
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

        Expect.IsEmpty(LoggedTexts(message));
        Expect.IsFalse(produced);
    }

    [Test]
    public static void LogVerboseMessageLogsWithVerboseLoggingOnAndDevModeOff()
    {
        var mod = CreateMod();
        var message = UniqueMessage();
        var producedMessage = UniqueMessage();

        WithPrefs(
            logVerbose: true,
            devMode: false,
            () =>
            {
                mod.LogVerboseMessage(message);
                mod.LogVerboseMessage(() => producedMessage);
            }
        );

        ExpectLoggedOnce($"[{mod.Content.Name}][VERBOSE]", message);
        ExpectLoggedOnce($"[{mod.Content.Name}][VERBOSE]", producedMessage);
    }

    [Test]
    public static void LogVerboseMessageLogsNothingWithVerboseLoggingOffAndDevModeOn()
    {
        var mod = CreateMod();
        var message = UniqueMessage();
        var produced = false;

        WithPrefs(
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

        Expect.IsEmpty(LoggedTexts(message));
        Expect.IsFalse(produced);
    }

    [Test]
    public static void LogVerboseMessageOnceLogsOnlyTheFirstMessage()
    {
        var mod = CreateMod();
        var first = UniqueMessage();
        var second = UniqueMessage();
        var hasLogged = false;

        WithPrefs(
            logVerbose: true,
            devMode: false,
            () =>
            {
                mod.LogVerboseMessageOnce(first, ref hasLogged);
                mod.LogVerboseMessageOnce(second, ref hasLogged);
            }
        );

        Expect.IsTrue(hasLogged);
        ExpectLoggedOnce($"[{mod.Content.Name}][VERBOSE]", first);
        Expect.IsEmpty(LoggedTexts(second));
    }

    [Test]
    public static void LoggerLogVerboseFollowsVerboseLoggingAndNotDevMode()
    {
        var enabled = UniqueMessage();
        var disabled = UniqueMessage();

        WithPrefs(logVerbose: true, devMode: false, () => Logger.LogVerbose(enabled));
        WithPrefs(logVerbose: false, devMode: true, () => Logger.LogVerbose(disabled));

        ExpectLoggedOnce("[ilyvion's Laboratory][VERBOSE]", enabled);
        Expect.IsEmpty(LoggedTexts(disabled));
    }
}
