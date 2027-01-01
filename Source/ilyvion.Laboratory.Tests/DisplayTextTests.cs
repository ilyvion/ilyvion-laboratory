// DisplayTextTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// The names and messages in the translated descriptions of problems. The game used to change them:
/// it capitalizes what comes after a colon or a line break in a translation with arguments, and
/// removes what is in angle brackets.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class DisplayTextTests
{
    private const string Name = "author: lowerCase.Name<Item>";
    private const string OtherName = "other: lowerCase.Other<Item>";
    private const string Detail =
        "lowerCase.Type: lowerCase.member is no List<Item>\nlowerCase.Second";

    private static readonly InvalidOperationException _exception = new(
        "lowerCase.Outer failed",
        new InvalidOperationException(Detail)
    );

    private static readonly string _messages = $"{_exception.Message}\n{Detail}";

    private sealed class Cache(bool isFailed) : IFailableCache
    {
        public bool IsFailed => isFailed;
    }

    private static void ExpectUnchanged(DiagnosticEvent problem, params string[] details)
    {
        var text = problem.DisplayText;
        foreach (var detail in details)
        {
            Expect.IsTrue(
                text.Contains(detail, StringComparison.Ordinal),
                $"{problem.GetType().Name} without '{detail}': {text}"
            );
        }
    }

    [Test]
    public static void PatchProblemsShowNamesAndMessagesUnchanged()
    {
        ExpectUnchanged(new TranspilerFallbackEvent(Name, Detail, null, []), Name, Detail);
        ExpectUnchanged(
            new TranspilerFallbackEvent(Name, Detail, OtherName, []),
            Name,
            Detail,
            OtherName
        );
        ExpectUnchanged(new SkippedPatchEvent(Name, [], []), Name);
        // The namespace of this class starts with a lower case letter.
        ExpectUnchanged(
            new SkippedPatchEvent(
                Name,
                [((Action)PatchProblemsShowNamesAndMessagesUnchanged).Method],
                []
            ),
            Name,
            $"{typeof(DisplayTextTests).FullName}."
        );
        ExpectUnchanged(
            new PatchAllFailedEvent(
                new PatchSet(typeof(DisplayTextTests).Assembly, "id"),
                _exception
            ),
            typeof(DisplayTextTests).Assembly.GetName().Name!,
            _messages
        );
        ExpectUnchanged(new FailedXmlPatchEvent(Detail, null, []), Detail);
    }

    [Test]
    public static void IntegrationProblemsShowNamesAndMessagesUnchanged()
    {
        ExpectUnchanged(new IntegrationFailedEvent("id", Name, _exception, []), Name, _messages);
        ExpectUnchanged(new IntegrationNotBoundEvent("id", Name, _exception, []), Name, _messages);
        ExpectUnchanged(new IntegrationTooOldEvent("id", Name, "1.2", "1.1", []), Name);
    }

    [Test]
    public static void FailuresWhilePlayingShowNamesAndMessagesUnchanged()
    {
        List<DiagnosticEvent> problems =
        [
            .. Enum.GetValues<CoroutinePart>()
                .Select(part => new CoroutineFailedEvent(Name, part, _exception, [])),
            .. Enum.GetValues<DelayedCallFailure>()
                .Select(failure => new DelayedCallFailedEvent(Name, failure, _exception, [])),
            .. Enum.GetValues<RecurringCallbackFailure>()
                .Select(failure => new RecurringCallbackFailedEvent(Name, failure, _exception, [])),
            new FeatureFailedEvent(Name, _exception, isTurnedOff: false, []),
            new FeatureFailedEvent(Name, _exception, isTurnedOff: true, []),
            new FeatureFailedEvent(Name, _exception, isTurnedOff: false, [], hasGuard: true),
            new CacheUpdateFailedEvent(new Cache(isFailed: true), Name, _exception, []),
            new CacheUpdateFailedEvent(new Cache(isFailed: false), Name, _exception, []),
        ];

        foreach (var problem in problems)
        {
            ExpectUnchanged(problem, Name, _messages);
        }
    }

    [Test]
    public static void ProblemsWithSavesAndInjectedFieldsShowNamesAndMessagesUnchanged()
    {
        ExpectUnchanged(
            new BackCompatFailedEvent((_, _, _) => null, typeof(object), OtherName, _exception),
            OtherName,
            _messages
        );
        var assembly = typeof(DisplayTextTests).Assembly;
        ExpectUnchanged(
            new InjectedFieldNotBoundEvent(Name, _exception, assembly),
            $"{Name}\n{_messages}"
        );
        ExpectUnchanged(
            new InjectedFieldScanSkippedEvent(Name, _exception, assembly),
            Name,
            _messages
        );
    }

    private const string VersionCheckKeys = "ilyvion.Laboratory.VersionCheck.";
    private const string Version = "beta: lowerCase";

    private static string Translated(string key, params NamedArgument[] args) =>
        HealthWindowTests.Translated(key, args);

    private static CheckedMod ActiveMod { get; } =
        new("id", OtherName, null, IsActive: true, Dependency: null);

    private static CheckedMod MissingMod { get; } = ActiveMod with { IsActive = false };

    private static CheckedMod InactiveMod =>
        MissingMod with
        {
            Installed = RunningLoadOrderTests.HarmonyMod.ModMetaData,
        };

    private static VersionMismatch Mismatch(CheckedMod targetMod, bool isTooNew = false) =>
        new(Name, null, targetMod, new Version(1, 2), Version, isTooNew);

    [Test]
    public static void TheWarningAboutOtherModsShowsNamesUnchanged()
    {
        VersionMismatchDialog dialog = new(
            [
                Mismatch(MissingMod),
                Mismatch(InactiveMod),
                Mismatch(ActiveMod) with
                {
                    LoadsTooEarly = true,
                },
                Mismatch(ActiveMod),
                Mismatch(ActiveMod, isTooNew: true),
            ],
            [],
            _ => { }
        );

        foreach (
            var key in new[]
            {
                "NotInstalled",
                "NotActive",
                "LoadsTooEarly",
                "Requirement",
                "MaxVersion",
            }
        )
        {
            var line = Translated(
                $"{VersionCheckKeys}Dialog.{key}",
                Name,
                OtherName,
                "1.2",
                Version
            );
            Expect.IsTrue(
                dialog.Text.Contains($"\n\t- {line}\n", StringComparison.Ordinal),
                $"{key}: {dialog.Text}"
            );
        }
    }

    [Test]
    public static void WarningsThatWereTurnedOffShowNamesUnchanged()
    {
        foreach (
            var (key, mismatch) in new[]
            {
                ("Missing", Mismatch(MissingMod)),
                ("LoadsTooEarly", Mismatch(ActiveMod) with { LoadsTooEarly = true }),
                ("Requirement", Mismatch(ActiveMod)),
                ("MaxVersion", Mismatch(ActiveMod, isTooNew: true)),
            }
        )
        {
            Expect.AreEqual(
                Translated($"{VersionCheckKeys}TurnedOff.{key}", Name, OtherName, "1.2", Version),
                AcknowledgedVersionMismatch.From(mismatch).Description
            );
        }
    }

    [Test]
    public static void VersionChecksShowNamesUnchanged()
    {
        var accepted = Translated(HealthWindowTests.HealthKeys + "Versions.Range.Min", "1.2");

        ExpectText("Accepted", Check(ActiveMod, Version, new Version(1, 2)).DisplayText);
        ExpectText("Unknown", Check(ActiveMod, null, null).DisplayText);
        ExpectText("Unreadable", Check(ActiveMod, Version, null).DisplayText);
        ExpectText("NotInstalled", MismatchText(MissingMod, isTooNew: false));
        ExpectText("NotActive", MismatchText(InactiveMod, isTooNew: false));
        ExpectText("TooOld", MismatchText(ActiveMod, isTooNew: false));
        ExpectText("TooNew", MismatchText(ActiveMod, isTooNew: true));

        static VersionCheckResult Check(CheckedMod mod, string? versionText, Version? version)
        {
            return new(Name, null, mod, versionText, version, new Version(1, 2), null);
        }

        static string MismatchText(CheckedMod mod, bool isTooNew)
        {
            return Check(mod, Version, null).DisplayTextOf(Mismatch(mod, isTooNew));
        }

        void ExpectText(string key, string text)
        {
            Expect.AreEqual(
                Translated(
                    $"{HealthWindowTests.HealthKeys}Versions.{key}",
                    Name,
                    OtherName,
                    accepted,
                    Version
                ),
                text
            );
        }
    }

    [TestCase(false, "TooEarly")]
    [TestCase(true, "CodeNotLoaded")]
    public static void LoadOrderProblemsShowNamesUnchanged(bool hasUnloadedAssemblies, string key)
    {
        using var restorer = HealthWindowTests.PinState();
        var mod = RunningLoadOrderTests.HarmonyMod;
        restorer.Set(() => mod.nameInt, v => mod.nameInt = v, Name);

        Expect.AreEqual(
            Translated(
                $"{HealthWindowTests.HealthKeys}LoadOrder.{key}",
                Name,
                HealthWindowTests.Laboratory.Name
            ),
            new LoadedTooEarlyEvent(new LoadedTooEarly(mod, hasUnloadedAssemblies)).DisplayText
        );
    }

    private static IEnumerator ExpectDrawnForTheLaboratory(params string[] expected)
    {
        HealthWindow window = new();
        window.Select(all: false, HealthWindowTests.Laboratory);

        yield return HealthWindowTests.Draw(window);

        foreach (var text in expected)
        {
            Expect.IsTrue(
                HealthWindowTests._labels.Contains(text),
                $"'{text}' in:\n{string.Join("\n", HealthWindowTests._labels)}"
            );
        }
    }

    [Test]
    public static IEnumerator IntegrationsShowNamesUnchanged()
    {
        using var restorer = HealthWindowTests.PinState();
        foreach (
            var status in new[] { ModIntegrationStatus.Active, ModIntegrationStatus.ModNotActive }
        )
        {
            DiagnosticsRegistry.Current.Record(
                new IntegrationResult(
                    typeof(DisplayTextTests).Assembly,
                    new ModIntegration(OtherName, Name, status),
                    null
                )
            );
        }

        yield return ExpectDrawnForTheLaboratory(
            Translated(HealthWindowTests.HealthKeys + "Patches.IntegrationActive", Name),
            Translated(HealthWindowTests.HealthKeys + "Patches.IntegrationNotNeeded", OtherName)
        );
    }

    private sealed class Dummy;

    [Test]
    public static IEnumerator ConversionsInTheSaveShowNamesUnchanged()
    {
        const string tabKeys = HealthWindowTests.HealthKeys + "BackCompat.";
        using var restorer = HealthWindowTests.PinState();
        var packageId = HealthWindowTests.Laboratory.PackageId;
        var conversions = BackCompatConversions.Current;
        conversions.BeginLoading();
        conversions.Record(Name, new TypeReplacement(typeof(Dummy), packageId));
        conversions.Record(
            typeof(ThingDef),
            Name,
            new DefMigration(OtherName, Exists: true, IsRemoved: false, packageId)
        );
        conversions.Record(
            typeof(ThingDef),
            OtherName,
            new DefMigration(Name, Exists: false, IsRemoved: true, packageId)
        );
        conversions.EndLoading();

        yield return ExpectDrawnForTheLaboratory(
            Translated(tabKeys + "Replaced", Name, typeof(Dummy).FullName, 1),
            Translated(tabKeys + "DefReplaced", Name, nameof(ThingDef), OtherName, 1),
            Translated(tabKeys + "DefDropped", OtherName, nameof(ThingDef), 1)
        );
    }
}
