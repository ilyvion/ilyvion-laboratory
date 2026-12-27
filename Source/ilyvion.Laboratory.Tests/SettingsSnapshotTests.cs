// SettingsSnapshotTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// Restoring declared settings from a snapshot, and setting them with a <see cref="StateRestorer"/>.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class SettingsSnapshotTests
{
    private sealed class TestSettings : DeclaredSettings
    {
        public readonly List<string> Calls = [];

        public readonly Setting<int> Lower = new("lower", 10) { NeedsRestart = true };
        public readonly Setting<int> Upper = new("upper", 20);
        public readonly Setting<IReadOnlyList<string>> Names = new("names", ["a"]);
        public readonly Setting<IReadOnlyDictionary<string, int>> Counts = new(
            "counts",
            new Dictionary<string, int> { ["x"] = 1 }
        );

        // Each bound pushes the other, like in a mod that keeps two settings consistent.
        public TestSettings()
        {
            Lower.OnChanged = _ => Calls.Add($"changed {Lower}-{Upper}");
            Lower.OnChangeFinished = lower =>
            {
                Calls.Add($"finished {Lower}-{Upper}");
                Upper.Value = Math.Max(lower, Upper);
            };
            Upper.OnChangeFinished = upper => Lower.Value = Math.Min(upper, Lower);
        }
    }

    [Test]
    public static void ASnapshotRestoresAllSettings()
    {
        var settings = new TestSettings();
        settings.Lower.Value = 12;
        settings.Names.Value = ["b"];
        var snapshot = settings.TakeSnapshot();

        settings.Lower.Value = 50;
        settings.Names.Value = [.. settings.Names.Value, "c"];
        settings.Counts.Value = new Dictionary<string, int> { ["x"] = 2, ["y"] = 3 };
        snapshot.Restore();

        Expect.AreEqual(12, settings.Lower.Value);
        Expect.AreEqual(20, settings.Upper.Value);
        Expect.AreEqual("b", settings.Names.ToString());
        Expect.AreEqual("x: 1", settings.Counts.ToString());

        settings.Reset();
        snapshot.Restore();
        Expect.AreEqual(12, settings.Lower.Value, "Restored again");
        Expect.AreEqual("b", settings.Names.ToString(), "Restored again");
    }

    [Test]
    public static void AListThatWasAssignedAndThenChangedIsRestored()
    {
        var settings = new TestSettings();
        var names = new List<string> { "b" };
        settings.Names.Value = names;
        var snapshot = settings.TakeSnapshot();

        names.Add("c");
        settings.Names.Value = names;
        Expect.AreEqual("b, c", settings.Names.ToString());
        snapshot.Restore();

        Expect.AreEqual("b", settings.Names.ToString());
    }

    [Test]
    public static void RestoringRunsTheCallbacksOnceAllSettingsHaveTheirValues()
    {
        var settings = new TestSettings();
        var snapshot = settings.TakeSnapshot();
        settings.Lower.Value = 50;
        settings.Calls.Clear();

        snapshot.Restore();
        snapshot.Restore();

        Expect.AreEqual("changed 10-20,finished 10-20", string.Join(",", settings.Calls));
    }

    [Test]
    public static void CallbacksCanNotChangeTheRestoredValues()
    {
        var settings = new TestSettings();
        // Bounds that don't fit together, which the callbacks would correct.
        settings.Upper.OnChangeFinished = null;
        settings.Upper.Value = 5;
        var snapshot = settings.TakeSnapshot();

        settings.Lower.Value = 50;
        snapshot.Restore();

        Expect.AreEqual(10, settings.Lower.Value);
        Expect.AreEqual(5, settings.Upper.Value);

        settings.Lower.Value = 30;
        Expect.AreEqual(30, settings.Upper.Value, "Callbacks can change settings again");
    }

    [Test]
    public static void ValuesThatAreNoLongerValidAreRestored()
    {
        var settings = new TestSettings();
        var snapshot = settings.TakeSnapshot();
        settings.Lower.Value = 15;
        settings.Lower.Validator = SettingValidators.InRange(12, 100);

        snapshot.Restore();

        Expect.AreEqual(10, settings.Lower.Value);
    }

    [Test]
    public static void LoadingSettingsIsUndone()
    {
        var settings = new TestSettings();
        var snapshot = settings.TakeSnapshot();

        ScribeRoundTrip.Load("<root><lower>15</lower></root>", settings);
        snapshot.Restore();

        Expect.AreEqual(10, settings.Lower.Value);
        Expect.IsFalse(
            ((ISetting)settings.Lower).IsWaitingForRestart,
            "The value is the one the game was started with"
        );
    }

    [Test]
    public static void AStateRestorerSetsASettingAndUndoesWhatItsCallbacksChanged()
    {
        var settings = new TestSettings();

        using (var restorer = new StateRestorer())
        {
            restorer.Set(settings.Lower, 50);
            restorer.Set(settings.Names, ["b"]);

            Expect.AreEqual(50, settings.Lower.Value);
            Expect.AreEqual(50, settings.Upper.Value, "The callback ran");
            Expect.AreEqual("b", settings.Names.ToString());
        }

        Expect.AreEqual(10, settings.Lower.Value);
        Expect.AreEqual(20, settings.Upper.Value);
        Expect.AreEqual("a", settings.Names.ToString());
    }

    [Test]
    public static void AStateRestorerSetsASettingOutsideASettingsClass()
    {
        var setting = new Setting<int>("number", 1);

        using (var restorer = new StateRestorer())
        {
            restorer.Set(setting, 2);
            Expect.AreEqual(2, setting.Value);
        }

        Expect.AreEqual(1, setting.Value);
    }

    [Test]
    public static void AStateRestorerRejectsAValueThatIsNotValid()
    {
        var settings = new TestSettings();
        settings.Lower.Validator = SettingValidators.InRange(0, 100);
        using var restorer = new StateRestorer();

        _ = Expect.Throws<ArgumentException>(() => restorer.Set(settings.Lower, 101));

        Expect.AreEqual(10, settings.Lower.Value);
    }
}
