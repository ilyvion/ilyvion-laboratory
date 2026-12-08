// IlyvionsLaboratorySettingsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.LaboratoryMod;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class IlyvionsLaboratorySettingsTests
{
    private const string ShowModUpdatesNode = "<showModUpdates>";

    /// <summary>
    /// Saves <paramref name="saveSettings"/>, then loads the result into fresh settings that see
    /// the Show Mod Updates mod as <paramref name="loadModActive"/>. Restores the
    /// <see cref="UpdateNotifications"/> state the settings write to.
    /// </summary>
    private static (IlyvionsLaboratorySettings Loaded, bool ShowModUpdates, string Xml) RoundTrip(
        IlyvionsLaboratorySettings saveSettings,
        bool loadModActive
    )
    {
        var originalShowModUpdates = UpdateNotifications.ShowModUpdates;
        var originalMarkedAsSeen = UpdateNotifications.MarkedAsSeen;
        var originalCutoffDate = UpdateNotifications.CutoffDate;
        try
        {
            byte[] saved;
            using (var memory = new MemoryStream())
            {
                CustomStreamScribeSaver.InitSaving(memory, "root");
                try
                {
                    saveSettings.ExposeData();
                    Scribe.saver.FinalizeSaving();
                }
                finally
                {
                    if (Scribe.mode != LoadSaveMode.Inactive)
                    {
                        Scribe.ForceStop();
                    }
                }
                saved = memory.ToArray();
            }

            var loaded = new IlyvionsLaboratorySettings { ShowModUpdatesModActive = loadModActive };
            try
            {
                using (var reader = new StreamReader(new MemoryStream(saved)))
                {
                    CustomStreamReaderScribeLoader.InitLoading(reader);
                }
                loaded.ExposeData();
                Scribe.loader.FinalizeLoading();
            }
            finally
            {
                if (Scribe.mode != LoadSaveMode.Inactive)
                {
                    Scribe.ForceStop();
                }
            }

            return (
                loaded,
                UpdateNotifications.ShowModUpdates,
                System.Text.Encoding.UTF8.GetString(saved)
            );
        }
        finally
        {
            UpdateNotifications.ShowModUpdates = originalShowModUpdates;
            UpdateNotifications.MarkedAsSeen = originalMarkedAsSeen;
            UpdateNotifications.CutoffDate = originalCutoffDate;
        }
    }

    private static ModMetaData FakeMod(string packageIdLowerCase, bool steamPostfix)
    {
        var mod = (ModMetaData)RuntimeHelpers.GetUninitializedObject(typeof(ModMetaData));
        mod.packageIdLowerCase = packageIdLowerCase;
        mod.appendPackageIdSteamPostfix = steamPostfix;
        return mod;
    }

    [Test]
    public static void RecognizesShowModUpdatesMod() =>
        Expect.IsTrue(
            IlyvionsLaboratorySettings.IsShowModUpdatesMod(
                FakeMod("mlie.showmodupdates", steamPostfix: false)
            )
        );

    [Test]
    public static void RecognizesShowModUpdatesModWithSteamPostfix()
    {
        var mod = FakeMod("mlie.showmodupdates", steamPostfix: true);

        Expect.AreEqual("mlie.showmodupdates_steam", mod.PackageId);
        Expect.IsTrue(IlyvionsLaboratorySettings.IsShowModUpdatesMod(mod));
    }

    [Test]
    public static void DoesNotRecognizeOtherMods() =>
        Expect.IsFalse(
            IlyvionsLaboratorySettings.IsShowModUpdatesMod(
                FakeMod("ilyvion.laboratory", steamPostfix: false)
            )
        );

    [Test]
    public static void DefaultsToShownWhenShowModUpdatesModIsInactive()
    {
        var (loaded, showModUpdates, _) = RoundTrip(
            new IlyvionsLaboratorySettings { ShowModUpdatesModActive = false },
            loadModActive: false
        );

        Expect.IsFalse(loaded.ShowModUpdatesOverride.HasValue);
        Expect.IsTrue(showModUpdates);
    }

    [Test]
    public static void DefaultsToHiddenWhenShowModUpdatesModIsActive()
    {
        var (loaded, showModUpdates, _) = RoundTrip(
            new IlyvionsLaboratorySettings { ShowModUpdatesModActive = true },
            loadModActive: true
        );

        Expect.IsFalse(loaded.ShowModUpdatesOverride.HasValue);
        Expect.IsFalse(showModUpdates);
    }

    [Test]
    public static void UntouchedSettingFollowsShowModUpdatesModBeingEnabledLater()
    {
        var (loaded, showModUpdates, xml) = RoundTrip(
            new IlyvionsLaboratorySettings { ShowModUpdatesModActive = false },
            loadModActive: true
        );

        Expect.IsFalse(xml.Contains(ShowModUpdatesNode, StringComparison.Ordinal));
        Expect.IsFalse(loaded.ShowModUpdatesOverride.HasValue);
        Expect.IsFalse(showModUpdates);
    }

    [Test]
    public static void UntouchedSettingFollowsShowModUpdatesModBeingDisabledLater()
    {
        var (loaded, showModUpdates, xml) = RoundTrip(
            new IlyvionsLaboratorySettings { ShowModUpdatesModActive = true },
            loadModActive: false
        );

        Expect.IsFalse(xml.Contains(ShowModUpdatesNode, StringComparison.Ordinal));
        Expect.IsFalse(loaded.ShowModUpdatesOverride.HasValue);
        Expect.IsTrue(showModUpdates);
    }

    [Test]
    public static void ExplicitlyEnabledStaysEnabledWhileShowModUpdatesModIsActive()
    {
        var (loaded, showModUpdates, _) = RoundTrip(
            new IlyvionsLaboratorySettings
            {
                ShowModUpdatesModActive = true,
                ShowModUpdatesOverride = true,
            },
            loadModActive: true
        );

        Expect.AreEqual(true, loaded.ShowModUpdatesOverride);
        Expect.IsTrue(showModUpdates);
    }

    [Test]
    public static void ExplicitlyEnabledSurvivesShowModUpdatesModBeingToggled()
    {
        var settings = new IlyvionsLaboratorySettings
        {
            ShowModUpdatesModActive = true,
            ShowModUpdatesOverride = true,
        };
        var (withoutMod, _, _) = RoundTrip(settings, loadModActive: false);
        var (loaded, showModUpdates, _) = RoundTrip(withoutMod, loadModActive: true);

        Expect.AreEqual(true, loaded.ShowModUpdatesOverride);
        Expect.IsTrue(showModUpdates);
    }

    [Test]
    public static void SetShowModUpdatesOffIsKeptWhenDefaultIsOn()
    {
        var originalShowModUpdates = UpdateNotifications.ShowModUpdates;
        IlyvionsLaboratorySettings settings;
        try
        {
            settings = new IlyvionsLaboratorySettings { ShowModUpdatesModActive = false };
            settings.SetShowModUpdates(false);
            Expect.IsFalse(UpdateNotifications.ShowModUpdates);
        }
        finally
        {
            UpdateNotifications.ShowModUpdates = originalShowModUpdates;
        }

        var (loaded, showModUpdates, _) = RoundTrip(settings, loadModActive: false);

        Expect.AreEqual(false, loaded.ShowModUpdatesOverride);
        Expect.IsFalse(showModUpdates);
    }

    [Test]
    public static void ExplicitlyDisabledSurvivesShowModUpdatesModBeingToggled()
    {
        var settings = new IlyvionsLaboratorySettings
        {
            ShowModUpdatesModActive = false,
            ShowModUpdatesOverride = false,
        };
        var (withMod, _, _) = RoundTrip(settings, loadModActive: true);
        var (loaded, showModUpdates, _) = RoundTrip(withMod, loadModActive: false);

        Expect.AreEqual(false, loaded.ShowModUpdatesOverride);
        Expect.IsFalse(showModUpdates);
    }
}
