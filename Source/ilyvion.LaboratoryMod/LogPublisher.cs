// LogPublisher.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using ilyvion.Laboratory;

namespace ilyvion.LaboratoryMod;

/// <summary>
/// Another mod that uploads the game's log and gives the player a link to it.
/// </summary>
/// <param name="ModName">The mod's name.</param>
/// <param name="ShowPrompt">Opens the mod's window that asks whether to upload the log.</param>
internal sealed record LogPublisher(string ModName, Action ShowPrompt)
{
    internal const string StandalonePackageId = "m00nl1ght.UnofficialUpdates.HugsLogPublisher";
    internal const string HugsLibPackageId = "UnlimitedHugs.HugsLib";

    private const string StandaloneAssemblyName = "HugsLogPublisher";
    private const string PromptMethod = "ShowPublishPrompt";

    // With both mods active, the standalone one replaces HugsLib's window with its own.
    private static readonly (
        string PackageId,
        Func<OtherModMembers, Action?> FindPrompt
    )[] _supportedMods =
    [
        (StandalonePackageId, FindStandalonePrompt),
        (HugsLibPackageId, FindHugsLibPrompt),
    ];

    /// <summary>
    /// The translation key of the name of the other mod's option to upload the log of the session
    /// before, which doesn't have the report, or <see langword="null"/> if it has no such option.
    /// </summary>
    internal string? PreviousLogOptionKey { get; init; }

    /// <summary>
    /// The translation key of the name of the other mod's option that hides its other options while it
    /// is on, or <see langword="null"/> if it isn't known.
    /// </summary>
    internal string? RecommendedSettingsOptionKey { get; init; }

    /// <summary>
    /// The translation key of the name of the other mod's option to upload more than
    /// <see cref="UploadedLogLimit.MaxLines"/> lines, or <see langword="null"/> if it isn't known.
    /// </summary>
    internal string? UnlimitedSizeOptionKey { get; init; }

    /// <summary>
    /// The translation key of the name of the other mod's option to upload to another service, for
    /// which the log is always cut off, or <see langword="null"/> if it has no such option.
    /// </summary>
    internal string? OtherServiceOptionKey { get; init; }

    /// <summary>
    /// The one to use, or <see langword="null"/> if no supported mod is active.
    /// </summary>
    internal static LogPublisher? Current { get; set; }

    /// <summary>
    /// Whether the game writes this session's log to the file that the other mod uploads. Without it,
    /// the other mod uploads the log of an earlier session. Tests substitute it.
    /// </summary>
    /// <remarks>
    /// On 1.7, the game writes no log file with the -NoFileLog argument, or after an error in writing
    /// it. Earlier versions have no such argument.
    /// </remarks>
    internal static Func<bool> IsLogFileWritten { get; set; } =
#if v1_7_OR_GREATER
        () => !Waylith.Logging.FileLog.Disabled;
#else
        () => true;
#endif

    /// <summary>
    /// Opens the log file of this session, or returns <see langword="null"/> if there is none. Tests
    /// substitute it.
    /// </summary>
    internal static Func<TextReader?> OpenLogFile { get; set; } =
        () => OpenShared(Application.consoleLogPath);

