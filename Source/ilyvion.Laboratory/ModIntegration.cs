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
    /// The other mod isn't active, so no patches were applied.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    ModNotActive,

    /// <summary>
    /// The other mod is active, but older than the integration needs, so no patches were applied.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    ModTooOld,

    /// <summary>
    /// The other mod is active and all of the integration's patches were applied.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    Active,

    /// <summary>
    /// The other mod is active, but a patch couldn't be applied, so the integration's patches
    /// were removed.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    Failed,
}

/// <summary>
/// The outcome of <see cref="IlyvionMod.PatchIntegration"/>.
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
    /// Whether the integration's patches are applied, and if not, why.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    public ModIntegrationStatus Status { get; }

    /// <summary>
    /// Why the patches couldn't be applied, when <see cref="Status"/> is
    /// <see cref="ModIntegrationStatus.Failed"/>.
    /// </summary>
    [SinceVersion(0, 35, 0)]
    public Exception? Failure { get; }
}
