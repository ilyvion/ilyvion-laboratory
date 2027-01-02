// IlyvionMod.cs
// Copyright (c) 2024–2027 Alexander Krivács Schrøder

using System.Diagnostics;

[assembly: InternalsVisibleTo("ilyvion.LaboratoryMod")]
[assembly: InternalsVisibleTo("ilyvion.Laboratory.BridgeTools")]
[assembly: InternalsVisibleTo("ilyvion.Laboratory.Tests")]
[assembly: InternalsVisibleTo("ilyvion.Laboratory.UnitTests")]
[assembly: InternalsVisibleTo("ilyvion.LaboratoryMod.TabulaRasa")]
[assembly: InternalsVisibleTo("ilyvion.LaboratoryMod.TabulaRasa.Tests")]

namespace ilyvion.Laboratory;

[SinceVersion(0, 2, 0)]
[method: SinceVersion(0, 2, 0)]
public abstract class IlyvionMod(ModContentPack content) : Mod(content)
{
    [SinceVersion(0, 2, 0)]
    protected virtual bool HasSettings => false;

    public override string SettingsCategory() => HasSettings ? Content.Name : "";

    /// <summary>
    /// Draws the page of the mod's <see cref="DeclaredSettings"/>, if it has loaded such settings
    /// with <see cref="Mod.GetSettings{T}"/>; otherwise nothing.
    /// </summary>
    public override void DoSettingsWindowContents(Rect inRect)
    {
        base.DoSettingsWindowContents(inRect);
        (modSettings as DeclaredSettings)?.DrawPage(inRect);
    }

    /// <summary>
    /// Applies every Harmony patch in the assembly that declares this mod class.
    /// </summary>
    /// <param name="harmonyId">The Harmony id to patch with; defaults to the mod's package id.</param>
    /// <returns>The <see cref="Harmony"/> instance that applied the patches.</returns>
    [SinceVersion(0, 27, 0)]
    protected Harmony PatchAll(string? harmonyId = null)
    {
        var harmony = new Harmony(harmonyId ?? Content.PackageId);
        var patches = new PatchSet(GetType().Assembly, harmony.Id);
        DiagnosticsRegistry.Current.Record(patches);
        try
        {
            harmony.PatchAll(patches.Assembly);
        }
        catch (Exception e)
        {
            DiagnosticsRegistry.Current.Record(new PatchAllFailedEvent(patches, e));
            throw;
        }
        return harmony;
    }

    private readonly List<ModIntegration> _integrations = [];

    /// <summary>
    /// The outcome of each call to <see cref="PatchIntegration"/> and
    /// <see cref="BindIntegration"/>, in call order.
    /// </summary>
    internal IReadOnlyList<ModIntegration> Integrations => _integrations;

    /// <summary>
    /// Applies every Harmony patch in an integration's assembly if the mod it integrates with is
    /// active and new enough, and logs the outcome. If a patch can't be applied, logs the error and
    /// removes the integration's other patches, without throwing.
    /// </summary>
    /// <param name="packageId">
    /// The package id of the mod to integrate with, in any casing and without a <c>_steam</c>
    /// postfix.
    /// </param>
    /// <param name="minVersion">
    /// The oldest version of the other mod the integration works with; <see langword="null"/> for
    /// any. A pre-release counts as the version it precedes. The patches are also applied if the
    /// other mod's version isn't known, which on RimWorld 1.3 is so for every mod except ilyvion's
    /// Laboratory.
    /// </param>
    /// <param name="assembly">
    /// The assembly with the patches; defaults to the one that declares this mod class.
    /// </param>
    /// <param name="harmonyId">
    /// The Harmony id to patch with; defaults to the assembly's name. Use an id that nothing else
    /// patches with: a failure removes every patch applied with it.
    /// </param>
    /// <returns>Whether the integration is active, and if not, why.</returns>
    [SinceVersion(0, 35, 0)]
    protected ModIntegration PatchIntegration(
        string packageId,
        Version? minVersion = null,
        Assembly? assembly = null,
        string? harmonyId = null
    )
    {
        ArgumentNullException.ThrowIfNull(packageId);

        assembly ??= GetType().Assembly;
        return Integrate(packageId, minVersion, bind: null, PatchSetOf(assembly, harmonyId));
    }