    /// <summary>
    /// Opens a file that the game may have open for writing, or returns <see langword="null"/> if it
    /// doesn't exist.
    /// </summary>
    internal static TextReader? OpenShared(string path) =>
        File.Exists(path)
            ? new StreamReader(
                new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete
                )
            )
            : null;

    /// <summary>
    /// Finds the first supported mod that is active and has the expected members. Only works after
    /// all mod classes have been created, since the standalone mod loads its assembly in its own.
    /// </summary>
    /// <param name="integrate">Calls <see cref="IlyvionMod.BindIntegration"/>.</param>
    internal static LogPublisher? Find(
        Func<string, Action<OtherModMembers>, ModIntegration> integrate
    )
    {
        foreach (var (packageId, findPrompt) in _supportedMods)
        {
            if (Utils.FindActiveMod(packageId) == null)
            {
                continue;
            }

            Action? showPrompt = null;
            var integration = integrate(packageId, members => showPrompt = findPrompt(members));
            if (integration.Status == ModIntegrationStatus.Active && showPrompt != null)
            {
                return packageId == StandalonePackageId
                    ? new(integration.ModName, showPrompt)
                    {
                        PreviousLogOptionKey = "HugsLogPublisher.usePreviousLog",
                        RecommendedSettingsOptionKey = "HugsLogPublisher.useRecommendedSettings",
                        UnlimitedSizeOptionKey = "HugsLogPublisher.unlimitedLogSize",
                        OtherServiceOptionKey = "HugsLogPublisher.alternativePlatform",
                    }
                    : new(integration.ModName, showPrompt)
                    {
                        RecommendedSettingsOptionKey = "HugsLib_logs_useRecommendedSettings",
                        UnlimitedSizeOptionKey = "HugsLib_logs_unlimitedLogSize",
                    };
            }
        }
        return null;
    }

    private static Action? FindStandalonePrompt(OtherModMembers members)
    {
        const string TypeName = "HugsLogPublisher.LogPublisher";

        // Other mods by the same author ship the assembly too. Only the newest copy is loaded, and
        // it counts as an assembly of the mod that it is from.
        var type =
            LoadedModManager
                .RunningModsListForReading.SelectMany(mod => mod.assemblies.loadedAssemblies)
                .FirstOrDefault(assembly => assembly.GetName().Name == StandaloneAssemblyName)
                ?.GetType(TypeName, throwOnError: false)
            ?? members.ExpectType(TypeName);
        var instance = members.ExpectField(type, "Instance");
        var prompt = members.ExpectMethod(type, PromptMethod, []);
        return instance == null || prompt == null
            ? null
            : () => prompt.Invoke(instance.GetValue(null), null);
    }

    private static Action? FindHugsLibPrompt(OtherModMembers members)
    {
        var controllerType = members.ExpectType("HugsLib.HugsLibController");
        var controller = members.ExpectProperty(controllerType, "Instance");
        var publisher = members.ExpectProperty(controllerType, "LogUploader");
        var prompt = members.ExpectMethod(publisher?.PropertyType, PromptMethod, []);
        return controller == null || publisher == null || prompt == null
            ? null
            : () => prompt.Invoke(publisher.GetValue(controller.GetValue(null)), null);
    }

    /// <summary>
    /// Adds a warning about the option of <see cref="PreviousLogOptionKey"/> to
    /// <paramref name="tooltip"/>, the tooltip of a button that shares a report, if the other mod has
    /// that option.
    /// </summary>
    internal string WithPreviousLogWarning(string tooltip) =>
        PreviousLogOptionKey is { } key && key.CanTranslate()
            ? tooltip
                + "\n\n"
                + LanguageData.Health.EarlierReports.Share.TipPreviousLog((string)key.Translate())
            : tooltip;

    /// <summary>
    /// Writes a health report to the game's log, which is all that the other mod uploads, and opens
    /// the other mod's window. If the log is so long that the other mod would leave out the report,
    /// the player has to confirm a warning first.
    /// </summary>
    internal void Share(string report) =>
        Share("The player shares this mod health report:", report);

    /// <summary>
    /// Like <see cref="Share(string)"/>, and says in the log that the report is from an earlier
    /// session, since the log is the current one's.
    /// </summary>
    internal void Share(EarlierHealthReport report)
    {
        var start = report
            .SessionStart.ToUniversalTime()
            .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        Share(
            "The player shares this mod health report from an EARLIER session of the game, which "
                + $"started at {start} UTC. The rest of this log is from the current session:",
            report.Text
        );
    }

    private void Share(string intro, string report)
    {
        var message = $"{intro}\n\n{report}";
        if (IsCutOff(message))
        {
            Verse.Find.WindowStack.Add(
                Dialog_MessageBox.CreateConfirmation(LongLogWarning(), () => LogAndPrompt(message))
            );
        }
        else
        {
            LogAndPrompt(message);
        }
    }

    private static bool IsCutOff(string message)
    {
        try
        {
            using var log = OpenLogFile();
            return log != null && UploadedLogLimit.CutsOff(message, log);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Without knowing the length, the button's tooltip still warns about long logs.
            IlyvionsLaboratoryMod._mod.LogException("Could not read the length of the log file", e);
            return false;
        }
    }

    /// <summary>
    /// Tells the player that the report would be left out, and which options prevent that, as far as
    /// their names are known.
    /// </summary>
    internal string LongLogWarning()
    {
        string warning = LanguageData.Health.Settings.Share.LongLog(
            ModName,
            UploadedLogLimit.MaxLines.ToString("N0", CultureInfo.CurrentCulture)
        );
        if (
            RecommendedSettingsOptionKey is { } recommended
            && recommended.CanTranslate()
            && UnlimitedSizeOptionKey is { } unlimited
            && unlimited.CanTranslate()
        )
        {
            warning +=
                "\n\n"
                + LanguageData.Health.Settings.Share.LongLogOptions(
                    (string)recommended.Translate(),
                    (string)unlimited.Translate()
                );
        }
        if (OtherServiceOptionKey is { } otherService && otherService.CanTranslate())
        {
            warning +=
                "\n\n"
                + LanguageData.Health.Settings.Share.LongLogOtherService(
                    (string)otherService.Translate()
                );
        }
        return warning;
    }

    private void LogAndPrompt(string message)
    {
        var mod = IlyvionsLaboratoryMod._mod;

        // The game stops logging after too many messages, until the count is reset.
        Log.ResetMessageCount();
        mod.LogMessage(message);
        try
        {
            ShowPrompt();
        }
#pragma warning disable CA1031 // Do not catch general exception types - other mods' methods can throw anything
        catch (Exception e)
#pragma warning restore CA1031
        {
            mod.LogException($"Could not open the window of {ModName} to upload the log", e);
            Messages.Message(
                LanguageData.Health.Settings.Share.Failed(ModName),
                MessageTypeDefOf.RejectInput,
                historical: false
            );
        }
    }
}
