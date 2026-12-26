// InvolvedPatches.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;

namespace ilyvion.Laboratory;

/// <summary>
/// The patches of other mods on the methods in the stack trace of an exception, any of which may
/// have caused it. Only keeps the methods, so that nothing else the exception refers to stays alive.
/// </summary>
/// <param name="exception">What was thrown.</param>
internal sealed class InvolvedPatches(Exception exception)
{
    private sealed record InvolvedPatch(string? ModName, string HarmonyId, string PatchedMethod);

    private readonly List<StackTrace> _stackTraces = StackTracesOf(exception);

    private List<InvolvedPatch>? _patches;

    /// <summary>
    /// Gives the name of the mod that has an assembly, if any. Tests substitute their own, since the
    /// default needs the game.
    /// </summary>
    internal static Func<Assembly, string?> NameOfMod { get; set; } = NameOfRunningMod;

    internal static void ResetNameOfMod() => NameOfMod = NameOfRunningMod;

    // Without a lambda: on Mono, one that uses a type of the game keeps the others in the class from
    // running in the unit tests.
    private static string? NameOfRunningMod(Assembly assembly)
    {
        foreach (var mod in LoadedModManager.RunningMods)
        {
            if (mod.assemblies.loadedAssemblies.Contains(assembly))
            {
                return mod.Name;
            }
        }
        return null;
    }

    /// <summary>
    /// Adds the patches to <paramref name="reportText"/>, the untranslated description of an event.
    /// </summary>
    /// <param name="reportText">The text to add to.</param>
    /// <param name="sources">
    /// The event's <see cref="DiagnosticEvent.Sources"/>. The patches of the mod it belongs to are
    /// left out.
    /// </param>
    internal string AddToReportText(string reportText, IReadOnlyList<Assembly> sources)
    {
        var patches = GetPatches(sources);
        return patches.Count == 0
            ? reportText
            : $"{reportText}\nPatches of other mods on the methods above, which may be involved:\n"
                + string.Join(
                    "\n",
                    patches.Select(patch =>
                        $"  {patch.ModName ?? "Unknown mod"} [{patch.HarmonyId}]: {patch.PatchedMethod}"
                    )
                );
    }

    /// <summary>
    /// Adds the names of the mods to <paramref name="displayText"/>, the translated description of
    /// an event.
    /// </summary>
    /// <param name="displayText">The text to add to.</param>
    /// <param name="sources">
    /// <inheritdoc cref="AddToReportText" path="/param[@name='sources']"/>
    /// </param>
    internal string AddToDisplayText(string displayText, IReadOnlyList<Assembly> sources)
    {
        var patches = GetPatches(sources);
        return patches.Count == 0
            ? displayText
            : $"{displayText}\n"
                + LanguageData.Diagnostics.InvolvedMods(
                    string.Join(
                        ", ",
                        patches.Select(patch => patch.ModName ?? patch.HarmonyId).Distinct()
                    )
                );
    }

    // Only looked up once somebody reads about the event, since a failure can happen every tick.
    private List<InvolvedPatch> GetPatches(IReadOnlyList<Assembly> sources) =>
        _patches ??= FindPatches(sources);

    private List<InvolvedPatch> FindPatches(IReadOnlyList<Assembly> sources)
    {
        var patches = _stackTraces
            .SelectMany(PatchedMethodsIn)
            .Distinct()
            .SelectMany(AppliedPatches.DescribePatchesOf)
            .ToList();
        if (patches.Count == 0)
        {
            return [];
        }

        var ownName = sources.Select(NameOfMod).FirstOrDefault(name => name != null);
        return
        [
            .. patches
                .Where(patch => patch.Assembly == null || !sources.Contains(patch.Assembly))
                .Select(patch => new InvolvedPatch(
                    patch.Assembly == null ? null : NameOfMod(patch.Assembly),
                    patch.HarmonyId,
                    patch.Text
                ))
                .Where(patch => patch.ModName == null || patch.ModName != ownName)
                .Distinct(),
        ];
    }

    private static List<StackTrace> StackTracesOf(Exception exception)
    {
        List<StackTrace> stackTraces = [];
        for (var e = exception; e != null; e = e.InnerException)
        {
            stackTraces.Add(new StackTrace(e, fNeedFileInfo: false));
        }
        return stackTraces;
    }

    private static IEnumerable<MethodBase> PatchedMethodsIn(StackTrace stackTrace)
    {
        for (var i = 0; i < stackTrace.FrameCount; i++)
        {
            // A method that is patched runs as a generated one, which has no type.
            if (
                stackTrace.GetFrame(i) is { } frame
                && Harmony.GetOriginalMethodFromStackframe(frame)
                    is { DeclaringType: not null } method
            )
            {
                yield return method;
            }
        }
    }
}
