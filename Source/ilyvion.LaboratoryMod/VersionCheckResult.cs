// VersionCheckResult.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// The installed version of a mod, compared with the versions that another mod's
/// <see cref="VersionCheckDef"/>s accept.
/// </summary>
/// <param name="RequiringModName">The name that the defs give the mod they are for.</param>
/// <param name="RequiringMod">
/// The mod that has the defs, or <see langword="null"/> if it isn't known.
/// </param>
/// <param name="TargetMod">The mod whose version is checked. It may not be active.</param>
/// <param name="InstalledVersionText">
/// The installed version as the mod gives it, or <see langword="null"/> if it isn't known or the mod
/// isn't active.
/// </param>
/// <param name="InstalledVersion">
/// The installed version, or <see langword="null"/> if it isn't known, can't be parsed or the mod
/// isn't active.
/// </param>
/// <param name="MinVersion">
/// The oldest accepted version, if there is one. This or <paramref name="MaxVersion"/> is set.
/// </param>
/// <param name="MaxVersion">The newest accepted version, if there is one.</param>
internal sealed record VersionCheckResult(
    string RequiringModName,
    ModContentPack? RequiringMod,
    CheckedMod TargetMod,
    string? InstalledVersionText,
    Version? InstalledVersion,
    Version? MinVersion,
    Version? MaxVersion
)
{
    private bool IsTooOld =>
        InstalledVersion != null
        && MinVersion != null
        && VersionCheck.IsOlderThanRequired(InstalledVersion, MinVersion);

    private bool IsTooNew =>
        InstalledVersion != null
        && MaxVersion != null
        && VersionCheck.IsNewerThanMax(InstalledVersion, MaxVersion);

    /// <summary>
    /// What is wrong with the checked mod: that it isn't active, or the limits that its version
    /// breaks. Empty if the version is accepted, and if it couldn't be compared.
    /// </summary>
    internal IEnumerable<VersionMismatch> Mismatches
    {
        get
        {
            if (!TargetMod.IsActive)
            {
                yield return Mismatch((MinVersion ?? MaxVersion)!, isTooNew: false);
            }
            if (IsTooOld)
            {
                yield return Mismatch(MinVersion!, isTooNew: false);
            }
            if (IsTooNew)
            {
                yield return Mismatch(MaxVersion!, isTooNew: true);
            }
        }
    }

    private VersionMismatch Mismatch(Version limit, bool isTooNew) =>
        new(
            RequiringModName,
            RequiringMod?.ModMetaData,
            TargetMod,
            limit,
            InstalledVersionText ?? "",
            isTooNew
        );

    /// <summary>
    /// The results of <paramref name="defs"/>, with one for each pair of mods, which has the
    /// strictest limits.
    /// </summary>
    /// <param name="defs">The defs to check.</param>
    /// <param name="logWarning">
    /// Is told about versions that can't be compared, and about several defs that ask for different
    /// versions than the installed one of the same mod.
    /// </param>
    internal static List<VersionCheckResult> FindAll(
        IEnumerable<VersionCheckDef> defs,
        Action<string> logWarning
    )
    {
        var results = new Dictionary<(string ModName, string TargetModId), VersionCheckResult>();
        foreach (var def in defs)
        {
            if (Check(def, logWarning) is not { } result)
            {
                continue;
            }
            var key = (result.RequiringModName, result.TargetMod.PackageId);
            results[key] = results.TryGetValue(key, out var existing)
                ? existing.CombineWith(result, logWarning)
                : result;
        }
        return [.. results.Values];
    }

    private static VersionCheckResult? Check(VersionCheckDef def, Action<string> logWarning)
    {
        var maxVersion = def.ParsedMaxVersion;
        if (def.modName == null || (!def.HasRequiredVersion && maxVersion == null))
        {
            return null;
        }
        if (CheckedMod.Find(def) is not { } targetMod)
        {
            return null;
        }
        if (def.optional && !targetMod.IsActive)
        {
            return null;
        }

        Version? version = null;
        string? versionText = null;
        if (
            targetMod is { IsActive: true, Installed: { } activeMod }
            && !VersionCheck.TryGetVersionOf(activeMod, out version, out versionText)
        )
        {
#if v1_3
            logWarning(
                $"VersionCheckDef '{def.defName}' (from '{def.modName}') checks the version of "
                    + $"mod '{def.modId}', but checking the version of another mod isn't supported "
                    + "on RimWorld 1.3; skipping this version check."
            );
#else
            logWarning(
                $"VersionCheckDef '{def.defName}' (from '{def.modName}') checks the version "
                    + $"of mod '{def.modId}', but that mod's version ('{versionText}') "
                    + "isn't a parseable version; skipping this version check."
            );
#endif
        }

        return new VersionCheckResult(
            def.modName,
            def.modContentPack,
            targetMod,
            versionText,
            version,
            def.HasRequiredVersion ? def.RequiredVersion : null,
            maxVersion
        );
    }

    private VersionCheckResult CombineWith(VersionCheckResult other, Action<string> logWarning)
    {
        if (IsTooOld && other.IsTooOld)
        {
            WarnAboutDuplicate("highest requested version");
        }
        if (IsTooNew && other.IsTooNew)
        {
            WarnAboutDuplicate("lowest maximum version");
        }
        return this with
        {
            MinVersion = VersionCheck.StrictestMin(MinVersion, other.MinVersion),
            MaxVersion = VersionCheck.StrictestMax(MaxVersion, other.MaxVersion),
        };

        void WarnAboutDuplicate(string kept)
        {
            logWarning(
                $"Multiple VersionCheckDefs present for mod '{RequiringModName}' that check the "
                    + $"version of mod '{TargetMod.PackageId}'; keeping the {kept}."
            );
        }
    }

    /// <summary>
    /// The untranslated description of a check without <see cref="Mismatches"/>, for mod authors to
    /// read.
    /// </summary>
    internal string ReportText =>
        $"{ReportRequirement}: "
        + (
            InstalledVersion != null ? $"{InstalledVersionText} is installed, OK"
            : InstalledVersionText.NullOrEmpty() ? "not checked, the installed version isn't known"
            : $"not checked, the installed version '{InstalledVersionText}' can't be read"
        );

    /// <summary>
    /// The untranslated description of <paramref name="mismatch"/>, one of the
    /// <see cref="Mismatches"/>.
    /// </summary>
    internal string ReportTextOf(VersionMismatch mismatch) =>
        $"{ReportRequirement}: "
        + (
            mismatch.IsMissing
                ? TargetMod.Installed == null
                    ? "not installed"
                    : "installed, but not active"
                : $"{InstalledVersionText} is installed, too {(mismatch.IsTooNew ? "new" : "old")}"
        );

    private string ReportRequirement =>
        $"{RequiringModName} works with {TargetMod.Name} ({TargetMod.PackageId}) "
        + (
            MaxVersion == null ? $"{MinVersion} and newer"
            : MinVersion == null ? $"{MaxVersion} and older"
            : $"{MinVersion} to {MaxVersion}"
        );

    /// <summary>
    /// The translated description of a check without <see cref="Mismatches"/>.
    /// </summary>
    internal string DisplayText
    {
        get
        {
            VerbatimDetails details = new();
            var requiringMod = details.Add(RequiringModName);
            var targetMod = details.Add(TargetMod.Name);
            var installed = details.Add(InstalledVersionText);
            return details.InsertInto(
                InstalledVersion != null
                    ? LanguageData.Health.Versions.Accepted(
                        requiringMod,
                        targetMod,
                        AcceptedVersions,
                        installed
                    )
                : InstalledVersionText.NullOrEmpty()
                    ? LanguageData.Health.Versions.Unknown(
                        requiringMod,
                        targetMod,
                        AcceptedVersions
                    )
                : LanguageData.Health.Versions.Unreadable(
                    requiringMod,
                    targetMod,
                    AcceptedVersions,
                    installed
                )
            );
        }
    }

    /// <summary>
    /// The translated description of <paramref name="mismatch"/>, one of the
    /// <see cref="Mismatches"/>.
    /// </summary>
    internal string DisplayTextOf(VersionMismatch mismatch)
    {
        VerbatimDetails details = new();
        var requiringMod = details.Add(RequiringModName);
        var targetMod = details.Add(TargetMod.Name);
        var installed = details.Add(InstalledVersionText);
        return details.InsertInto(
            mismatch.IsMissing && TargetMod.Installed == null
                ? LanguageData.Health.Versions.NotInstalled(
                    requiringMod,
                    targetMod,
                    AcceptedVersions
                )
            : mismatch.IsMissing
                ? LanguageData.Health.Versions.NotActive(requiringMod, targetMod, AcceptedVersions)
            : mismatch.IsTooNew
                ? LanguageData.Health.Versions.TooNew(
                    requiringMod,
                    targetMod,
                    AcceptedVersions,
                    installed
                )
            : LanguageData.Health.Versions.TooOld(
                requiringMod,
                targetMod,
                AcceptedVersions,
                installed
            )
        );
    }

    private string AcceptedVersions =>
        MaxVersion == null ? LanguageData.Health.Versions.Range.Min($"{MinVersion}")
        : MinVersion == null ? LanguageData.Health.Versions.Range.Max($"{MaxVersion}")
        : LanguageData.Health.Versions.Range.MinMax($"{MinVersion}", $"{MaxVersion}");
}
