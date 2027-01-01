// SettingsClipboard.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using System.Xml;

namespace ilyvion.Laboratory;

/// <summary>
/// Copies all settings of a <see cref="DeclaredSettings"/> to the clipboard as text, and pastes them.
/// </summary>
internal static class SettingsClipboard
{
    // Keeps a setting named 'meta' from being taken for a meta header.
    private const string SettingsNode = "settings";

    /// <summary>
    /// Gets or sets the text on the clipboard. Tests substitute it, to leave the player's clipboard
    /// alone.
    /// </summary>
    internal static (Func<string> Get, Action<string> Set) Clipboard { get; set; } =
        (() => GUIUtility.systemCopyBuffer, text => GUIUtility.systemCopyBuffer = text);

    internal static void Copy(DeclaredSettings settings)
    {
        Clipboard.Set(ToText(settings));
        Messages.Message(
            LanguageData.Settings.Copy.Done,
            MessageTypeDefOf.TaskCompletion,
            historical: false
        );
    }

    /// <summary>Asks the player whether to replace the settings with those on the clipboard.</summary>
    internal static void Paste(DeclaredSettings settings)
    {
        if (Read(settings.GetType(), Clipboard.Get()) is not { } pasted)
        {
            Messages.Message(
                LanguageData.Settings.Paste.Invalid,
                MessageTypeDefOf.RejectInput,
                historical: false
            );
            return;
        }

        Find.WindowStack.Add(
            Dialog_MessageBox.CreateConfirmation(
                ConfirmationText(pasted),
                () => new SettingsSnapshot(settings, pasted).Restore(),
                destructive: true
            )
        );
    }

    /// <summary>The question to the player, with the settings whose copied values were lost.</summary>
    private static string ConfirmationText(DeclaredSettings pasted)
    {
        VerbatimDetails details = new();
        List<string> paragraphs = [LanguageData.Settings.Paste.Confirm];
        var values = LabelsOf(pasted, SettingLoadLoss.Value);
        if (values.Count > 0)
        {
            var list = details.Add(values.ToLineList("  - "));
            paragraphs.Add(LanguageData.Settings.Paste.LostValues(list));
        }
        var items = LabelsOf(pasted, SettingLoadLoss.Items);
        if (items.Count > 0)
        {
            var list = details.Add(items.ToLineList("  - "));
            paragraphs.Add(LanguageData.Settings.Paste.LostItems(list));
        }
        return details.InsertInto(string.Join("\n\n", paragraphs));
    }

    private static List<string> LabelsOf(DeclaredSettings settings, SettingLoadLoss loss) =>
        [
            .. settings
                .Settings.Where(setting => setting.LoadLoss == loss)
                .Select(setting => setting.LabelOrName),
        ];

    internal static string ToText(DeclaredSettings settings) =>
        ScribeFileUtility.SaveToString(
            RootNodeName(settings.GetType()),
            () =>
            {
                _ = Scribe.EnterNode(SettingsNode);
                settings.ExposeData();
                Scribe.ExitNode();
            },
            useIndentation: true,
            withMetaHeader: false
        );

    /// <summary>
    /// Loads <paramref name="text"/> into a new instance of <paramref name="type"/>, since loading
    /// into the settings in use would also change the values that they were started with. Returns
    /// <see langword="null"/> if the text isn't from settings of that type or can't be loaded.
    /// </summary>
    internal static DeclaredSettings? Read(Type type, string? text)
    {
        if (
            text == null
            || !ScribeFileUtility.HasRootNode(text, RootNodeName(type))
            || !IsWellFormed(text)
        )
        {
            return null;
        }

        try
        {
            var settings =
                Activator.CreateInstance(type, nonPublic: true) as DeclaredSettings
                ?? throw new InvalidOperationException($"{type} could not be created.");
            var hasSettings = false;
            ScribeFileUtility.LoadFromString(
                text,
                () =>
                {
                    if (!Scribe.EnterNode(SettingsNode))
                    {
                        return;
                    }
                    hasSettings = true;
                    Scribe.loader.curParent = settings;
                    settings.ExposeData();
                    Scribe.loader.crossRefs.RegisterForCrossRefResolve(settings);
                    Scribe.loader.initer.RegisterForPostLoadInit(settings);
                    Scribe.ExitNode();
                }
            );
            return hasSettings ? settings : null;
        }
#pragma warning disable CA1031 // Do not catch general exception types - the mod's own constructor and ExposeData can throw anything
        catch (Exception e)
        {
            Log.Error($"Could not load the pasted settings of {type}: {e}");
            return null;
        }
#pragma warning restore CA1031
    }

    // The text names the class, so that settings of one mod can't be pasted into another.
    private static string RootNodeName(Type type) =>
        XmlConvert.EncodeLocalName(type.FullName ?? type.Name);

    /// <summary>
    /// Whether all of the text is valid XML, which it isn't if the player copied only a part of it.
    /// The game would log an error for it.
    /// </summary>
    private static bool IsWellFormed(string text)
    {
        try
        {
            using var stringReader = new StringReader(text.Trim().TrimStart('\uFEFF'));
            using var xmlReader = XmlReader.Create(stringReader);
            while (xmlReader.Read()) { }
            return true;
        }
        catch (XmlException)
        {
            return false;
        }
    }
}
