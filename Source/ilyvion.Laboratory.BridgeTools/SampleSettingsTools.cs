// SampleSettingsTools.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using ilyvion.Laboratory.Extensions;
using RimBridgeServer.Sdk;

namespace ilyvion.Laboratory.BridgeTools;

/// <summary>GABS tools that show declared settings, which Laboratory's own mod doesn't have.</summary>
public sealed class SampleSettingsTools
{
    private const string Prefix = "ilyvion.Laboratory.BridgeTools.Settings.";

    private static SampleSettings? settings;

    /// <summary>Opens the game's mod settings window for a mod with sample declared settings.</summary>
    [Tool(
        "laboratory/open_sample_settings",
        Description = "Open the game's mod settings window for a sample mod with declared settings "
            + "of every kind. Values are saved to the config folder when it closes.",
        ResultDescription = "Returns success."
    )]
    public static object OpenSampleSettings()
    {
        AddTranslations();
        var content = LoadedModManager.RunningModsListForReading.First(mod =>
            mod.PackageId == "ilyvion.laboratory"
        );
        var mod = new SampleSettingsMod(content);
        settings = mod.GetSettings<SampleSettings>();
        Find.WindowStack.Add(new RimWorld.Dialog_ModSettings(mod));
        return new { success = true };
    }

    /// <summary>Reports the values of the sample settings.</summary>
    [Tool(
        "laboratory/sample_settings_state",
        Description = "Return the values of the sample declared settings last opened, and what "
            + "their change callbacks have logged.",
        ResultDescription = "Returns success, the values and the callback log."
    )]
    public static object SampleSettingsState()
    {
        if (settings == null)
        {
            return new { success = false, message = "The sample settings weren't opened." };
        }

        return new
        {
            success = true,
            showWarnings = settings.ShowWarnings.Value,
            loudWarnings = settings.LoudWarnings.Value,
            maxDistance = settings.MaxDistance.Value,
            chance = settings.Chance.Value,
            evenNumber = settings.EvenNumber.Value,
            mode = settings.Mode.Value.ToString(),
            restartMe = settings.RestartMe.Value,
            highlight = settings.HighlightColor.ToString(),
            material = settings.Material.ToString(),
            extra = settings.Extra.ToString(),
            names = settings.Names.ToString(),
            customRow = settings.CustomRow.Value.ToString(),
            log = settings.Log.ToArray(),
        };
    }

    private static void AddTranslations()
    {
        Dictionary<string, string> texts = new()
        {
            ["ShowWarnings"] = "Show warnings",
            ["ShowWarnings.Tip"] = "A sample tooltip from the default translation key.",
            ["LoudWarnings"] = "Loud warnings",
            ["MaxDistance"] = "Maximum distance",
            ["Chance"] = "Chance",
            ["EvenNumber"] = "An even number",
            ["Mode"] = "Mode",
            ["Mode.Fast"] = "Fast",
            ["Mode.Balanced"] = "Balanced",
            ["Mode.Thorough"] = "Thorough",
            ["Locked"] = "A locked setting",
            ["RestartMe"] = "Needs a restart",
            ["LockedSlider"] = "A locked slider",
            ["LockedNumber"] = "A locked number",
            ["LockedMode"] = "A locked choice",
            ["LockedMode.Fast"] = "Fast",
            ["CustomRow.Fast"] = "Fast",
            ["CustomRow.Balanced"] = "Balanced",
            ["CustomRow.Thorough"] = "Thorough",
            ["Longwinded"] =
                "A setting with a very long label that has to wrap onto a second line, to see how "
                + "the row of a checkbox copes with that",
            ["HighlightColor"] = "Highlight colour",
            ["LockedColor"] = "Locked colour",
            ["Material"] = "Material",
            ["Extra"] = "Extra item",
            ["Gone"] = "Removed item",
            ["Names"] = "Names",
            ["CustomRow"] = "Custom row",
            ["Section.Looks"] = "Looks",
            ["Section.Advanced"] = "Advanced",
        };
        foreach (var (name, value) in texts)
        {
            LanguageDatabase.activeLanguage.keyedReplacements[Prefix + name] = new()
            {
                key = Prefix + name,
                value = value,
            };
        }
    }

    private enum SampleMode
    {
        Fast,
        Balanced,
        Thorough,
    }

