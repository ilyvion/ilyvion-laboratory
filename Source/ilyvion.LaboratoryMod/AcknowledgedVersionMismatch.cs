// AcknowledgedVersionMismatch.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory;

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

    internal string Description
    {
        get
        {
            VerbatimDetails details = new();
            var requiringMod = details.Add(RequiringModName);
            var targetMod = details.Add(TargetModName);
            var actualVersion = details.Add(ActualVersion);
            return details.InsertInto(
                LoadsTooEarly
                    ? LanguageData.VersionCheck.TurnedOff.LoadsTooEarly(requiringMod, targetMod)
                : IsMissing ? LanguageData.VersionCheck.TurnedOff.Missing(requiringMod, targetMod)
                : IsTooNew
                    ? LanguageData.VersionCheck.TurnedOff.MaxVersion(
                        requiringMod,
                        targetMod,
                        Limit,
                        actualVersion
                    )
                : LanguageData.VersionCheck.TurnedOff.Requirement(
                    requiringMod,
                    targetMod,
                    Limit,
                    actualVersion
                )
            );
        }
    }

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
