// GameEndClearingTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using Verse.Profile;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.MainMenu)]
internal sealed class GameEndClearingTests
{
    [ClearOnGameEnd]
    private static readonly List<int> MarkedList = [];

    private static readonly GameScoped<List<int>> ScopedList = new(() => []);

    [Test]
    public static void ClearingAllMapsAndTheWorldClearsWhatModsHaveMarked() =>
        LeavingGameCoroutinesTests.WithGame(_ =>
        {
            MarkedList.Add(1);
            ScopedList.Value.Add(1);

            MemoryUtility.ClearAllMapsAndWorld();

            Expect.AreEqual(0, MarkedList.Count);
            Expect.AreEqual(0, ScopedList.Value.Count);
        });
}