    private sealed class SampleSettingsMod(ModContentPack content) : IlyvionMod(content)
    {
        protected override bool HasSettings => true;
    }

    private sealed class SampleSettings : DeclaredSettings
    {
        public readonly List<string> Log = [];

        public readonly Setting<bool> ShowWarnings = new("showWarnings", true);
        public readonly Setting<bool> LoudWarnings = new("loudWarnings", false);
        public readonly Setting<int> MaxDistance = new("maxDistance", 20) { Min = 5, Max = 50 };
        public readonly Setting<float> Chance = new("chance", 0.5f)
        {
            Min = 0,
            Max = 1,
            Step = 0.05,
        };
        public readonly Setting<int> EvenNumber = new("evenNumber", 10)
        {
            Validator = value => value % 2 == 0,
        };
        public readonly Setting<SampleMode> Mode = new("mode", SampleMode.Balanced)
        {
            Validator = value => value != SampleMode.Thorough,
        };
        public readonly Setting<bool> Locked = new("locked", false)
        {
            DisabledReason = () => "A sample reason why this can't be changed.",
        };
        public readonly Setting<bool> RestartMe = new("restartMe", false) { NeedsRestart = true };
        public readonly Setting<bool> Longwinded = new("longwinded", false);
        public readonly Setting<int> LockedSlider = new("lockedSlider", 30)
        {
            Min = 5,
            Max = 50,
            DisabledReason = () => "A sample reason why this can't be changed.",
        };
        public readonly Setting<int> LockedNumber = new("lockedNumber", 4)
        {
            DisabledReason = () => "A sample reason why this can't be changed.",
        };
        public readonly Setting<SampleMode> LockedMode = new("lockedMode", SampleMode.Fast)
        {
            DisabledReason = () => "A sample reason why this can't be changed.",
        };

        public readonly Setting<Color> HighlightColor = new("highlightColor", Color.cyan)
        {
            Section = "Looks",
        };
        public readonly Setting<Color> LockedColor = new("lockedColor", new(1f, 0f, 0f, 0.5f))
        {
            Section = "Looks",
            DisabledReason = () => "A sample reason why this can't be changed.",
        };
        public readonly Setting<DefReference<ThingDef>> Material = new("material", "Steel")
        {
            Section = "Looks",
            Validator = value => value.Def!.IsStuff,
        };
        public readonly Setting<DefReference<ThingDef>> Extra = new("extra", default)
        {
            Section = "Looks",
        };
        public readonly Setting<DefReference<ThingDef>> Gone = new("gone", "Sample_NotLoaded")
        {
            Section = "Looks",
        };

        public readonly Setting<IReadOnlyList<string>> Names = new("names", ["a", "b"])
        {
            Section = "Advanced",
        };
        public readonly Setting<SampleMode> CustomRow = new("customRow", SampleMode.Fast)
        {
            Section = "Advanced",
        };

        public SampleSettings()
        {
            LoudWarnings.DependsOn = ShowWarnings;
            MaxDistance.OnChanged = value => Log.Add($"maxDistance changed: {value}");
            MaxDistance.OnChangeFinished = value => Log.Add($"maxDistance finished: {value}");
            EvenNumber.OnChangeFinished = value => Log.Add($"evenNumber finished: {value}");
            CustomRow.DrawRow = DrawCustomRow;
            RegisterEditor<IReadOnlyList<string>>(DrawNames);
        }

        private static void DrawNames(
            Listing_Standard listing,
            Setting<IReadOnlyList<string>> names
        )
        {
            if (listing.ButtonText($"Add a name (now: {names})"))
            {
                names.Value = [.. names.Value, "c"];
            }
        }

        private static void DrawCustomRow(Listing_Standard listing, Setting<SampleMode> setting)
        {
            setting.DrawDefaultRow(listing);
            var rect = listing.GetRect(WidgetRow.IconSize);
            var labelRect = rect.TakeLeftPart(rect.width / 2f);
            Widgets.Label(labelRect, "ButtonCycleEnum:");
            var row = new WidgetRow(rect.x, rect.y, UIDirection.RightThenDown);
            var value = setting.Value;
            if (row.ButtonCycleEnum(ref value, mode => mode.ToString(), "Click for the next one."))
            {
                setting.Value = value;
            }
        }
    }
}
