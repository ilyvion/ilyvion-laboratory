// InvolvedPatches.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Collections.Concurrent;
using System.Diagnostics;

namespace ilyvion.Laboratory;

/// <summary>
/// The other mods with a method in the stack trace of an exception, and the patches of other mods on
/// the methods in it, any of which may have caused it. Only keeps the methods, so that nothing else
/// the exception refers to stays alive.
/// </summary>
/// <param name="exception">What was thrown.</param>
internal sealed class InvolvedPatches(Exception exception)
{
    private sealed record InvolvedPatch(
        string? ModName,
        string HarmonyId,
        string PatchedMethod,
        bool AlwaysReplaces
    );

    private sealed record InvolvedMod(string Name, string Method);

    private sealed record Involved(List<InvolvedMod> Mods, List<InvolvedPatch> Patches);

    // Other mods call these all the time, so that they are in a stack trace says nothing.
    private static readonly Assembly[] _libraries =
    [
        typeof(InvolvedPatches).Assembly,
        typeof(Harmony).Assembly,
    ];

    // Kept, since going through a long mod list for each method in a stack trace is slow. Errors can
    // be logged on any thread. Assemblies of no mod, such as the game's, are in it with null.
    private static readonly ConcurrentDictionary<Assembly, string?> _namesOfRunningMods = new();

    private readonly List<StackTrace> _stackTraces = StackTracesOf(exception);

    private Involved? _involved;

    /// <summary>
    /// Gives the name of the mod that has an assembly, if any. Tests substitute their own, since the
    /// default needs the game.
    /// </summary>
    internal static Func<Assembly, string?> NameOfMod { get; set; } = NameOfRunningMod;

    internal static void ResetNameOfMod() => NameOfMod = NameOfRunningMod;

    /// <summary>
    /// Forgets the names of the running mods, which the game is about to load again.
    /// </summary>
    internal static void ForgetNames() => _namesOfRunningMods.Clear();

    // Without a lambda: on Mono, one that uses a type of the game keeps the others in the class from
    // running in the unit tests.
    private static string? NameOfRunningMod(Assembly assembly)
    {
        // While the game loads, a mod may not have all of its assemblies yet.
        if (!PlayDataLoader.Loaded)
        {
            return FindNameOfRunningMod(assembly);
        }
        if (!_namesOfRunningMods.TryGetValue(assembly, out var name))
        {
            name = FindNameOfRunningMod(assembly);
            _namesOfRunningMods[assembly] = name;
        }
        return name;
    }

    private static string? FindNameOfRunningMod(Assembly assembly)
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
    /// Adds the mods and patches to <paramref name="reportText"/>, the untranslated description of
    /// an event.
    /// </summary>
    /// <param name="reportText">The text to add to.</param>
    /// <param name="sources">
    /// The event's <see cref="DiagnosticEvent.Sources"/>. The mod it belongs to is left out.
    /// </param>
    internal string AddToReportText(string reportText, IReadOnlyList<Assembly> sources)
    {
        var (mods, patches) = GetInvolved(sources);
        if (mods.Count > 0)
        {
            reportText +=
                "\nOther mods with methods above, which may be involved:\n"
                + string.Join("\n", mods.Select(mod => $"  {mod.Name}: {mod.Method}"));
        }
        if (patches.Count > 0)
        {
            reportText +=
                "\nPatches of other mods on the methods above, which may be involved:\n"
                + string.Join(
                    "\n",
                    patches.Select(patch =>
                        $"  {patch.ModName ?? "Unknown mod"} [{patch.HarmonyId}]: {patch.PatchedMethod}"
                    )
                );
        }
        return reportText;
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
        var (mods, patches) = GetInvolved(sources);
        VerbatimDetails details = new();
        if (mods.Count > 0)
        {
            var names = details.Add(string.Join(", ", mods.Select(mod => mod.Name)));
            displayText += "\n" + details.InsertInto(LanguageData.Diagnostics.ThrowingMods(names));
        }
        if (patches.Count > 0)
        {
            var names = details.Add(NamesOfPatchingMods(patches));
            displayText += "\n" + details.InsertInto(LanguageData.Diagnostics.InvolvedMods(names));
        }
        var replacing = patches.FindAll(patch => patch.AlwaysReplaces);
        if (replacing.Count > 0)
        {
            var names = details.Add(NamesOfPatchingMods(replacing));
            displayText += "\n" + details.InsertInto(LanguageData.Diagnostics.ReplacingMods(names));
        }
        return displayText;
    }

