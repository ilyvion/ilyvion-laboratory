// DiagnosticEvent.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory;

/// <summary>
/// Something that went wrong in a mod, recorded in the <see cref="DiagnosticsRegistry"/>. Each
/// kind of problem has its own subclass.
/// </summary>
/// <param name="subject">
/// What the event is about. Events of one kind with the same subject, sources and
/// <paramref name="code"/> report the same problem.
/// </param>
/// <param name="sources">
/// The assemblies the event may come from, the likeliest first. The mod it belongs to is the first
/// one that has one of them.
/// </param>
/// <param name="code">
/// The method or generated type that <paramref name="subject"/> names, if any, since different ones
/// can have the same name, such as the lambdas in a method.
/// </param>
internal abstract class DiagnosticEvent(
    string subject,
    IEnumerable<Assembly> sources,
    MemberInfo? code = null
)
{
    internal string Subject { get; } = subject;

    // The same for all instantiations of generic code. A method without a type is generated at run
    // time, maybe anew for each event, and has no token.
    private readonly (Module Module, int Token)? _code = code
        is null
            or MethodBase { DeclaringType: null }
        ? null
        : (code.Module, code.MetadataToken);

    /// <summary>
    /// The place of the problem among those with the same subject, from 1. Set by the registry.
    /// </summary>
    internal int Number { get; set; } = 1;

    /// <summary>
    /// Adds <see cref="Number"/> to <paramref name="name"/>, unless it is the first. Text for the log
    /// needs the event to be recorded before, since that is when it gets its number.
    /// </summary>
    internal string Numbered(string name) => Number == 1 ? name : $"{name} #{Number}";

    internal IReadOnlyList<Assembly> Sources { get; } = [.. sources.Distinct()];

    /// <summary>
    /// How badly the problem affects the mod.
    /// </summary>
    internal abstract HealthStatus Status { get; }

    /// <summary>
    /// The untranslated description, for mod authors to read.
    /// </summary>
    internal abstract string ReportText { get; }

    /// <summary>
    /// The translated description. Only available once translations are loaded.
    /// </summary>
    internal abstract string DisplayText { get; }

    internal bool ReportsSameProblemAs(DiagnosticEvent other) =>
        HasSameSubjectAs(other) && _code == other._code;

    /// <summary>
    /// Whether the events look like the same problem, apart from their <see cref="Number"/>.
    /// </summary>
    internal bool HasSameSubjectAs(DiagnosticEvent other) =>
        GetType() == other.GetType()
        && Subject == other.Subject
        && Sources.SequenceEqual(other.Sources);

    /// <summary>
    /// Takes over what has to be kept of <paramref name="earlier"/>, an event about the same problem
    /// that this one is about to take the place of.
    /// </summary>
    internal virtual void Continue(DiagnosticEvent earlier) { }

    /// <summary>
    /// The assemblies that <paramref name="callback"/>, which a mod passed to the library, can come
    /// from: that of the object it is called on, such as the mod whose <c>LogError</c> it is, and
    /// that of its method. Leaves out the library itself.
    /// </summary>
    internal static IEnumerable<Assembly> SourcesOf(Delegate callback)
    {
        Assembly?[] candidates =
        [
            callback.Target?.GetType().Assembly,
            callback.Method.DeclaringType?.Assembly,
        ];
        return candidates.OfType<Assembly>().Where(a => a != typeof(DiagnosticEvent).Assembly);
    }
}

/// <summary>
/// A patch that a mod could not apply.
/// </summary>
/// <param name="target">What is being patched, including the verb.</param>
/// <param name="sources"><inheritdoc cref="DiagnosticEvent" path="/param[@name='sources']"/></param>
internal abstract class PatchProblemEvent(string target, IEnumerable<Assembly> sources)
    : DiagnosticEvent(target, sources);

