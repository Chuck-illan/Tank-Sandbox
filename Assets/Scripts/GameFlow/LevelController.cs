/// <summary>
/// Top-level campaign orchestrator. Walks a LevelSequence using the persisted currentLevel index and,
/// for each level, drives the whole start sequence: finds the scene MapGenerator and calls
/// Generate(seed, difficulty, forcedBiome) — which fires MapGeneratedEvent → PlayerSpawner — then
/// initialises ScoreManager, GameManager (Playing), MissionManager (Briefing), and WaveSpawner. Retry
/// reloads the same index; Next advances (or completes the campaign). Persistent singleton.
///
/// Lifecycle note: this and MissionManager/ScoreManager/WaveSpawner are DontDestroyOnLoad singletons
/// wired in the Gameplay scene (where their LevelSequence/prefab assets live). They re-resolve scene
/// objects (MapGenerator) on every StartLevel, so they survive scene reloads. For the alpha the menus
/// are in-scene canvas panels (single-scene loop); a dedicated MainMenu/Bootstrap scene split via
/// SceneLoader is a documented future step.
/// </summary>
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Utilities;
using TankSandbox.World;

namespace TankSandbox.GameFlow
{
    public class LevelController : Singleton<LevelController>
    {
        [SerializeField] private LevelSequence _sequence;

        public int CurrentIndex { get; private set; }
        public MapData CurrentMap { get; private set; }
        public bool CanAdvance { get; private set; }
        public LevelSequence Sequence => _sequence;
        public LevelDefinition CurrentLevel => _sequence != null ? _sequence.GetLevel(CurrentIndex) : null;

        protected override void Awake()
        {
            base.Awake();
            EnsureSequence();
            int saved = SaveSystem.Load().CurrentLevel;
            int max = _sequence != null ? Mathf.Max(0, _sequence.Count - 1) : 0;
            CurrentIndex = Mathf.Clamp(saved, 0, max);
        }

        /// <summary>
        /// Resolves the campaign even if the inspector reference is missing (e.g. an auto-created
        /// singleton, or GameFlowSystems not wired) by loading it from Resources/Campaign.
        /// </summary>
        private void EnsureSequence()
        {
            if (_sequence == null) _sequence = Resources.Load<LevelSequence>("Campaign");
        }

        private void OnEnable()  => EventBus.Subscribe<MissionCompleteEvent>(OnMissionComplete);
        private void OnDisable() => EventBus.Unsubscribe<MissionCompleteEvent>(OnMissionComplete);

        /// <summary>Starts the menu-selected / saved level. Used by the Main Menu Start button.</summary>
        public void StartSavedLevel() => StartLevel(CurrentIndex);

        public void StartLevel(int index)
        {
            EnsureSequence();
            if (_sequence == null) { Debug.LogError("[LevelController] No LevelSequence assigned (and none at Resources/Campaign)."); return; }
            var level = _sequence.GetLevel(index);
            if (level == null) { Debug.LogError($"[LevelController] No level at index {index}."); return; }

            CurrentIndex = index;
            CanAdvance = false;
            PersistIndex();

            var generator = Object.FindFirstObjectByType<MapGenerator>();
            if (generator == null) { Debug.LogError("[LevelController] No MapGenerator in the active scene."); return; }

            int seed = level.ResolveSeed();
            generator.Generate(seed, level.difficulty, level.forcedBiome); // -> MapGeneratedEvent -> player spawns
            CurrentMap = generator.LastResult;

            EventBus.Publish(new LevelStartedEvent { LevelId = level.levelId, Index = index, Difficulty = level.difficulty });

            ScoreManager.Instance?.BeginLevel(level);
            GameManager.Instance?.StartMission();                              // GameState -> Playing
            MissionManager.Instance?.BeginMission(level.mission, CurrentMap);  // MissionPhase -> Briefing (frozen)
            WaveSpawner.Instance?.BeginLevel(level.waveSchedule, CurrentMap);  // place defenders + turrets
        }

        public void RestartLevel() => StartLevel(CurrentIndex);

        public void AdvanceLevel()
        {
            if (_sequence != null && _sequence.HasNext(CurrentIndex))
                StartLevel(CurrentIndex + 1);
            else
            {
                Debug.Log("[LevelController] Campaign complete.");
                GameManager.Instance?.ReturnToMainMenu();
            }
        }

        private void OnMissionComplete(MissionCompleteEvent e)
        {
            if (e.Success)
                CanAdvance = _sequence != null && _sequence.HasNext(CurrentIndex);
        }

        private void PersistIndex()
        {
            var save = SaveSystem.Load();
            save.CurrentLevel = CurrentIndex;
            SaveSystem.Save(save);
        }
    }
}
