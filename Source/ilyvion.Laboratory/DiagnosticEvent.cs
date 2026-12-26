// DiagnosticEvent.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// Something that went wrong in a mod, recorded in the <see cref="DiagnosticsRegistry"/>. Each
/// kind of problem has its own subclass.
/// </summary>
/// <param name="subject">
/// What the event is about. Events of one kind with the same subject and sources report the same
/// problem.
/// </param>
/// <param name="sources">
/// The assemblies the event may come from, the likeliest first. The mod it belongs to is the first
/// one that has one of them.
/// </param>
internal abstract class DiagnosticEvent(string subject, IEnumerable<Assembly> sources)
{
    internal string Subject { get; } = subject;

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
        GetType() == other.GetType()
        && Subject == other.Subject
        && Sources.SequenceEqual(other.Sources);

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

    internal override string DisplayText =>
        unavailableFeature == null
            ? LanguageData.Diagnostics.TranspilerFallback(Subject, detail)
            : LanguageData.Diagnostics.FeatureUnavailable(Subject, detail, unavailableFeature);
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
        methods.Select(m => $"{m.DeclaringType?.FullDescription()}.{m.Name}")
    );

    internal override string ReportText =>
        $"Could not {Subject}, expected exactly one target method but found {_count}"
        + (_count == 0 ? "" : $": {_names}");

    internal override string DisplayText =>
        _count == 0
            ? LanguageData.Diagnostics.SkippedPatch.NoMethod(Subject)
            : LanguageData.Diagnostics.SkippedPatch.SeveralMethods(Subject, _count, _names);
}