/// <summary>
/// A transpiler that found other instructions than it expects, so its changes were not made.
/// </summary>
/// <param name="target">What is being patched, including the verb.</param>
/// <param name="detail">What didn't match.</param>
/// <param name="unavailableFeature">
/// What can't be used without the patch, or <see langword="null"/> if the original method runs
/// unchanged.
/// </param>
/// <param name="sources"><inheritdoc cref="DiagnosticEvent" path="/param[@name='sources']"/></param>
internal sealed class TranspilerFallbackEvent(
    string target,
    string detail,
    string? unavailableFeature,
    IEnumerable<Assembly> sources
) : PatchProblemEvent(target, sources)
{
    internal override HealthStatus Status =>
        unavailableFeature == null ? HealthStatus.Degraded : HealthStatus.Broken;

    internal string LogText => $"Could not {Subject}, IL does not match expectations: {detail}";

    internal override string ReportText =>
        unavailableFeature == null ? LogText : $"{LogText} {unavailableFeature} is unavailable.";

    internal override string DisplayText
    {
        get
        {
            VerbatimDetails details = new();
            return details.InsertInto(
                unavailableFeature == null
                    ? LanguageData.Diagnostics.TranspilerFallback(
                        details.Add(Subject),
                        details.Add(detail)
                    )
                    : LanguageData.Diagnostics.FeatureUnavailable(
                        details.Add(Subject),
                        details.Add(detail),
                        details.Add(unavailableFeature)
                    )
            );
        }
    }
}

/// <summary>
/// A patch that was skipped because it didn't find exactly one method to patch.
/// </summary>
/// <param name="target">What is being patched, including the verb.</param>
/// <param name="methods">The methods found.</param>
/// <param name="sources"><inheritdoc cref="DiagnosticEvent" path="/param[@name='sources']"/></param>
internal sealed class SkippedPatchEvent(
    string target,
    IReadOnlyCollection<MethodBase> methods,
    IEnumerable<Assembly> sources
) : PatchProblemEvent(target, sources)
{
    internal override HealthStatus Status => HealthStatus.Degraded;

    private readonly int _count = methods.Count;

    private readonly string _names = string.Join(
        ", ",
        methods.Select(m =>
            m.DeclaringType is { } type
                ? $"{ReadableNameExtensions.GetFullTypeName(type)}.{m.Name}"
                : m.Name
        )
    );

    internal override string ReportText =>
        $"Could not {Subject}, expected exactly one target method but found {_count}"
        + (_count == 0 ? "" : $": {_names}");

    internal override string DisplayText
    {
        get
        {
            VerbatimDetails details = new();
            return details.InsertInto(
                _count == 0
                    ? LanguageData.Diagnostics.SkippedPatch.NoMethod(details.Add(Subject))
                    : LanguageData.Diagnostics.SkippedPatch.SeveralMethods(
                        details.Add(Subject),
                        _count,
                        details.Add(_names)
                    )
            );
        }
    }
}

/// <summary>
/// A call to <see cref="IlyvionMod.PatchAll"/> that threw an exception, so some or all of the mod's
/// patches are missing.
/// </summary>
/// <param name="patches">The patches that were being applied.</param>
/// <param name="exception">What was thrown.</param>
internal sealed class PatchAllFailedEvent(PatchSet patches, Exception exception)
    : PatchProblemEvent(
        $"apply the patches in {patches.Assembly.GetName().Name} as {patches.HarmonyId}",
        [patches.Assembly]
    )
{
    internal override HealthStatus Status => HealthStatus.Broken;

    internal override string ReportText => $"Could not {Subject}:\n{ExceptionText.Of(exception)}";

    internal override string DisplayText
    {
        get
        {
            VerbatimDetails details = new();
            return details.InsertInto(
                LanguageData.Diagnostics.PatchAllFailed(
                    details.Add(patches.Assembly.GetName().Name),
                    details.Add(MessagesOf(exception))
                )
            );
        }
    }

    /// <summary>
    /// The messages of <paramref name="exception"/> and the ones inside it. Harmony wraps the
    /// exceptions of patches in its own, which only name the patched method.
    /// </summary>
    internal static string MessagesOf(Exception exception)
    {
        List<string> messages = [];
        for (var e = exception; e != null; e = e.InnerException)
        {
            messages.Add(e.Message);
        }
        return string.Join("\n", messages.Distinct());
    }
}

