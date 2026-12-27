// SettingsInSceneTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ilyvion.Laboratory.Tests;

/// <summary>Setting declared settings with a <see cref="TestScene"/>.</summary>
[TestFixture(TestType.Playing)]
internal sealed class SettingsInSceneTests
{
    [Test]
    public static void ASceneSetsASettingUntilItIsDisposed()
    {
        var setting = new Setting<int>("number", 1);

        using (var scene = new TestScene(Find.CurrentMap))
        {
            scene.Set(setting, 2);
            Expect.AreEqual(2, setting.Value);
        }

        Expect.AreEqual(1, setting.Value);
    }
}
