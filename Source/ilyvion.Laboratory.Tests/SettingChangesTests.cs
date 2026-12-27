// SettingChangesTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// Validation and callbacks of declared settings, without their page.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class SettingChangesTests
{
    private sealed class BoundSettings : DeclaredSettings
    {
        public readonly List<string> Calls = [];

        public readonly Setting<int> Lower = new("lower", 10);
        public readonly Setting<int> Upper = new("upper", 20);

        public BoundSettings()
        {
            Lower.OnChanged = value => Calls.Add($"lower {value}");
            Lower.OnChangeFinished = value => Calls.Add($"lower finished {value}");
        }
    }

    private static void ExpectCalls(string expected, BoundSettings settings) =>
        Expect.AreEqual(expected, string.Join(",", settings.Calls));

    [Test]
    public static void ChangingAValueInCodeRunsBothCallbacksOnce()
    {
        var settings = new BoundSettings();

        settings.Lower.Value = 15;
        settings.Lower.Value = 15;

        ExpectCalls("lower 15,lower finished 15", settings);
    }

    [Test]
    public static void ResettingASettingRunsItsCallbacksOnlyIfItChanges()
    {
        var settings = new BoundSettings();
        settings.Lower.Reset();
        ExpectCalls("", settings);

        settings.Lower.Value = 15;
        settings.Calls.Clear();
        settings.Lower.Reset();

        ExpectCalls("lower 10,lower finished 10", settings);
    }

    [Test]
    public static void ResettingAllSettingsRunsTheCallbacksOnceAllHaveTheirDefaults()
    {
        var settings = new BoundSettings();
        settings.Lower.Value = 100;
        settings.Upper.Value = 200;
        var upperInCallback = 0;
        settings.Lower.OnChanged = _ => upperInCallback = settings.Upper;

        settings.Reset();

        Expect.AreEqual(20, upperInCallback);
    }

    private sealed class LinkedSettings : DeclaredSettings
    {
        public readonly Setting<int> Lower = new("lower", 10);
        public readonly Setting<int> Upper = new("upper", 20);

        public LinkedSettings()
        {
            Lower.OnChangeFinished = lower => Upper.Value = Math.Max(lower, Upper);
            Upper.OnChangeFinished = upper => Lower.Value = Math.Min(upper, Lower);
        }
    }

    [Test]
    public static void CallbacksCanKeepTwoSettingsConsistent()
    {
        var settings = new LinkedSettings();

        settings.Lower.Value = 50;
        Expect.AreEqual(50, settings.Upper.Value);

        settings.Upper.Value = 5;
        Expect.AreEqual(5, settings.Lower.Value);

        settings.Reset();
        Expect.AreEqual(10, settings.Lower.Value);
        Expect.AreEqual(20, settings.Upper.Value);
    }

    private sealed class CorrectingSettings : DeclaredSettings
    {
        public int Calls;

        public readonly Setting<int> Number = new("number", 10) { NeedsRestart = true };

        public CorrectingSettings()
        {
            Number.OnChanged = _ => Calls++;
            Number.OnChangeFinished = _ => Calls++;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                Number.Value = Math.Min(Number, 50);
            }
        }
    }

    [Test]
    public static void LoadingAndCorrectingLoadedValuesRunsNoCallbacks()
    {
        var settings = new CorrectingSettings();

        ScribeRoundTrip.Load("<root><number>70</number></root>", settings);

        Expect.AreEqual(50, settings.Number.Value);
        Expect.AreEqual(0, settings.Calls);
        Expect.IsFalse(
            ((ISetting)settings.Number).IsWaitingForRestart,
            "The corrected value is the one the game starts with"
        );

        settings.Number.Value = 60;
        Expect.AreEqual(2, settings.Calls, "Later changes run them");
    }

    private sealed class LoadedSettings : DeclaredSettings
    {
        public readonly List<string> Calls = [];

        public readonly Setting<int> Lower = new("lower", 10) { NeedsRestart = true };
        public readonly Setting<int> Upper = new("upper", 20) { NeedsRestart = true };

        public LoadedSettings()
        {
            Lower.OnLoaded = lower =>
            {
                Calls.Add($"lower {lower}");
                Upper.Value = Math.Max(lower, Upper);
            };
            Upper.OnLoaded = upper => Calls.Add($"upper {upper}");
            Upper.OnChanged = Upper.OnChangeFinished = _ => Calls.Add("changed");
        }

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                var oldLower = -1;
                Scribe_Values.Look(ref oldLower, "oldLower", -1);
                if (oldLower >= 0)
                {
                    Lower.Value = oldLower;
                }
            }
        }
    }

    [Test]
    public static void LoadedValuesCanBeCorrectedInTheLoadCallback()
    {
        var settings = new LoadedSettings();

        ScribeRoundTrip.Load("<root><lower>50</lower><upper>30</upper></root>", settings);

        Expect.AreEqual("lower 50,upper 50", string.Join(",", settings.Calls));
        Expect.AreEqual(50, settings.Upper.Value);
        Expect.IsFalse(((ISetting)settings.Upper).IsWaitingForRestart, "Not a change");
    }

    [Test]
    public static void TheLoadCallbackRunsForValuesThatAreConvertedOrNotSaved()
    {
        var settings = new LoadedSettings();

        ScribeRoundTrip.Load("<root><oldLower>5</oldLower></root>", settings);

        Expect.AreEqual("lower 5,upper 20", string.Join(",", settings.Calls));
    }

    [Test]
    public static void SavingDoesNotRunTheLoadCallback()
    {
        var settings = new LoadedSettings();

        _ = ScribeRoundTrip.Save(settings);

        Expect.IsEmpty(settings.Calls);
    }

    [Test]
    [ErrorsAllowed("A callback of the setting 'lower'")]
    public static void AnErrorInACallbackIsLoggedAndTheValueIsKept()
    {
        var settings = new BoundSettings();
        settings.Lower.OnChanged = _ => throw new InvalidOperationException("Broken");

        var errors = LogCapture.Errors(() => settings.Lower.Value = 15);

        Expect.AreEqual(1, errors.Count);
        Expect.AreEqual(15, settings.Lower.Value);
        ExpectCalls("lower finished 15", settings);
    }

    private sealed class ValidatedSettings : DeclaredSettings
    {
        public readonly Setting<int> Lower = new("lower", 10);
        public readonly Setting<int> Upper = new("upper", 20)
        {
            Validator = SettingValidators.InRange(0, 100),
        };

        public ValidatedSettings()
        {
            Lower.Validator = value => value <= Upper;
        }
    }

    [Test]
    public static void AValueThatIsNotValidIsRefused()
    {
        var settings = new ValidatedSettings();
        var calls = 0;
        settings.Upper.OnChanged = _ => calls++;

        settings.Upper.Value = 101;

        Expect.IsFalse(settings.Upper.IsValid(101));
        Expect.AreEqual(20, settings.Upper.Value);
        Expect.AreEqual(0, calls);

        settings.Upper.Value = 100;
        Expect.AreEqual(100, settings.Upper.Value);
    }

    [Test]
    [WarningsAllowed("The saved value 500 of the setting 'upper'")]
    public static void ASavedValueThatIsNotValidIsReplacedWithTheDefault()
    {
        var settings = new ValidatedSettings();

        ScribeRoundTrip.Load("<root><lower>15</lower><upper>500</upper></root>", settings);

        Expect.AreEqual(20, settings.Upper.Value);
        Expect.AreEqual(15, settings.Lower.Value);
    }

    // The game itself replaces such a value with 0, which can be anything but a sensible value.
    [Test]
    [WarningsAllowed("The saved value 'many' of the setting 'lower'")]
    public static void ASavedValueThatCanNotBeReadIsReplacedWithTheDefault()
    {
        var settings = new ValidatedSettings();

        ScribeRoundTrip.Load("<root><lower>many</lower><upper>40</upper></root>", settings);

        Expect.AreEqual(10, settings.Lower.Value);
        Expect.AreEqual(40, settings.Upper.Value);
    }

    [Test]
    public static void ValidatorsCanCompareLoadedSettingsInAnyOrder()
    {
        var settings = new ValidatedSettings();

        // Loaded before the upper bound, whose default is lower than this.
        ScribeRoundTrip.Load("<root><lower>30</lower><upper>40</upper></root>", settings);

        Expect.AreEqual(30, settings.Lower.Value);
        Expect.AreEqual(40, settings.Upper.Value);
    }

    [Test]
    public static void ASettingOnlyWaitsForARestartWhileItDiffersFromTheLoadedValue()
    {
        var settings = new CorrectingSettings();
        ScribeRoundTrip.Load("<root><number>30</number></root>", settings);
        ISetting number = settings.Number;

        Expect.IsFalse(number.IsWaitingForRestart, "Loaded");
        settings.Number.Value = 40;
        Expect.IsTrue(number.IsWaitingForRestart, "Changed");
        settings.Number.Value = 30;
        Expect.IsFalse(number.IsWaitingForRestart, "Changed back");

        settings.Number.NeedsRestart = false;
        settings.Number.Value = 40;
        Expect.IsFalse(number.IsWaitingForRestart, "Doesn't need one");
    }
}
