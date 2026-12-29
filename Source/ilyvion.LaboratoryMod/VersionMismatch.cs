// VersionMismatch.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// A mod that isn't active, whose version is older or newer than another mod's
/// <see cref="VersionCheckDef"/> accepts, or that another mod loads before although it needs it.
/// </summary>
/// <remarks>
/// <see cref="RequiringMod"/> is <see langword="null"/> if it isn't known which mod the def is from.
/// <see cref="Limit"/> is the oldest or, if <see cref="IsTooNew"/>, the newest accepted version. If
/// <see cref="IsMissing"/>, it is the oldest one, or the newest one if there is no oldest one, and
/// <see cref="ActualVersion"/> is empty. If <see cref="LoadsTooEarly"/>, <see cref="Limit"/> is 0.0
/// and <see cref="ActualVersion"/> is empty, since the problem isn't about versions.
/// </remarks>
internal sealed record VersionMismatch(
    string RequiringModName,
    ModMetaData? RequiringMod,
    CheckedMod TargetMod,
    Version Limit,
    string ActualVersion,
    bool IsTooNew
)
{
    /// <summary>Whether <see cref="TargetMod"/> isn't active.</summary>
    internal bool IsMissing => !TargetMod.IsActive;

    /// <summary>
    /// Whether <see cref="RequiringMod"/> loads before <see cref="TargetMod"/>, but should load after
    /// it.
    /// </summary>
    internal bool LoadsTooEarly { get; init; }
}