/// <summary>
/// An integration with another mod that was turned off because its patches could not be applied.
/// </summary>
/// <param name="packageId">The other mod's package id.</param>
/// <param name="modName">The other mod's name.</param>
/// <param name="exception">What was thrown.</param>
/// <param name="sources"><inheritdoc cref="DiagnosticEvent" path="/param[@name='sources']"/></param>
internal sealed class IntegrationFailedEvent(
    string packageId,
    string modName,
    Exception exception,
    IEnumerable<Assembly> sources
) : PatchProblemEvent($"integrate with {packageId}", sources)
{
    internal override HealthStatus Status => HealthStatus.Degraded;

    internal override string ReportText =>
        $"Integration with {modName} ({packageId}) is disabled, its patches could not be applied:\n"
        + ExceptionText.Of(exception);

    internal override string DisplayText
    {
        get
        {
            VerbatimDetails details = new();
            return details.InsertInto(
                LanguageData.Diagnostics.Integration.Failed(
                    details.Add(modName),
                    details.Add(PatchAllFailedEvent.MessagesOf(exception))
                )
            );
        }
    }
}

/// <summary>
/// An integration with another mod that was turned off because a type or member that it looks up in
/// that mod doesn't exist, or because the lookup failed in another way.
/// </summary>
/// <param name="packageId">The other mod's package id.</param>
/// <param name="modName">The other mod's name.</param>
/// <param name="exception">What was thrown. Its message names what is missing.</param>
/// <param name="sources"><inheritdoc cref="DiagnosticEvent" path="/param[@name='sources']"/></param>
internal sealed class IntegrationNotBoundEvent(
    string packageId,
    string modName,
    Exception exception,
    IEnumerable<Assembly> sources
) : PatchProblemEvent($"integrate with {packageId}", sources)
{
    internal override HealthStatus Status => HealthStatus.Degraded;

    internal override string ReportText =>
        $"Integration with {modName} ({packageId}) is disabled, it did not find what it needs in "
        + $"the mod:\n{ExceptionText.Of(exception)}";

    internal override string DisplayText
    {
        get
        {
            VerbatimDetails details = new();
            return details.InsertInto(
                LanguageData.Diagnostics.Integration.NotBound(
                    details.Add(modName),
                    details.Add(PatchAllFailedEvent.MessagesOf(exception))
                )
            );
        }
    }
}

/// <summary>
/// An integration with another mod that was skipped because the installed version of that mod is too
/// old.
/// </summary>
/// <param name="packageId">The other mod's package id.</param>
/// <param name="modName">The other mod's name.</param>
/// <param name="minVersion">The oldest version the integration works with.</param>
/// <param name="installedVersion">The version that is installed.</param>
/// <param name="sources"><inheritdoc cref="DiagnosticEvent" path="/param[@name='sources']"/></param>
internal sealed class IntegrationTooOldEvent(
    string packageId,
    string modName,
    string minVersion,
    string installedVersion,
    IEnumerable<Assembly> sources
) : PatchProblemEvent($"integrate with {packageId}", sources)
{
    internal override HealthStatus Status => HealthStatus.Degraded;

    internal override string ReportText =>
        $"Integration with {modName} ({packageId}) is skipped, it needs at least version "
        + $"{minVersion} of the mod, but {installedVersion} is installed";

    internal override string DisplayText
    {
        get
        {
            VerbatimDetails details = new();
            return details.InsertInto(
                LanguageData.Diagnostics.Integration.TooOld(
                    details.Add(modName),
                    details.Add(minVersion),
                    details.Add(installedVersion)
                )
            );
        }
    }
}
