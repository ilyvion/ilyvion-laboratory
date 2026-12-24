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

    internal static AcknowledgedVersionMismatch From(VersionMismatch mismatch) =>
        new()
        {
            RequiringModName = mismatch.RequiringModName,
            TargetModId = mismatch.TargetMod.PackageIdNonUnique,
            TargetModName = mismatch.TargetMod.Name,
            Limit = mismatch.Limit.ToString(),
            ActualVersion = mismatch.ActualVersion,
            IsTooNew = mismatch.IsTooNew,
        };

    internal bool Matches(VersionMismatch mismatch) =>
        RequiringModName == mismatch.RequiringModName
        && TargetModId == mismatch.TargetMod.PackageIdNonUnique
        && Limit == mismatch.Limit.ToString()
        && ActualVersion == mismatch.ActualVersion
        && IsTooNew == mismatch.IsTooNew;

    internal bool IsValid => !TargetModId.NullOrEmpty() && !Limit.NullOrEmpty();

    internal string Description =>
        IsTooNew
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
    }
}
