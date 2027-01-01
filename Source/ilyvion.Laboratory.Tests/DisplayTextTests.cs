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
}
