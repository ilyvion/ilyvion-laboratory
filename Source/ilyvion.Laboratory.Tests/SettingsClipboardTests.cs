// SettingsClipboardTests.cs
// Copyright (c) 2026–2027 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

/// <summary>Copying declared settings as text and pasting them.</summary>
[TestFixture(TestType.MainMenu)]
internal sealed class SettingsClipboardTests
{
    private sealed class TestSettings : DeclaredSettings
    {
        public readonly List<string> Calls = [];

        public readonly Setting<int> Lower = new("lower", 10) { NeedsRestart = true };
        public readonly Setting<int> Upper = new("upper", 20);
        public readonly Setting<bool> Hidden = new("hidden", false) { VisibleWhen = () => false };
        public readonly Setting<IReadOnlyList<string>> Names = new("names", ["a"]);
        public readonly Setting<DefReference<ThingDef>> Material = new("material", "Steel");

        // A text's meta header has the same name.
        public readonly Setting<int> Meta = new("meta", 1);

        public TestSettings()
        {
            Lower.Validator = lower => lower >= 0;
            Lower.OnChanged = _ => Calls.Add($"changed {Lower}-{Upper}");
            Lower.OnChangeFinished = _ => Calls.Add($"finished {Lower}-{Upper}");
            Lower.OnLoaded = lower => Upper.Value = Math.Max(lower, Upper);
        }
    }

    private sealed class OtherSettings : DeclaredSettings
    {
        public readonly Setting<int> Lower = new("lower", 10);
    }

