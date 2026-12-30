// GameLifecycleTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using System.Diagnostics;
using DevTools.Testing;
using ilyvion.LaboratoryMod;
using RimWorld.Planet;

namespace ilyvion.Laboratory.Tests;

/// <summary>
/// Records the callbacks of <see cref="GameLifecycle"/>, both as a mod that overrides the methods of
/// <see cref="IlyvionMod"/> and as a handler of the events.
/// </summary>
internal sealed class LifecycleRecorder : IDisposable
{
    // The game makes one of these itself when it starts, as it does for every mod class, so it needs
    // a constructor that only takes the content.
    private sealed class RecordingMod(ModContentPack content) : IlyvionMod(content)
    {
        private readonly List<string> calls = [];

        internal RecordingMod(ModContentPack content, List<string> calls)
            : this(content)
        {
            this.calls = calls;
        }

        protected internal override void OnNewGameStarted(Game game) =>
            calls.Add(Describe("new game", game));

        protected internal override void OnGameLoaded(Game game) =>
            calls.Add(Describe("loaded", game));

        protected internal override void OnGameEnding(Game game) =>
            calls.Add(Describe("ending", game));

        protected internal override void OnMainMenuReached() => calls.Add(DescribeMenu());

        protected internal override void OnMapReady(Map map) => calls.Add(Describe("ready", map));

        protected internal override void OnMapRemoved(Map map) =>
            calls.Add(Describe("removed", map));

        protected internal override void OnQuitting() => calls.Add("quitting");
    }

    internal List<string> OverrideCalls { get; } = [];

    internal List<string> EventCalls { get; } = [];

    private readonly Mod _gamesMod;

    internal LifecycleRecorder()
    {
        _gamesMod = LoadedModManager.runningModClasses[typeof(RecordingMod)];
        LoadedModManager.runningModClasses[typeof(RecordingMod)] = new RecordingMod(
            IlyvionModTests.CreateMod().Content,
            OverrideCalls
        );
        GameLifecycle.NewGameStarted += OnNewGameStarted;
        GameLifecycle.GameLoaded += OnGameLoaded;
        GameLifecycle.GameEnding += OnGameEnding;
        GameLifecycle.MainMenuReached += OnMainMenuReached;
        GameLifecycle.MapReady += OnMapReady;
        GameLifecycle.MapRemoved += OnMapRemoved;
        GameLifecycle.Quitting += OnQuitting;
    }

    public void Dispose()
    {
        LoadedModManager.runningModClasses[typeof(RecordingMod)] = _gamesMod;
        GameLifecycle.NewGameStarted -= OnNewGameStarted;
        GameLifecycle.GameLoaded -= OnGameLoaded;
        GameLifecycle.GameEnding -= OnGameEnding;
        GameLifecycle.MainMenuReached -= OnMainMenuReached;
        GameLifecycle.MapReady -= OnMapReady;
        GameLifecycle.MapRemoved -= OnMapRemoved;
        GameLifecycle.Quitting -= OnQuitting;
    }

    private void OnNewGameStarted(Game game) => EventCalls.Add(Describe("new game", game));

    private void OnGameLoaded(Game game) => EventCalls.Add(Describe("loaded", game));

    private void OnGameEnding(Game game) => EventCalls.Add(Describe("ending", game));

    private void OnMainMenuReached() => EventCalls.Add(DescribeMenu());

    private void OnMapReady(Map map) => EventCalls.Add(Describe("ready", map));

    private void OnMapRemoved(Map map) => EventCalls.Add(Describe("removed", map));

    private void OnQuitting() => EventCalls.Add("quitting");

    // Goes through the game's maps and components, which are gone once it has been taken apart.
    private static string Describe(string call, Game game) =>
        $"{call}, current: {game == Current.Game}, "
        + $"maps with components: {game.Maps.Count(m => m.components?.Count > 0)}";

    private static string Describe(string call, Map map) =>
        $"map {call}, in game: {Current.Game.Maps.Contains(map)}, "
        + $"has components: {map.components?.Count > 0}";

    private static string DescribeMenu() => $"menu, game: {Current.Game != null}";

