// SavedModVersions.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory;
using Steamworks;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Saves the versions of the active mods with the game, and compares them with the running ones when
/// the save is loaded.
/// </summary>
internal sealed class SavedModVersions : IExposable
{
    /// <summary>
    /// What the save being loaded has, or <see langword="null"/> if it has no versions.
    /// </summary>
    private static SavedModVersions? _loaded;

    private string? _gameVersion;
    private List<SavedMod>? _mods;

    /// <summary>
    /// The changes since the save of the current game was written, or <see langword="null"/> if the
    /// game wasn't loaded from one. Saving the game doesn't change them.
    /// </summary>
    [field: ClearOnGameEnd]
    internal static ChangesSinceSave? Changes { get; set; }

    /// <summary>
    /// The active mods. The game only loads them when it starts, so they are only read once. Tests
    /// substitute their own.
    /// </summary>
    internal static IReadOnlyList<ModSnapshot> RunningMods
    {
        get => field ??= [.. LoadedModManager.RunningMods.Select(Snapshot)];
        set;
    }

    private static ModSnapshot Snapshot(ModContentPack mod)
    {
        var described = RunningHealthReport.Describe(mod);
        var (workshopId, website) = mod.IsOfficialMod ? default : PagesOf(mod.ModMetaData);
        return new(
            described.Name,
            described.PackageId,
            described.Version,
            mod.IsOfficialMod ? null : ModWriteTime.Of(mod.RootDir),
            mod.IsOfficialMod,
            workshopId,
            website
        );
    }

    /// <summary>
    /// What <see cref="ModSnapshot.WorkshopId"/> and <see cref="ModSnapshot.Website"/> are for
    /// <paramref name="mod"/>.
    /// </summary>
    internal static (long? WorkshopId, string? Website) PagesOf(ModMetaData? mod)
    {
        if (mod == null)
        {
            return default;
        }
        var workshopId = mod.GetPublishedFileId();
        return (
            workshopId == PublishedFileId_t.Invalid ? null : (long)workshopId.m_PublishedFileId,
            string.IsNullOrWhiteSpace(mod.Url) ? null : mod.Url
        );
    }

    /// <summary>
    /// Writes the versions to the game being saved, or reads them from the one being loaded.
    /// </summary>
    internal static void ExposeWithGame()
    {
        var versions = Scribe.mode == LoadSaveMode.Saving ? new SavedModVersions() : null;
        Scribe_Deep.Look(ref versions, "ilyvion.Laboratory.SavedModVersions");
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            _loaded = versions;
        }
    }

    /// <summary>
    /// Compares the versions in the save that was just loaded with the running ones.
    /// </summary>
    internal static void FindChanges()
    {
        var loaded = _loaded;
        _loaded = null;
        Changes = (loaded ?? new SavedModVersions()).ChangesUntilNow();
    }

    /// <summary>Compares these versions with the running ones.</summary>
    internal ChangesSinceSave ChangesUntilNow() =>
        ChangesSinceSave.Find(
            _gameVersion,
            _mods?.Where(mod => mod != null).Select(mod => mod.Snapshot).ToList(),
            VersionControl.CurrentVersionStringWithRev,
            RunningMods
        );

    public void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            _gameVersion = VersionControl.CurrentVersionStringWithRev;
            _mods = [.. RunningMods.Select(mod => new SavedMod(mod))];
        }
        Scribe_Values.Look(ref _gameVersion, "gameVersion");
        Scribe_Collections.Look(ref _mods, "mods", LookMode.Deep);
    }

    private sealed class SavedMod : IExposable
    {
        internal ModSnapshot Snapshot { get; private set; } = new("", "", null, null);

        // Used when loading.
        public SavedMod() { }

        internal SavedMod(ModSnapshot snapshot)
        {
            Snapshot = snapshot;
        }

        public void ExposeData()
        {
            var name = Snapshot.Name;
            var packageId = Snapshot.PackageId;
            var version = Snapshot.Version;
            var writeTime = Snapshot.WriteTime ?? 0L;
            var workshopId = Snapshot.WorkshopId ?? 0L;
            var website = Snapshot.Website;
            Scribe_Values.Look(ref name, "name", "");
            Scribe_Values.Look(ref packageId, "packageId", "");
            Scribe_Values.Look(ref version, "version");
            Scribe_Values.Look(ref writeTime, "writeTime");
            Scribe_Values.Look(ref workshopId, "workshopId");
            Scribe_Values.Look(ref website, "website");
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                Snapshot = new(
                    name,
                    packageId,
                    version,
                    writeTime == 0L ? null : writeTime,
                    WorkshopId: workshopId == 0L ? null : workshopId,
                    Website: website
                );
            }
        }
    }
}