    /// <summary>
    /// Looks up types and members of another mod by name if that mod is active and new enough, and
    /// logs the outcome. If one of them doesn't exist, logs what is missing and turns off only this
    /// integration, without throwing.
    /// </summary>
    /// <example>
    /// <code>
    /// var integration = BindIntegration(
    ///     "author.othermod",
    ///     members =&gt;
    ///     {
    ///         var type = members.ExpectType("OtherMod.Trader");
    ///         _priceMethod = members.ExpectMethod(type, "PriceOf");
    ///         _stockField = members.ExpectField(type, "stock");
    ///     }
    /// );
    /// </code>
    /// </example>
    /// <param name="packageId">
    /// <inheritdoc cref="PatchIntegration" path="/param[@name='packageId']"/>
    /// </param>
    /// <param name="bind">
    /// Looks up the members and stores them. Not called if the other mod isn't active or is too old.
    /// The integration is turned off if it throws any exception, or if one of the <c>Expect</c>
    /// methods of <see cref="OtherModMembers"/> didn't find something, all of which is then reported
    /// together. What it stored stays, so only use it if the integration's status is
    /// <see cref="ModIntegrationStatus.Active"/>.
    /// </param>
    /// <param name="minVersion">
    /// The oldest version of the other mod the integration works with; <see langword="null"/> for
    /// any. A pre-release counts as the version it precedes. The members are also looked up if the
    /// other mod's version isn't known, which on RimWorld 1.3 is so for every mod except ilyvion's
    /// Laboratory.
    /// </param>
    /// <param name="patchAssembly">
    /// An assembly whose Harmony patches are all applied after <paramref name="bind"/> has
    /// succeeded, so that they can use what it stored, such as in <c>TargetMethod</c>. If one can't
    /// be applied, the others are removed, as with <see cref="PatchIntegration"/>. If
    /// <see langword="null"/>, no patches are applied.
    /// </param>
    /// <param name="harmonyId">
    /// The Harmony id to patch with; defaults to the name of <paramref name="patchAssembly"/>. Use
    /// an id that nothing else patches with: a failure removes every patch applied with it.
    /// </param>
    /// <returns>Whether the integration is active, and if not, why.</returns>
    [SinceVersion(0, 38, 0)]
    protected ModIntegration BindIntegration(
        string packageId,
        Action<OtherModMembers> bind,
        Version? minVersion = null,
        Assembly? patchAssembly = null,
        string? harmonyId = null
    )
    {
        ArgumentNullException.ThrowIfNull(packageId);
        ArgumentNullException.ThrowIfNull(bind);

        return Integrate(
            packageId,
            minVersion,
            bind,
            patchAssembly == null ? null : PatchSetOf(patchAssembly, harmonyId)
        );
    }

    private static PatchSet PatchSetOf(Assembly assembly, string? harmonyId) =>
        new(assembly, harmonyId ?? assembly.GetName().Name ?? "");

    private ModIntegration Integrate(
        string packageId,
        Version? minVersion,
        Action<OtherModMembers>? bind,
        PatchSet? patches
    )
    {
        var integration = ApplyIntegration(packageId, minVersion, bind, patches);
        _integrations.Add(integration);
        DiagnosticsRegistry.Current.Record(
            new IntegrationResult(GetType().Assembly, integration, patches)
        );
        return integration;
    }

