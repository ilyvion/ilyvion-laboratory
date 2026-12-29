// AcknowledgedVersionMismatch.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.LaboratoryMod;

/// <summary>
/// A <see cref="VersionMismatch"/> the player doesn't want to be warned about again, as saved in the
/// settings. It no longer matches once either version changes.
/// </summary>
internal sealed class AcknowledgedVersionMismatch : IExposable
{
    internal string RequiringModName = "";
    internal string TargetModId = "";

    /// <summary>Only for showing to the player, since the mod may not be installed any more.</summary>
    internal string TargetModName = "";

    internal string Limit = "";
    internal string ActualVersion = "";
    internal bool IsTooNew;
    internal bool IsMissing;
    internal bool LoadsTooEarly;

    internal static AcknowledgedVersionMismatch From(VersionMismatch mismatch) =>
        new()
        {
            RequiringModName = mismatch.RequiringModName,
            TargetModId = mismatch.TargetMod.PackageId,
            TargetModName = mismatch.TargetMod.Name,
            Limit = mismatch.Limit.ToString(),
            ActualVersion = mismatch.ActualVersion,
            IsTooNew = mismatch.IsTooNew,
            IsMissing = mismatch.IsMissing,
            LoadsTooEarly = mismatch.LoadsTooEarly,
        };

    internal bool Matches(VersionMismatch mismatch) =>
        RequiringModName == mismatch.RequiringModName
        && TargetModId == mismatch.TargetMod.PackageId
        && Limit == mismatch.Limit.ToString()
        && ActualVersion == mismatch.ActualVersion
        && IsTooNew == mismatch.IsTooNew
        && IsMissing == mismatch.IsMissing
        && LoadsTooEarly == mismatch.LoadsTooEarly;

    internal bool IsValid => !TargetModId.NullOrEmpty() && !Limit.NullOrEmpty();

    internal string Description =>
        LoadsTooEarly
            ? LanguageData.VersionCheck.TurnedOff.LoadsTooEarly(RequiringModName, TargetModName)
        : IsMissing ? LanguageData.VersionCheck.TurnedOff.Missing(RequiringModName, TargetModName)
        : IsTooNew
            ? LanguageData.VersionCheck.TurnedOff.MaxVersion(
                RequiringModName,
                TargetModName,
                Limit,
                ActualVersion
            )
        : LanguageData.VersionCheck.TurnedOff.Requirement(
            RequiringModName,
            TargetModName,
            Limit,
            ActualVersion
        );

    public void ExposeData()
    {
        Scribe_Values.Look(ref RequiringModName, "requiringModName", "");
        Scribe_Values.Look(ref TargetModId, "targetModId", "");
        Scribe_Values.Look(ref TargetModName, "targetModName", "");
        Scribe_Values.Look(ref Limit, "limit", "");
        Scribe_Values.Look(ref ActualVersion, "actualVersion", "");
        Scribe_Values.Look(ref IsTooNew, "isTooNew", false);
        Scribe_Values.Look(ref IsMissing, "isMissing", false);
        Scribe_Values.Look(ref LoadsTooEarly, "loadsTooEarly", false);
    }
}