    private sealed class ThrowingSettings : DeclaredSettings
    {
        public readonly Setting<int> Lower = new("lower", 10);

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                throw new InvalidOperationException("boom");
            }
        }
    }

    private static StateRestorer _restorer = null!;
    private static string _clipboard = "";

    [SetUp]
    public static void ReplaceTheClipboard()
    {
        _clipboard = "";
        _restorer = new StateRestorer();
        _restorer.Set(
            () => SettingsClipboard.Clipboard,
            value => SettingsClipboard.Clipboard = value,
            (() => _clipboard, text => _clipboard = text)
        );
    }

    private static IEnumerable<Dialog_MessageBox> Dialogs =>
        Find.WindowStack.Windows.OfType<Dialog_MessageBox>();

    [TearDown]
    public static void RestoreTheClipboardAndCloseDialogs()
    {
        _restorer.Dispose();
        foreach (var dialog in Dialogs.ToList())
        {
            _ = Find.WindowStack.TryRemove(dialog, doCloseSound: false);
        }
    }

    private static TestSettings Changed()
    {
        var settings = new TestSettings();
        settings.Lower.Value = 30;
        settings.Upper.Value = 40;
        settings.Hidden.Value = true;
        settings.Names.Value = ["b", "<c>"];
        settings.Material.Value = "WoodLog";
        settings.Meta.Value = 5;
        return settings;
    }

    /// <summary>Pastes <paramref name="text"/> and confirms it.</summary>
    private static void Paste(DeclaredSettings settings, string text)
    {
        _clipboard = text;
        SettingsClipboard.Paste(settings);
        var dialog = Dialogs.Single();
        dialog.buttonAAction();
        _ = Find.WindowStack.TryRemove(dialog, doCloseSound: false);
    }

    [Test]
    public static void CopiedSettingsCanBePastedIntoOthers()
    {
        SettingsClipboard.Copy(Changed());
        var target = new TestSettings();

        Paste(target, _clipboard);

        Expect.AreEqual(30, target.Lower.Value);
        Expect.AreEqual(40, target.Upper.Value);
        Expect.IsTrue(target.Hidden.Value, "A hidden setting");
        Expect.AreEqual("b, <c>", target.Names.ToString());
        Expect.AreEqual(ThingDefOf.WoodLog, target.Material.Value.Def);
        Expect.AreEqual(5, target.Meta.Value);
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    [Test]
    public static void NothingChangesUntilThePlayerConfirms()
    {
        SettingsClipboard.Copy(Changed());
        var target = new TestSettings();

        SettingsClipboard.Paste(target);

        Expect.AreEqual(1, Dialogs.Count());
        Expect.AreEqual(10, target.Lower.Value);
        Expect.IsEmpty(target.Calls);
    }

    [Test]
    public static void SettingsThatAreNotInTheTextGetTheirDefaults()
    {
        var target = Changed();

        Paste(target, SettingsClipboard.ToText(new TestSettings()));

        Expect.IsTrue(target.Settings.All(setting => setting.IsDefault));
    }

    [Test]
    public static void PastingRunsTheCallbacksOnceAllSettingsHaveTheirValues()
    {
        var target = new TestSettings();

        Paste(target, SettingsClipboard.ToText(Changed()));

        Expect.AreEqual("changed 30-40,finished 30-40", string.Join(",", target.Calls));
    }

    [Test]
    public static void CallbacksCanNotChangeThePastedValues()
    {
        var target = new TestSettings();
        // Like a preset that sets another setting.
        target.Lower.OnChanged = _ => target.Upper.Value = 99;

        Paste(target, SettingsClipboard.ToText(Changed()));

        Expect.AreEqual(40, target.Upper.Value);
    }

    [Test]
    public static void APastedSettingThatNeedsARestartSaysSo()
    {
        var target = new TestSettings();

        Paste(target, SettingsClipboard.ToText(Changed()));

        Expect.IsTrue(((ISetting)target.Lower).IsWaitingForRestart);
    }

    [Test]
    [WarningsAllowed("The saved value -1 of the setting 'lower'")]
    public static void PastedValuesAreCheckedAndCorrectedLikeLoadedOnes()
    {
        var target = Changed();
        var text = SettingsClipboard.ToText(target);

        Paste(target, text.Replace("<upper>40<", "<upper>5<", StringComparison.Ordinal));
        Expect.AreEqual(30, target.Upper.Value, "Corrected by OnLoaded");

        Paste(target, text.Replace("<lower>30<", "<lower>-1<", StringComparison.Ordinal));
        Expect.AreEqual(10, target.Lower.Value, "Not valid");
    }

    /// <summary>
    /// Has a setting for each way in which a saved value can be lost, and converts the old format of
    /// <see cref="Converted"/>.
    /// </summary>
    private sealed class LossySettings : DeclaredSettings
    {
        public readonly Setting<int> Unreadable = new("unreadable", 1) { Label = () => "Unread" };
        public readonly Setting<int> Invalid = new("invalid", 1)
        {
            Label = () => "Not valid",
            Validator = value => value >= 0,
        };
        public readonly Setting<IReadOnlyList<int>> Numbers = new("numbers", [1])
        {
            Label = () => "numbers: some <b>bold</b> ones",
        };
        public readonly Setting<int> Converted = new("converted", 1) { Label = () => "Converted" };
        public readonly Setting<int> Untranslated = new("untranslated", 1);

        public LossySettings()
        {
            // A correction doesn't bring the lost value back.
            Invalid.OnLoaded = _ => Unreadable.Value = 7;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            if (
                Scribe.mode == LoadSaveMode.LoadingVars
                && Scribe.loader.curXmlParent["converted"]?.InnerText == "old"
            )
            {
                // The default, which isn't a change of the value.
                Converted.Value = 1;
            }
        }
    }

    private static string ConfirmationFor(string settingsXml)
    {
        var text = SettingsClipboard.ToText(new LossySettings { Unreadable = { Value = 2 } });
        _clipboard = text.Replace(
            "<unreadable>2</unreadable>",
            settingsXml,
            StringComparison.Ordinal
        );
        SettingsClipboard.Paste(new LossySettings());
        return Dialogs.Single().text.ToString();
    }

    // Regression guard: the game capitalized each label, and removed what is in angle brackets.
    [Test]
    [WarningsAllowed("can't be read", "isn't valid")]
    public static void TheConfirmationListsTheSettingsWhoseValuesAreLost() =>
        Expect.AreEqual(
            string.Join(
                "\n\n",
                LanguageData.Settings.Paste.Confirm,
                HealthWindowTests.Translated(
                    "ilyvion.Laboratory.Settings.Paste.LostValues",
                    "  - Unread\n  - Not valid\n  - untranslated"
                ),
                HealthWindowTests.Translated(
                    "ilyvion.Laboratory.Settings.Paste.LostItems",
                    "  - numbers: some <b>bold</b> ones"
                )
            ),
            ConfirmationFor(
                "<unreadable>x</unreadable><invalid>-1</invalid>"
                    + "<numbers><li>1</li><li>x</li></numbers><untranslated>x</untranslated>"
            )
        );

    [Test]
    public static void SettingsThatAreMissingFromTheTextAreNotListedAsLost() =>
        Expect.AreEqual(
            (string)LanguageData.Settings.Paste.Confirm,
            ConfirmationFor("<invalid>5</invalid>")
        );

    [Test]
    [WarningsAllowed("The saved value 'old' of the setting 'converted'")]
    public static void AValueThatTheModConvertsIsNotListedAsLost() =>
        Expect.AreEqual(
            (string)LanguageData.Settings.Paste.Confirm,
            ConfirmationFor("<converted>old</converted>")
        );

    // The meta header lists the player's mods.
    [Test]
    public static void TheTextHasNoMetaHeader() =>
        Expect.IsFalse(
            SettingsClipboard
                .ToText(new TestSettings())
                .Contains("<modIds>", StringComparison.Ordinal)
        );

    private static void ExpectRefused(string text)
    {
        var target = Changed();
        _clipboard = text;

        // An error in the log fails the test.
        SettingsClipboard.Paste(target);

        Expect.IsEmpty(Dialogs);
        Expect.AreEqual(30, target.Lower.Value);
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }

    [Test]
    public static void TextThatIsNotFromTheSameSettingsIsRefused()
    {
        ExpectRefused("");
        ExpectRefused("something else");
        ExpectRefused(SettingsClipboard.ToText(new OtherSettings()));

        var text = SettingsClipboard.ToText(new TestSettings());
        ExpectRefused(text.Replace("settings", "other", StringComparison.Ordinal));
    }

    [Test]
    public static void AnIncompleteTextIsRefused()
    {
        var text = SettingsClipboard.ToText(Changed());

        ExpectRefused(text[..(text.Length / 2)]);
    }

    [Test]
    [ErrorsAllowed("Could not load the pasted settings")]
    public static void AnErrorInTheModsOwnCodeChangesNothing()
    {
        var target = new ThrowingSettings();
        target.Lower.Value = 30;
        _clipboard = SettingsClipboard.ToText(target);

        SettingsClipboard.Paste(target);

        Expect.IsEmpty(Dialogs);
        Expect.AreEqual(30, target.Lower.Value);
        Expect.AreEqual(LoadSaveMode.Inactive, Scribe.mode);
    }
}
