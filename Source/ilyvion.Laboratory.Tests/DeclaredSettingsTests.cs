// DeclaredSettingsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class DeclaredSettingsTests
{
    private enum Mode
    {
        Slow,
        Fast,
    }

    private sealed class TestSettings : DeclaredSettings
    {
        public readonly Setting<bool> Flag = new("flag", true);
        public readonly Setting<int> TicksUntilGraceTime = new("ticksUntilDeparture", 20000);
        public readonly Setting<float> Factor = new("factor", 1.5f);
        public readonly Setting<Mode> Mode = new("mode", DeclaredSettingsTests.Mode.Slow);
        public readonly Setting<bool> Hidden = new("hidden", false) { VisibleWhen = () => false };
    }

    private static TestSettings Changed()
    {
        var settings = new TestSettings();
        settings.Flag.Value = false;
        settings.TicksUntilGraceTime.Value = 30000;
        settings.Factor.Value = 2.25f;
        settings.Mode.Value = Mode.Fast;
        settings.Hidden.Value = true;
        return settings;
    }

    private static void ExpectValues(
        TestSettings settings,
        bool flag,
        int ticks,
        float factor,
        Mode mode,
        bool hidden
    )
    {
        Expect.AreEqual(flag, settings.Flag.Value, "Flag");
        Expect.AreEqual(ticks, settings.TicksUntilGraceTime.Value, "Ticks");
        Expect.AreEqual(factor, settings.Factor.Value, "Factor");
        Expect.AreEqual(mode, settings.Mode.Value, "Mode");
        Expect.AreEqual(hidden, settings.Hidden.Value, "Hidden");
    }

    private static void ExpectDefaults(TestSettings settings) =>
        ExpectValues(settings, true, 20000, 1.5f, Mode.Slow, false);

    [Test]
    public static void EveryTypeOfSettingIsSavedAndLoaded()
    {
        var loaded = new TestSettings();

        ScribeRoundTrip.Run(Changed(), loaded);

        ExpectValues(loaded, false, 30000, 2.25f, Mode.Fast, true);
    }

    [Test]
    public static void SettingsAreSavedUnderTheirOwnNames()
    {
        var loaded = new TestSettings();

        ScribeRoundTrip.Load(
            "<root><ticksUntilDeparture>12345</ticksUntilDeparture><mode>Fast</mode></root>",
            loaded
        );

        ExpectValues(loaded, true, 12345, 1.5f, Mode.Fast, false);
    }

    [Test]
    public static void ValuesEqualToTheDefaultAreNotSaved()
    {
        var settings = new TestSettings();
        settings.Factor.Value = 3f;

        var xml = ScribeRoundTrip.Save(settings);

        Expect.IsTrue(xml.Contains("<factor>3</factor>", StringComparison.Ordinal), xml);
        foreach (var name in new[] { "flag", "ticksUntilDeparture", "mode", "hidden" })
        {
            Expect.IsFalse(xml.Contains($"<{name}>", StringComparison.Ordinal), xml);
        }
    }

    [Test]
    public static void LoadingSetsSettingsThatAreNotSavedToTheirDefaults()
    {
        var loaded = Changed();

        ScribeRoundTrip.Load("<root />", loaded);

        ExpectDefaults(loaded);
    }

    [Test]
    public static void ResetSetsAllSettingsToTheirDefaultsIncludingHiddenOnes()
    {
        var settings = Changed();

        settings.Reset();

        ExpectDefaults(settings);
    }

    [Test]
    public static void OneSettingCanBeReset()
    {
        var settings = Changed();

        settings.Factor.Reset();

        ExpectValues(settings, false, 30000, 1.5f, Mode.Fast, true);
    }

    private sealed class ConvertingSettings : DeclaredSettings
    {
        public readonly Setting<int> Lower = new("lower", 10);
        public readonly Setting<int> Upper = new("upper", 20);

        public override void ExposeData()
        {
            base.ExposeData();

            var oldLower = -1;
            Scribe_Values.Look(ref oldLower, "oldLower", -1);
            if (oldLower >= 0)
            {
                Lower.Value = oldLower;
            }
            Upper.Value = Math.Max(Lower, Upper);
        }
    }

    [Test]
    public static void AnOverrideOfExposeDataCanConvertAndCorrectValues()
    {
        var settings = new ConvertingSettings();

        ScribeRoundTrip.Load("<root><oldLower>50</oldLower></root>", settings);

        Expect.AreEqual(50, settings.Lower.Value);
        Expect.AreEqual(50, settings.Upper.Value);
    }

    [Test]
    public static void ASettingConvertsToItsValue()
    {
        var settings = new TestSettings();

        int ticks = settings.TicksUntilGraceTime;
        var hours = settings.TicksUntilGraceTime / 2500f;

        Expect.AreEqual(20000, ticks);
        Expect.AreEqual(8f, hours);
        Expect.IsTrue(settings.Flag);
        Expect.AreEqual("20000", $"{settings.TicksUntilGraceTime}");
    }

    private class BaseSettings : DeclaredSettings
    {
        private readonly Setting<int> _inBase = new("inBase", 1);

        public int InBase
        {
            get => _inBase;
            set => _inBase.Value = value;
        }
    }

    private sealed class InheritingSettings : BaseSettings
    {
        public Setting<int> InProperty { get; } = new("inProperty", 2);
    }

    [Test]
    public static void PrivateFieldsOfBaseClassesAndAutoPropertiesAreFound()
    {
        var saved = new InheritingSettings { InBase = 10 };
        saved.InProperty.Value = 20;
        var loaded = new InheritingSettings();

        ScribeRoundTrip.Run(saved, loaded);

        Expect.AreEqual(10, loaded.InBase);
        Expect.AreEqual(20, loaded.InProperty.Value);
    }

    private sealed class DuplicateSettings : DeclaredSettings
    {
        public readonly Setting<int> First = new("same", 1);
        public readonly Setting<bool> Second = new("same", true);
    }

    private sealed class StaticSettings : DeclaredSettings
    {
        public static readonly Setting<int> Shared = new("shared", 1);
    }

    private sealed class UninitializedSettings : DeclaredSettings
    {
        public readonly Setting<int> Missing = null!;
    }

    private static void ExpectRejected(Action create, string expectedInMessage)
    {
        var exception = Expect.Throws<InvalidOperationException>(create);
        Expect.IsTrue(
            exception.Message.Contains(expectedInMessage, StringComparison.Ordinal),
            exception.Message
        );
    }

    [Test]
    public static void DeclarationsThatCouldNotBeSavedAreRejected()
    {
        ExpectRejected(() => _ = new DuplicateSettings(), "'same'");
        ExpectRejected(() => _ = new StaticSettings(), "is static");
        ExpectRejected(() => _ = new UninitializedSettings(), "no field initializer");
        _ = Expect.Throws<ArgumentException>(() => _ = new Setting<int>("", 1));
        _ = Expect.Throws<ArgumentNullException>(() => _ = new Setting<int>(null!, 1));
    }
}
