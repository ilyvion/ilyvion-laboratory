// NumericFieldTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.UI;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class NumericFieldTests
{
    private sealed class SettingsHarness : IExposable
    {
        public NumericField<int> Port = new(1000);

        public void ExposeData() => Scribe_Values.Look(ref Port.Value, "port", 1000);
    }

    [Test]
    public static void BufferIsRebuiltWhenSettingsAreLoaded()
    {
        var saved = new SettingsHarness();
        saved.Port.Value = 3294;
        var loaded = new SettingsHarness();
        Expect.AreEqual("1000", loaded.Port.Buffer);

        ScribeRoundTrip.Run(saved, loaded);

        Expect.AreEqual(3294, loaded.Port.Value);
        Expect.AreEqual("3294", loaded.Port.Buffer);
    }
}