    internal void ExpectCalls(params string[] expected)
    {
        var text = string.Join("\n", expected);
        Expect.AreEqual(text, string.Join("\n", OverrideCalls));
        Expect.AreEqual(text, string.Join("\n", EventCalls));
        OverrideCalls.Clear();
        EventCalls.Clear();
    }
}

/// <summary>
/// The tests can't close the game, so they call what the game calls then, and check separately that
/// it does.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class GameLifecycleQuittingTests
{
    [Test]
    public static void QuittingRunsTheCallbacksAndThenTheWaitingActionsThatAskForIt()
    {
        using var recorder = new LifecycleRecorder();
        Debouncer saving = new(() => recorder.EventCalls.Add("saving"), delaySeconds: 1000f)
        {
            RunsWhenQuitting = true,
        };
        Debouncer other = new(() => recorder.EventCalls.Add("other"), delaySeconds: 1000f);
        void RequestsSaving()
        {
            saving.Request();
        }
        other.Request();
        GameLifecycle.Quitting += RequestsSaving;
        try
        {
            GameLifecycle.Notify_Quitting();
        }
        finally
        {
            GameLifecycle.Quitting -= RequestsSaving;
            other.Cancel();
        }

        Expect.AreEqual("quitting", string.Join(", ", recorder.OverrideCalls));
        Expect.AreEqual("quitting, saving", string.Join(", ", recorder.EventCalls));
    }

    // The game makes the mod classes again when the player changes the language.
    [Test]
    public static void TheGameReportsQuittingOnceEvenIfTheModClassIsMadeAgain()
    {
        Expect.AreEqual(1, OwnListeners().Count);

        QuitDetection.Start(message => Test.Fail(message));

        Expect.AreEqual(1, OwnListeners().Count);
    }

    /// <summary>Runs what the game runs of this mod when it closes.</summary>
    internal static void SimulateQuitting() => OwnListeners().Single()();

    private static List<Action> OwnListeners()
    {
#if v1_7_OR_GREATER
        var handlers = (Action)
            AccessTools
                .Field(typeof(Waylith.Runtime.WaylithAppState), "ShuttingDown")!
                .GetValue(Waylith.Runtime.WaylithRuntime.Current!.App)!;
#else
        var handlers = (Action)AccessTools.Field(typeof(Application), "quitting")!.GetValue(null)!;
#endif
        Assembly[] own = [typeof(GameLifecycle).Assembly, typeof(QuitDetection).Assembly];
        return
        [
            .. handlers
                .GetInvocationList()
                .Cast<Action>()
                .Where(handler => own.Contains(handler.Method.DeclaringType!.Assembly)),
        ];
    }
}

/// <summary>
/// The test runner makes the fixture before it generates a game of its own for it and goes back to
/// the main menu, so the recorder sees all of that.
/// </summary>
[TestFixture(TestType.PostGameExit)]
internal sealed class GameLifecycleNewGameTests : IWorldGeneration, IDisposable
{
    private readonly LifecycleRecorder _recorder = new();

    WorldGenerationSettings IWorldGeneration.WorldGenerationSettings => new();

    [OneTimeTearDown]
    public void Dispose() => _recorder.Dispose();

    [Test]
    public void PlayingANewGameAndGoingToTheMainMenuIsReported()
    {
        // An earlier fixture's game can end first.
        var start = _recorder.EventCalls.FindIndex(c =>
            c.StartsWith("new game", StringComparison.Ordinal)
        );
        Expect.IsTrue(start >= 0);
        _recorder.EventCalls.RemoveRange(0, Math.Max(start, 0));
        _recorder.OverrideCalls.RemoveRange(0, Math.Max(start, 0));

        _recorder.ExpectCalls(
            "new game, current: True, maps with components: 1",
            "map ready, in game: True, has components: True",
            "ending, current: True, maps with components: 1",
            "menu, game: False"
        );
    }
}

[TestFixture(TestType.Playing)]
[ExecutionPriority(DevTools.Testing.Priority.Last)]
internal sealed class GameLifecycleInGameTests : IWorldGeneration
{
    private const string SaveName = "Laboratory_GameLifecycleInGameTests";
    private const int LoadTimeoutSeconds = 120;

    WorldGenerationSettings IWorldGeneration.WorldGenerationSettings => new();