    private ModIntegration ApplyIntegration(
        string packageId,
        Version? minVersion,
        Action<OtherModMembers>? bind,
        PatchSet? patches
    )
    {
        Assembly[] sources =
            patches == null ? [GetType().Assembly] : [GetType().Assembly, patches.Assembly];

        if (Utils.FindActiveMod(packageId) is not { } mod)
        {
            LogMessage($"Integration with {packageId}: skipped, the mod isn't active");
            return new(packageId, packageId, ModIntegrationStatus.ModNotActive);
        }

        if (minVersion != null)
        {
            if (!VersionCheck.TryGetVersionOf(mod, out var version, out var versionText))
            {
                LogMessage(
                    $"Integration with {mod.Name}: can't check that the mod is at least version "
                        + $"{minVersion}, its version isn't known"
                );
            }
            else if (VersionCheck.IsOlderThanRequired(version, minVersion))
            {
                LogWarning(
                    $"Integration with {mod.Name}: skipped, it needs at least version {minVersion} "
                        + $"of the mod, but {versionText} is installed"
                );
                DiagnosticsRegistry.Current.Record(
                    new IntegrationTooOldEvent(
                        packageId,
                        mod.Name,
                        minVersion.ToString(),
                        versionText,
                        sources
                    )
                );
                return new(packageId, mod.Name, ModIntegrationStatus.ModTooOld);
            }
        }

        try
        {
            if (bind != null)
            {
                new OtherModMembers(mod.Name, AssembliesOf(mod)).Bind(bind);
            }
        }
#pragma warning disable CA1031 // Do not catch general exception types - a broken integration must not break the rest of the mod
        catch (Exception e)
        {
            LogException(
                $"Integration with {mod.Name}: disabled, it did not find what it needs in the mod",
                e
            );
            DiagnosticsRegistry.Current.Record(
                new IntegrationNotBoundEvent(packageId, mod.Name, e, sources)
            );
            return new(packageId, mod.Name, ModIntegrationStatus.Failed, e);
        }
#pragma warning restore CA1031

        if (
            patches != null
            && ApplyIntegrationPatches(packageId, mod.Name, patches, sources) is { } failure
        )
        {
            return new(packageId, mod.Name, ModIntegrationStatus.Failed, failure);
        }

        LogMessage($"Integration with {mod.Name}: active");
        return new(packageId, mod.Name, ModIntegrationStatus.Active);
    }

    private static List<Assembly> AssembliesOf(ModMetaData mod) =>
        LoadedModManager
            .RunningModsListForReading.FirstOrDefault(content =>
                string.Equals(content.PackageId, mod.PackageId, StringComparison.OrdinalIgnoreCase)
            )
            ?.assemblies.loadedAssemblies
        ?? [];

    /// <returns>
    /// Why the patches couldn't be applied, or <see langword="null"/> if they were.
    /// </returns>
    private Exception? ApplyIntegrationPatches(
        string packageId,
        string modName,
        PatchSet patches,
        Assembly[] sources
    )
    {
        var harmony = new Harmony(patches.HarmonyId);
        try
        {
            harmony.PatchAll(patches.Assembly);
        }
#pragma warning disable CA1031 // Do not catch general exception types - a broken integration must not break the rest of the mod
        catch (Exception e)
        {
            LogException(
                $"Integration with {modName}: disabled, its patches could not be applied",
                e
            );
            DiagnosticsRegistry.Current.Record(
                new IntegrationFailedEvent(packageId, modName, e, sources)
            );
            RemovePatches(harmony, modName);
            return e;
        }
#pragma warning restore CA1031

        return null;
    }

