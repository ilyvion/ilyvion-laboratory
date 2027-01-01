// IlyvionsLaboratoryMod.cs
// Copyright (c) 2024–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory;

[assembly: InternalsVisibleTo("ilyvion.Laboratory.Tests")]

namespace ilyvion.LaboratoryMod;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Microsoft.Performance",
    "CA1812:AvoidUninstantiatedInternalClasses",
    Justification = "Class is instantiated via reflection"
)]
internal sealed class IlyvionsLaboratoryMod : IlyvionMod
{
#pragma warning disable CS8618 // Set to non-null before it matters.
    internal static IlyvionsLaboratoryMod _mod;
#pragma warning restore CS8618

    protected override bool HasSettings => true;

    internal IlyvionsLaboratorySettings Settings { get; }

    internal Harmony Harmony { get; }

    public IlyvionsLaboratoryMod(ModContentPack content)
        : base(content)
    {
        _mod = this;

#if !v1_7_OR_GREATER
        // RimWorld 1.7 binds injected fields itself, as soon as the mod assemblies have loaded.
        InjectedFieldShim.ProcessRunningMods();

        // Before other mods apply their patches, in constructors that run after this one.
        try
        {
            InfixShim.Install();
        }
        catch (Exception e)
        {
            LogException("Could not add support for infix patches to Harmony", e);
        }
#endif

        // Harmony.DEBUG = true;
        Harmony = PatchAll();
        Verse_FloatMenu_UpdateBaseColor.Apply(Harmony, new("Fading of submenus", LogError, 1));
        Verse_FloatMenuOption_SetSizeMode.Apply(
            Harmony,
            new("Size of dividers in menus", LogError, 1)
        );
        // Harmony.DEBUG = false;

        // Inject reverse patch method pointers where they are needed
        CustomStreamReaderScribeLoader.initLoadingWithCustomStreamReader =
            Verse_ScribeLoader_InitLoading_Reverse.InitLoadingWithCustomStreamReader;
        CustomStreamScribeSaver.initSavingWithCustomStream =
            Verse_ScribeSaver_InitSaving_Reverse.InitSavingWithCustomStream;

        QuitDetection.Start(LogError);
        SavedHealthReports.Start(LogError);
        // As early as possible, so that the log has the changes even if the game stops while loading.
        LastSavedMods.Start();

        UpdateNotifications.SaveSettings = WriteSettings;
        UpdateNotifications.TurnOffModUpdates = TurnOffModUpdates;

        Settings = GetSettings<IlyvionsLaboratorySettings>();
        if (!Settings.HasInitializedUpdateCutoff)
        {
            UpdateNotifications.CutoffDate = DateTime.Today;
            Settings.HasInitializedUpdateCutoff = true;
            WriteSettings();
        }
    }

    protected internal override void OnGameLoaded(Game game) => SavedModVersions.FindChanges();

    internal void FindLogPublisher() =>
        LogPublisher.Current = LogPublisher.Find(
            (packageId, bind) => BindIntegration(packageId, bind)
        );

    private void TurnOffModUpdates()
    {
        Settings.SetShowModUpdates(false);
        // The game only writes mod settings when their settings window closes.
        Settings.Write();
    }

    public override void DoSettingsWindowContents(Rect inRect)
    {
        base.DoSettingsWindowContents(inRect);
        Settings.DoWindowContents(inRect);
    }
}

/// <summary>
/// Applies the patches that depend on what other mods do in their constructors.
/// </summary>
[StaticConstructorOnStartup]
internal static class LatePatching
{
    static LatePatching()
    {
        // Harmony.DEBUG = true;
        CustomFontPatches.ApplyIfEnabled(IlyvionsLaboratoryMod._mod.Harmony);
        // Harmony.DEBUG = false;
    }
}

/// <summary>
/// Looks up members of other mods that are only there after those mods' constructors have run.
/// </summary>
[StaticConstructorOnStartup]
internal static class LateIntegrations
{
    static LateIntegrations()
    {
        IlyvionsLaboratoryMod._mod.FindLogPublisher();
    }
}

[StaticConstructorOnStartup]
internal static class ResourceLoading
{
    static ResourceLoading()
    {
        Laboratory.Resources.GraphDot = ContentFinder<Texture2D>.Get(
            "UI/Icons/ilyvion.Laboratory.GraphDot"
        );
        Laboratory.Resources.UpdateMarkAsRead = ContentFinder<Texture2D>.Get(
            "UI/Icons/Updates/MarkAsRead"
        );
        Laboratory.Resources.UpdateHyperlink = ContentFinder<Texture2D>.Get(
            "UI/Icons/Updates/Hyperlink"
        );
        Laboratory.Resources.AdmonitionNote = ContentFinder<Texture2D>.Get(
            "UI/Icons/Updates/Information"
        );
        Laboratory.Resources.AdmonitionTip = ContentFinder<Texture2D>.Get("UI/Icons/Updates/Tip");
        Laboratory.Resources.AdmonitionImportant = ContentFinder<Texture2D>.Get(
            "UI/Icons/Updates/Important"
        );
        Laboratory.Resources.AdmonitionWarning = ContentFinder<Texture2D>.Get(
            "UI/Icons/Updates/Warning"
        );
        Laboratory.Resources.AdmonitionCaution = ContentFinder<Texture2D>.Get(
            "UI/Icons/Updates/Caution"
        );
    }
}