    /// <summary>
    /// Adds the names of the mods to <paramref name="logText"/>, which has
    /// <paramref name="exception"/> in it. Only the names, since the Harmony mod adds the patches to
    /// the stack trace. If they can't be found, the text stays as it is.
    /// </summary>
    /// <param name="logText">The text to add to.</param>
    /// <param name="exception">What was thrown.</param>
    /// <param name="source">An assembly of the mod that logs it. That mod is left out.</param>
    internal static string AddToLogText(string logText, Exception exception, Assembly source)
    {
        try
        {
            // Runs with every error, so it must not read the code of the prefixes.
            var (mods, patches) = new InvolvedPatches(exception).Find(
                [source],
                readPrefixes: false
            );
            var names = "";
            if (mods.Count > 0)
            {
                names +=
                    "\nOther mods with methods above, which may be involved: "
                    + string.Join(", ", mods.Select(mod => mod.Name));
            }
            if (patches.Count > 0)
            {
                names +=
                    "\nOther mods with patches on the methods above, which may be involved: "
                    + NamesOfPatchingMods(patches);
            }
            return logText + names;
        }
#pragma warning disable CA1031 // Do not catch general exception types - a problem with finding the names must not hide the exception
        catch (Exception)
        {
            return logText;
        }
#pragma warning restore CA1031
    }

    private static string NamesOfPatchingMods(List<InvolvedPatch> patches) =>
        string.Join(", ", patches.Select(patch => patch.ModName ?? patch.HarmonyId).Distinct());

    // Only looked up once somebody reads about the event, since a failure can happen every tick.
    private Involved GetInvolved(IReadOnlyList<Assembly> sources) =>
        _involved ??= Find(sources, readPrefixes: true);

    private Involved Find(IReadOnlyList<Assembly> sources, bool readPrefixes)
    {
        // From where the exception was thrown outwards.
        var methods = Enumerable.Reverse(_stackTraces).SelectMany(MethodsIn).Distinct().ToList();
        var ownName = sources.Select(NameOfMod).FirstOrDefault(name => name != null);
        return new Involved(
            FindMods(methods, sources, ownName),
            FindPatches(methods, sources, ownName, readPrefixes)
        );
    }

    private static List<InvolvedMod> FindMods(
        List<MethodBase> methods,
        IReadOnlyList<Assembly> sources,
        string? ownName
    )
    {
        List<InvolvedMod> mods = [];
        foreach (var method in methods)
        {
            var assembly = method.Module.Assembly;
            var name = NameOfMod(assembly);
            // What comes after the mod's own method only called it.
            if (sources.Contains(assembly) || (name != null && name == ownName))
            {
                break;
            }
            if (
                name != null
                && !_libraries.Contains(assembly)
                && !mods.Exists(mod => mod.Name == name)
            )
            {
                mods.Add(new InvolvedMod(name, AppliedPatches.NameOf(method)));
            }
        }
        return mods;
    }

    private static List<InvolvedPatch> FindPatches(
        List<MethodBase> methods,
        IReadOnlyList<Assembly> sources,
        string? ownName,
        bool readPrefixes
    ) =>
        [
            .. methods
                .SelectMany(method => AppliedPatches.DescribePatchesOf(method, readPrefixes))
                .Where(patch => patch.Assembly == null || !sources.Contains(patch.Assembly))
                .Select(patch => new InvolvedPatch(
                    patch.Assembly == null ? null : NameOfMod(patch.Assembly),
                    patch.HarmonyId,
                    patch.Text,
                    patch.AlwaysReplace
                ))
                .Where(patch => patch.ModName == null || patch.ModName != ownName)
                .Distinct(),
        ];

    private static List<StackTrace> StackTracesOf(Exception exception)
    {
        List<StackTrace> stackTraces = [];
        for (var e = exception; e != null; e = e.InnerException)
        {
            stackTraces.Add(new StackTrace(e, fNeedFileInfo: false));
        }
        return stackTraces;
    }

    private static IEnumerable<MethodBase> MethodsIn(StackTrace stackTrace)
    {
        for (var i = 0; i < stackTrace.FrameCount; i++)
        {
            // A method that is patched runs as a generated one, which has no type. On
            // 1.5 and 1.6, Harmony doesn't find a constructor that isn't patched.
            if (
                stackTrace.GetFrame(i) is { } frame
                && (Harmony.GetOriginalMethodFromStackframe(frame) ?? frame.GetMethod())
                    is { DeclaringType: not null } method
            )
            {
                yield return method;
            }
        }
    }
}
