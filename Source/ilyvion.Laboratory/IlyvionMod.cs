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
    /// Applies every Harmony patch in the assembly that declares this mod class.
    /// </summary>
    /// <param name="harmonyId">The Harmony id to patch with; defaults to the mod's package id.</param>
    /// <returns>The <see cref="Harmony"/> instance that applied the patches.</returns>
    [SinceVersion(0, 27, 0)]
    protected Harmony PatchAll(string? harmonyId = null)
    {
        var harmony = new Harmony(harmonyId ?? Content.PackageId);
        harmony.PatchAll(GetType().Assembly);
        return harmony;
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

    [SinceVersion(0, 2, 0)]
    public virtual void LogException(string msg, Exception e) => LogError($"{msg}\n{e}");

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
}
