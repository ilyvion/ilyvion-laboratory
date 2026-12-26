// MapExtensionsTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;
using ilyvion.Laboratory.Extensions;

namespace ilyvion.Laboratory.Tests;

[TestFixture(TestType.Playing)]
internal sealed class MapExtensionsTests : IWorldGeneration
{
    WorldGenerationSettings IWorldGeneration.WorldGenerationSettings => new();

    // Runs the action while the map lacks the component, so that only a cache can still return it.
    private static void WithoutComponent(Map map, MapComponent component, Action action)
    {
        var index = map.components.IndexOf(component);
        map.components.RemoveAt(index);
        try
        {
            action();
        }
        finally
        {
            map.components.Insert(index, component);
        }
    }

    private static bool IsCached(Map map)
    {
        var isCached = false;
        WithoutComponent(
            map,
            map.GetComponent<RoadInfo>(),
            () => isCached = map.GetCachedComponent<RoadInfo>() != null
        );
        return isCached;
    }

    [Test]
    public static void AComponentIsRememberedUntilTheCachesAreCleared()
    {
        var map = Find.CurrentMap;
        MapComponentCaches.Clear();
        Expect.IsFalse(IsCached(map));

        Expect.IsTrue(map.GetCachedComponent<RoadInfo>() == map.GetComponent<RoadInfo>());
        Expect.IsTrue(IsCached(map));

        MapComponentCaches.Clear();
        Expect.IsFalse(IsCached(map));
    }

    [Test]
    public static void ComponentsOfDifferentTypesAreKeptApart()
    {
        var map = Find.CurrentMap;

        for (var i = 0; i < 2; i++)
        {
            Expect.IsTrue(map.GetCachedComponent<RoadInfo>() == map.GetComponent<RoadInfo>());
            Expect.IsTrue(map.GetCachedComponent<WaterInfo>() == map.GetComponent<WaterInfo>());
        }
    }

    [Test]
    public static void EachMapGetsItsOwnComponentAndARemovedMapIsForgotten()
    {
        var first = Find.CurrentMap;
        GameLifecycleInGameTests.WithNewMap(second =>
        {
            for (var i = 0; i < 2; i++)
            {
                Expect.IsTrue(first.GetCachedComponent<RoadInfo>()?.map == first);
                Expect.IsTrue(second.GetCachedComponent<RoadInfo>()?.map == second);
            }
            Expect.IsTrue(IsCached(second));

            Current.Game.DeinitAndRemoveMap(second, notifyPlayer: false);
            Expect.IsFalse(IsCached(second));
        });
    }

    // The game replaces a map's components while it loads a save.
    [Test]
    public static void AComponentIsNotRememberedWhileASaveIsBeingLoaded()
    {
        var map = Find.CurrentMap;
        MapComponentCaches.Clear();
        var previousMode = Scribe.mode;
        Scribe.mode = LoadSaveMode.LoadingVars;
        try
        {
            Expect.IsTrue(map.GetCachedComponent<RoadInfo>() == map.GetComponent<RoadInfo>());
        }
        finally
        {
            Scribe.mode = previousMode;
        }

        Expect.IsFalse(IsCached(map));
    }

    [Test]
    public static void ANullMapThrows() =>
        _ = Expect.Throws<ArgumentNullException>(() => ((Map)null!).GetCachedComponent<RoadInfo>());
}

/// <summary>
/// The test runner makes the fixture before it generates a game of its own for it and goes back to
/// the main menu, so what is looked up in that game must be gone in the test.
/// </summary>
[TestFixture(TestType.PostGameExit)]
internal sealed class MapComponentCacheGameEndTests : IWorldGeneration, IDisposable
{
    private Map? _map;

    public MapComponentCacheGameEndTests()
    {
        GameLifecycle.GameEnding += OnGameEnding;
    }

    WorldGenerationSettings IWorldGeneration.WorldGenerationSettings => new();

    [OneTimeTearDown]
    public void Dispose() => GameLifecycle.GameEnding -= OnGameEnding;

    private void OnGameEnding(Game game)
    {
        _map = game.Maps[0];
        _ = _map.GetCachedComponent<RoadInfo>();
    }

    [Test]
    public void TheMapsOfAGameThatEndedAreForgotten()
    {
        Expect.IsTrue(_map != null);
        // The game has set the list to null, which a search of it can't handle.
        _map!.components = [];
        Expect.IsTrue(_map.GetCachedComponent<RoadInfo>() == null);
    }
}
