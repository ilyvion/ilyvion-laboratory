// RunningXmlPatches.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The XML patches of the running mods that failed, for the <see cref="HealthWindow"/> and the
/// copied health report.
/// </summary>
internal static class RunningXmlPatches
{
    /// <summary>
    /// The failed patches of all running mods, or <see langword="null"/> if the game hasn't applied
    /// the patches yet. Tests substitute their own.
    /// </summary>
    internal static IReadOnlyList<(
        ModContentPack Mod,
        FailedXmlPatchEvent Event
    )>? Failures { get; set; }

    /// <summary>
    /// Finds the failed patches. Only works between when the game has applied the patches and when
    /// it drops them.
    /// </summary>
    internal static void FindFailures() =>
        Failures = [
            .. LoadedModManager.RunningMods.SelectMany(mod =>
                mod.Patches.Where(patch => patch.neverSucceeded)
                    .Select(patch =>
                        (mod, new FailedXmlPatchEvent(Describe(patch), patch.sourceFile, []))
                    )
            ),
        ];

    // Has the class and, for most kinds, the XPath. A sequence also names the operation in it that
    // failed.
    private static string Describe(PatchOperation patch)
    {
        string? description = null;
        try
        {
            description = patch.ToString();
        }
#pragma warning disable CA1031 // Other mods' classes can throw anything.
        catch (Exception)
#pragma warning restore CA1031
        {
            // The class has to do.
        }
        return description ?? $"{patch.GetType()}";
    }
}

/// <summary>
/// An XML patch that found nothing to change, or otherwise failed.
/// </summary>
/// <param name="operation">The operation, as the game describes it in the log.</param>
/// <param name="file">The file that has the patch, if it is known.</param>
/// <param name="sources"><inheritdoc cref="DiagnosticEvent" path="/param[@name='sources']"/></param>
internal sealed class FailedXmlPatchEvent(
    string operation,
    string? file,
    IEnumerable<Assembly> sources
) : PatchProblemEvent($"apply XML patch {operation}", sources)
{
    private string FileLine => file.NullOrEmpty() ? "" : $"\n{file}";

    internal override HealthStatus Status => HealthStatus.Degraded;

    internal override string ReportText => $"XML patch operation {operation} failed{FileLine}";

    internal override string DisplayText
    {
        get
        {
            VerbatimDetails details = new();
            return details.InsertInto(LanguageData.Health.Patches.XmlFailed(details.Add(operation)))
                + FileLine;
        }
    }
}