    private void RemovePatches(Harmony harmony, string modName)
    {
        try
        {
            // Before RimWorld 1.7, UnpatchAll also removes the patches that other Harmony ids have
            // made with the same patch methods.
            foreach (var original in harmony.GetPatchedMethods().ToList())
            {
                harmony.Unpatch(original, HarmonyPatchType.All, harmony.Id);
            }
        }
#pragma warning disable CA1031 // Do not catch general exception types - a broken integration must not break the rest of the mod
        catch (Exception e)
        {
            LogException($"Integration with {modName}: some patches could not be removed", e);
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Loads the mod's settings once the game has finished its current long event. Settings read
    /// for the first time while a save is loading fail, because the Scribe can only load one
    /// thing at a time.
    /// </summary>
    /// <typeparam name="T">The mod's settings class.</typeparam>
    [SinceVersion(0, 27, 0)]
    protected void LoadSettingsWhenFinished<T>()
        where T : ModSettings, new() =>
        LongEventHandler.ExecuteWhenFinished(() => GetSettings<T>());

    /// <summary><inheritdoc cref="GameLifecycle.NewGameStarted" path="/summary"/></summary>
    /// <remarks>
    /// <see cref="GameLifecycle"/> describes the thread this runs on and what happens to exceptions.
    /// </remarks>
    /// <param name="game">The new game.</param>
    [SinceVersion(0, 37, 0)]
    protected internal virtual void OnNewGameStarted(Game game) { }

    /// <summary><inheritdoc cref="GameLifecycle.GameLoaded" path="/summary"/></summary>
    /// <remarks><inheritdoc cref="OnNewGameStarted" path="/remarks"/></remarks>
    /// <param name="game">The loaded game.</param>
    [SinceVersion(0, 37, 0)]
    protected internal virtual void OnGameLoaded(Game game) { }

    /// <summary><inheritdoc cref="GameLifecycle.GameEnding" path="/summary"/></summary>
    /// <remarks><inheritdoc cref="OnNewGameStarted" path="/remarks"/></remarks>
    /// <param name="game">The game that the player leaves.</param>
    [SinceVersion(0, 37, 0)]
    protected internal virtual void OnGameEnding(Game game) { }

    /// <summary><inheritdoc cref="GameLifecycle.MainMenuReached" path="/summary"/></summary>
    /// <remarks><inheritdoc cref="OnNewGameStarted" path="/remarks"/></remarks>
    [SinceVersion(0, 37, 0)]
    protected internal virtual void OnMainMenuReached() { }

    /// <summary><inheritdoc cref="GameLifecycle.MapReady" path="/summary"/></summary>
    /// <remarks><inheritdoc cref="OnNewGameStarted" path="/remarks"/></remarks>
    /// <param name="map">The map.</param>
    [SinceVersion(0, 37, 0)]
    protected internal virtual void OnMapReady(Map map) { }

    /// <summary><inheritdoc cref="GameLifecycle.MapRemoved" path="/summary"/></summary>
    /// <remarks><inheritdoc cref="OnNewGameStarted" path="/remarks"/></remarks>
    /// <param name="map">The removed map.</param>
    [SinceVersion(0, 37, 0)]
    protected internal virtual void OnMapRemoved(Map map) { }

    /// <summary><inheritdoc cref="GameLifecycle.Quitting" path="/summary"/></summary>
    /// <remarks><inheritdoc cref="GameLifecycle.Quitting" path="/remarks"/></remarks>
    /// <example><inheritdoc cref="GameLifecycle.Quitting" path="/example"/></example>
    [SinceVersion(0, 39, 0)]
    protected internal virtual void OnQuitting() { }

    /// <summary>
    /// Measures how long a piece of code takes, such as a patch, something that runs every tick, or
    /// a part of a window. The mod health window and the copied health report show the average times
    /// and the longest run for each label.
    /// </summary>
    /// <remarks>
    /// It only measures while the mod health window is open. Only code on the main thread is
    /// measured. The time includes that of scopes inside this one, but the total of the mod counts
    /// it only once.
    /// <para>
    /// The window and the report name the labels of code that ran on another thread, and of scopes
    /// that were never disposed. The time of such a scope is missing from the times of its label and
    /// the total of the mod.
    /// </para>
    /// <para>
    /// While the window is closed, a call costs about 2 to 3 ns on RimWorld 1.7 and 15 ns on 1.6, so
    /// 10,000 calls in a tick cost about 0.03 and 0.15 ms. While it is open, a call costs about 60 ns
    /// on 1.7 and 130 ns on 1.6. About 20 and 50 ns of that are in the time shown for the code
    /// itself, and all of it is in the time of the scopes around it: 1,000 short scopes inside
    /// another one make that one look about 0.06 and 0.13 ms slower. These are measurements from one
    /// computer.
    /// </para>
    /// <para>
    /// The first run of a piece of code can be the longest because the code is compiled then. Close
    /// the window and open it again to measure without it.
    /// </para>
    /// <para>
    /// On RimWorld 1.7 and later, the code is also shown in the game's own frame profiler while that
    /// is recording, as the mod's name followed by the label. That one can also show other threads.
    /// While it records, a call costs about 30 ns more.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// private static void Postfix()
    /// {
    ///     using var _ = MyMod.Instance.Profile("CanReserve patch");
    ///     …
    /// }
    /// </code>
    /// </example>
    /// <param name="label">
    /// The name to show for the code. Code with the same label is counted together. Use a constant
    /// text, since a text that is put together for each call costs time even when nothing is
    /// measured.
    /// </param>
    /// <returns>The scope, which measures until it is disposed.</returns>
    [SinceVersion(0, 39, 0)]
    public ProfilerScope Profile(string label)
    {
        ArgumentNullException.ThrowIfNull(label);

#if v1_7_OR_GREATER
        // First, so that the meter doesn't measure what the frame profiler does.
        var isInFrameProfiler = FrameProfilerLabels.TryEnter(label);
        return new ProfilerScope(BeginMetered(label), isInFrameProfiler);
#else
        return BeginMetered(label);
#endif
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ProfilerScope BeginMetered(string label) =>
        ProfilerMeter.Current is { } meter ? meter.Begin(ProfiledAssembly, label) : default;

    // Kept, since looking it up takes longer than the rest of a scope before 1.7.
    private Assembly ProfiledAssembly => field ??= GetType().Assembly;

#if v1_7_OR_GREATER
    private FrameProfilerLabels FrameProfilerLabels =>
        field ??= new FrameProfilerLabels(Content.Name);
#endif

    [SinceVersion(0, 2, 0)]
    public virtual void LogMessage(string msg) => Log.Message($"[{Content.Name}] {msg}");

    // A lambda capturing a parameter allocates its closure on entry to the method declaring it, so
    // the capture is kept out of the methods that check whether logging is on.
    private static Func<string> ProducerOf(string msg) => () => msg;

    [SinceVersion(0, 2, 0)]
    public virtual void LogDevMessage(string msg)
    {
        if (Prefs.DevMode)
        {
            LogDevMessage(ProducerOf(msg));
        }
    }

    [SinceVersion(0, 20, 0)]
    public virtual void LogDevMessage(Func<string> produceMsg)
    {
        if (Prefs.DevMode)
        {
            ArgumentNullException.ThrowIfNull(produceMsg);

            Log.Message($"[{Content.Name}][DEV] {produceMsg()}");
        }
    }

    /// <summary>
    /// Logs a message only when the player has turned on RimWorld's verbose logging
    /// (<see cref="Prefs.LogVerbose"/>).
    /// </summary>
    [SinceVersion(0, 30, 0)]
    public virtual void LogVerboseMessage(string msg)
    {
        if (Prefs.LogVerbose)
        {
            LogVerboseMessage(ProducerOf(msg));
        }
    }

    /// <summary>
    /// Logs a message only when the player has turned on RimWorld's verbose logging
    /// (<see cref="Prefs.LogVerbose"/>).
    /// </summary>
    /// <param name="produceMsg">Builds the message; only called when it will be logged.</param>
    [SinceVersion(0, 30, 0)]
    public virtual void LogVerboseMessage(Func<string> produceMsg)
    {
        if (Prefs.LogVerbose)
        {
            ArgumentNullException.ThrowIfNull(produceMsg);

            Log.Message($"[{Content.Name}][VERBOSE] {produceMsg()}");
        }
    }

    [SinceVersion(0, 3, 0)]
    [Conditional("DEBUG")]
    public virtual void LogDebug(string message) => LogDevMessage(message);

    [Conditional("DEBUG")]
    [SinceVersion(0, 20, 0)]
    public virtual void LogDebug(Func<string> produceMsg) => LogDevMessage(produceMsg);

    [SinceVersion(0, 2, 0)]
    public virtual void LogWarning(string msg) => Log.Warning($"[{Content.Name}] {msg}");

    [SinceVersion(0, 2, 0)]
    public virtual void LogError(string msg) => Log.Error($"[{Content.Name}] {msg}");

    /// <summary>
    /// Logs an exception as an error, with the names of the other mods that may be involved: those
    /// with a method in its stack trace that this mod called, and those with a patch on a method in
    /// it.
    /// </summary>
    /// <remarks>
    /// For code that can fail every tick, use <see cref="LogExceptionThrottled"/> or
    /// <see cref="LogExceptionOnce"/>, which only do the work below when they log something.
    /// <para>
    /// The names are looked up each time, which takes less than 0.1 ms. The patches on a method are
    /// kept until they change. The Harmony mod adds the patches to the text of the exception, which
    /// takes about 0.2 ms on RimWorld 1.7 and 0.7 ms on 1.6 for each method that is patched. Logging
    /// an error takes about 0.3 to 1.3 ms by itself. These are measurements from one computer.
    /// </para>
    /// <para>
    /// Once the game has stopped logging because of too many messages, this does nothing, unless the
    /// mod overrides <see cref="LogError"/>, which then still gets the whole text.
    /// </para>
    /// </remarks>
    /// <param name="msg">The message to put before the exception.</param>
    /// <param name="e">The exception.</param>
    [SinceVersion(0, 2, 0)]
    public virtual void LogException(string msg, Exception e)
    {
        if (IsGameLogOff && !HasOwnLogError)
        {
            return;
        }
        LogError(
            InvolvedPatches.AddToLogText($"{msg}\n{ExceptionText.ForLog(e)}", e, GetType().Assembly)
        );
    }

    private static bool IsGameLogOff =>
#if v1_6_OR_GREATER
        Log.PreventLogging;
#else
        Log.ReachedMaxMessagesLimit;
#endif

    private bool? _hasOwnLogError;

    // A mod's own LogError may write somewhere else than to the game's log.
    private bool HasOwnLogError =>
        _hasOwnLogError ??=
            GetType().GetMethod(nameof(LogError), [typeof(string)])?.DeclaringType
            != typeof(IlyvionMod);

    [SinceVersion(0, 18, 0)]
    public virtual void LogMessageOnce(string msg, ref bool hasLogged)
    {
        if (!hasLogged)
        {
            LogMessage(msg);
            hasLogged = true;
        }
    }

    [SinceVersion(0, 18, 0)]
    public virtual void LogDevMessageOnce(string msg, ref bool hasLogged)
    {
        if (!hasLogged)
        {
            LogDevMessage(msg);
            hasLogged = true;
        }
    }

    [SinceVersion(0, 30, 0)]
    public virtual void LogVerboseMessageOnce(string msg, ref bool hasLogged)
    {
        if (!hasLogged)
        {
            LogVerboseMessage(msg);
            hasLogged = true;
        }
    }

    [SinceVersion(0, 18, 0)]
    [Conditional("DEBUG")]
    public virtual void LogDebugOnce(string message, ref bool hasLogged)
    {
        if (!hasLogged)
        {
            LogDebug(message);
            hasLogged = true;
        }
    }

    [SinceVersion(0, 18, 0)]
    public virtual void LogWarningOnce(string msg, ref bool hasLogged)
    {
        if (!hasLogged)
        {
            LogWarning(msg);
            hasLogged = true;
        }
    }

    [SinceVersion(0, 18, 0)]
    public virtual void LogErrorOnce(string msg, ref bool hasLogged)
    {
        if (!hasLogged)
        {
            LogError(msg);
            hasLogged = true;
        }
    }

    [SinceVersion(0, 18, 0)]
    public virtual void LogExceptionOnce(string msg, Exception e, ref bool hasLogged)
    {
        if (!hasLogged)
        {
            LogException(msg, e);
            hasLogged = true;
        }
    }

    /// <summary>
    /// Logs a warning, unless something was logged with the same <paramref name="throttle"/> less
    /// than <paramref name="intervalSeconds"/> ago. The next one that is logged says how many were
    /// left out.
    /// </summary>
    /// <remarks>
    /// The interval is measured in real time, so it also passes while the game is paused and in the
    /// main menu. This can be used from the same threads as <see cref="LogWarning"/> and
    /// <see cref="LogError"/>.
    /// </remarks>
    /// <param name="msg">The message.</param>
    /// <param name="throttle">
    /// The field that remembers when this was last logged. Use one for each problem.
    /// </param>
    /// <param name="intervalSeconds">
    /// The least number of seconds between two messages. With 0 or less, every message is logged.
    /// </param>
    [SinceVersion(0, 38, 0)]
    public virtual void LogWarningThrottled(
        string msg,
        ref LogThrottle throttle,
        float intervalSeconds = 60f
    )
    {
        if (throttle.ShouldLog(Stopwatch.GetTimestamp(), intervalSeconds, out var leftOut))
        {
            LogWarning(WithLeftOut(msg, leftOut));
        }
    }

    /// <summary>
    /// Logs an error, unless something was logged with the same <paramref name="throttle"/> less
    /// than <paramref name="intervalSeconds"/> ago. The next one that is logged says how many were
    /// left out.
    /// </summary>
    /// <remarks><inheritdoc cref="LogWarningThrottled" path="/remarks"/></remarks>
    /// <param name="msg">The message.</param>
    /// <param name="throttle">
    /// <inheritdoc cref="LogWarningThrottled" path="/param[@name='throttle']"/>
    /// </param>
    /// <param name="intervalSeconds">
    /// <inheritdoc cref="LogWarningThrottled" path="/param[@name='intervalSeconds']"/>
    /// </param>
    [SinceVersion(0, 38, 0)]
    public virtual void LogErrorThrottled(
        string msg,
        ref LogThrottle throttle,
        float intervalSeconds = 60f
    )
    {
        if (throttle.ShouldLog(Stopwatch.GetTimestamp(), intervalSeconds, out var leftOut))
        {
            LogError(WithLeftOut(msg, leftOut));
        }
    }

    /// <summary>
    /// Logs an exception, unless something was logged with the same <paramref name="throttle"/> less
    /// than <paramref name="intervalSeconds"/> ago. The next one that is logged says how many were
    /// left out.
    /// </summary>
    /// <remarks><inheritdoc cref="LogWarningThrottled" path="/remarks"/></remarks>
    /// <param name="msg">The message to put before the exception.</param>
    /// <param name="e">The exception.</param>
    /// <param name="throttle">
    /// <inheritdoc cref="LogWarningThrottled" path="/param[@name='throttle']"/>
    /// </param>
    /// <param name="intervalSeconds">
    /// <inheritdoc cref="LogWarningThrottled" path="/param[@name='intervalSeconds']"/>
    /// </param>
    [SinceVersion(0, 38, 0)]
    public virtual void LogExceptionThrottled(
        string msg,
        Exception e,
        ref LogThrottle throttle,
        float intervalSeconds = 60f
    )
    {
        if (throttle.ShouldLog(Stopwatch.GetTimestamp(), intervalSeconds, out var leftOut))
        {
            LogException(WithLeftOut(msg, leftOut), e);
        }
    }

    private static string WithLeftOut(string msg, int leftOut) =>
        leftOut == 0 ? msg : $"{msg} (left out since this was last logged: {leftOut})";
}