    // Generates a map, passes it to the action, and removes it if the action hasn't.
    internal static void WithNewMap(Action<Map> action)
    {
        var settlement = (Settlement)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Settlement);
        settlement.Tile = Enumerable
            .Range(0, Find.WorldGrid.TilesCount)
            .First(tile => !Find.WorldObjects.AnyWorldObjectAt(tile));
        settlement.SetFaction(Faction.OfPlayer);
        Find.WorldObjects.Add(settlement);
        try
        {
            var map = MapGenerator.GenerateMap(
                new(50, 1, 50),
                settlement,
                Find.CurrentMap.generatorDef
            );
            try
            {
                action(map);
            }
            finally
            {
                if (Current.Game.Maps.Contains(map))
                {
                    Current.Game.DeinitAndRemoveMap(map, notifyPlayer: false);
                }
            }
        }
        finally
        {
            if (!settlement.Destroyed)
            {
                settlement.Destroy();
            }
        }
    }

    [Test]
    public static void GeneratingAndRemovingAMapIsReported()
    {
        using var recorder = new LifecycleRecorder();
        WithNewMap(map =>
        {
            recorder.ExpectCalls("map ready, in game: True, has components: True");

            Current.Game.DeinitAndRemoveMap(map, notifyPlayer: false);
            recorder.ExpectCalls("map removed, in game: False, has components: True");
        });
    }

    [Test]
    public static void ActionsForTheNextMapRunOnceAfterTheHandlers()
    {
        List<string> calls = [];
        List<Map> maps = [];
        void Handler(Map map)
        {
            calls.Add("handler");
        }
        void QueuesAnother(Map map)
        {
            maps.Add(map);
            calls.Add("first");
            GameLifecycle.RunOnNextMapReady(_ => calls.Add("queued by first"));
        }

        GameLifecycle.RunOnNextMapReady(QueuesAnother);
        GameLifecycle.RunOnNextMapReady(_ => calls.Add("second"));
        GameLifecycle.MapReady += Handler;
        try
        {
            Expect.AreEqual(0, calls.Count);
            WithNewMap(map =>
            {
                Expect.AreEqual("handler, first, second", string.Join(", ", calls));
                Expect.IsTrue(maps.Single() == map);
            });

            calls.Clear();
            WithNewMap(_ => Expect.AreEqual("handler, queued by first", string.Join(", ", calls)));

            calls.Clear();
            WithNewMap(_ => Expect.AreEqual("handler", string.Join(", ", calls)));
        }
        finally
        {
            GameLifecycle.MapReady -= Handler;
        }
    }

    [Test]
    public static void QueuingNullForTheNextMapThrowsRightAway() =>
        _ = Expect.Throws<ArgumentNullException>(() => GameLifecycle.RunOnNextMapReady(null!));

    [Test]
    [ExecutionPriority(DevTools.Testing.Priority.Last)]
    public static IEnumerator LoadingASaveIsReported()
    {
        using var restorer = new StateRestorer();
        restorer.Set(() => Prefs.PauseOnLoad, v => Prefs.PauseOnLoad = v, true);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        var lastSavedMods = LastSavedModsTests.UseTempFile(restorer);
        using var recorder = new LifecycleRecorder();
        try
        {
            GameDataSaveLoader.SaveGame(SaveName);
            Expect.IsTrue(File.Exists(lastSavedMods), "Saving keeps the versions of the mods");
            GameDataSaveLoader.LoadGame(SaveName);
            var loading = Stopwatch.StartNew();
            while (
                Current.ProgramState != ProgramState.Playing
                || LongEventHandler.AnyEventNowOrWaiting
            )
            {
                if (loading.Elapsed.TotalSeconds > LoadTimeoutSeconds)
                {
                    Test.Fail("Timed out loading the save.");
                    yield break;
                }
                yield return null;
            }

            recorder.ExpectCalls(
                "ending, current: True, maps with components: 1",
                "loaded, current: True, maps with components: 1",
                "map ready, in game: True, has components: True"
            );
            // The save has the versions of the mods, which are still the same.
            Expect.AreEqual(
                "No changes found",
                string.Join("\n", SavedModVersions.Changes!.ReportSection.Items)
            );
        }
        finally
        {
            File.Delete(GenFilePaths.FilePathForSavedGame(SaveName));
        }
    }
}
