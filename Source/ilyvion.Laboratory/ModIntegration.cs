// ModIntegration.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

namespace ilyvion.Laboratory;

/// <summary>
/// The state of a mod's integration with another mod.
/// </summary>
[SinceVersion(0, 35, 0)]
public enum ModIntegrationStatus
{
    /// <summary>
    /// The other mod isn't active, so nothing was looked up in it and no patches were applied.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    ModNotActive,

    /// <summary>
    /// The other mod is active, but older than the integration needs, so nothing was looked up in it
    /// and no patches were applied.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    ModTooOld,

    /// <summary>
    /// The other mod is active, everything the integration looks up in it was found, and all of the
    /// integration's patches were applied.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    Active,

    /// <summary>
    /// The other mod is active, but something the integration looks up in it wasn't found, or a
    /// patch couldn't be applied. None of the integration's patches are in place.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    Failed,
}

/// <summary>
/// The outcome of <see cref="IlyvionMod.PatchIntegration"/> or
/// <see cref="IlyvionMod.BindIntegration"/>.
/// </summary>
[SinceVersion(0, 35, 0)]
public sealed class ModIntegration
{
    internal ModIntegration(
        string packageId,
        string modName,
        ModIntegrationStatus status,
        Exception? failure = null
    )
    {
        PackageId = packageId;
        ModName = modName;
        Status = status;
        Failure = failure;
    }

    /// <summary>
    /// The other mod's package id.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    public string PackageId { get; }

    /// <summary>
    /// The other mod's name, or its package id if it isn't active.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    public string ModName { get; }

    /// <summary>
    /// Whether the integration is active, and if not, why.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    public ModIntegrationStatus Status { get; }

    /// <summary>
    /// What was thrown while looking up members or applying patches, when <see cref="Status"/> is
    /// <see cref="ModIntegrationStatus.Failed"/>.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    public Exception? Failure { get; }
}
