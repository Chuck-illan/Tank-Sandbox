/// <summary>
/// The mission phase state machine: Briefing → Infiltrate → Extract → Succeeded/Failed. Builds the
/// objectives from a MissionDefinition (via ObjectiveTracker), spawns the objective item + extraction
/// zone, and drives the key beat: when the item is retrieved it transitions to Extract and tells
/// WaveSpawner to launch the alert escalation. Resolves the mission (score + GameManager.EndMission)
/// on extraction success, player death, or time-limit expiry. Persistent singleton; re-initialised per
/// level by LevelController. Communicates outward via EventBus; uses ObjectiveTracker + singleton seams.
/// </summary>
using System.Collections.Generic;
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Utilities;
using TankSandbox.World;
using TankSandbox.GameFlow.Objectives;

namespace TankSandbox.GameFlow
{
    public enum MissionPhase { None, Briefing, Infiltrate, Extract, Succeeded, Failed }

    public class MissionManager : Singleton<MissionManager>
    {
        [SerializeField] private GameObject _objectiveItemPrefab;
        [SerializeField] private GameObject _extractionZonePrefab;

        public MissionPhase Phase { get; private set; } = MissionPhase.None;
        public ObjectiveTracker Tracker { get; } = new ObjectiveTracker();
        public string BriefingText => _mission != null ? _mission.briefingText : "";

        private MissionDefinition _mission;
        private float _missionTimer;
        private bool _resolved;
        private string _retrieveId, _extractId;
        private GameObject _itemInstance, _zoneInstance;

        protected override void Awake()
        {
            base.Awake();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<ItemRetrievedEvent>(OnItemRetrieved);
            EventBus.Subscribe<PlayerDiedEvent>(OnPlayerDied);
            Tracker.AllRequiredCompleted += OnAllRequiredCompleted;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ItemRetrievedEvent>(OnItemRetrieved);
            EventBus.Unsubscribe<PlayerDiedEvent>(OnPlayerDied);
            Tracker.AllRequiredCompleted -= OnAllRequiredCompleted;
        }

        /// <summary>Called by LevelController to (re)start a mission. Enters Briefing (time frozen).</summary>
        public void BeginMission(MissionDefinition mission, MapData map)
        {
            Cleanup();
            _mission = mission;
            _resolved = false;
            _missionTimer = 0f;

            // Resilience: resolve prefabs from Resources if the inspector refs are missing.
            if (_objectiveItemPrefab == null) _objectiveItemPrefab = Resources.Load<GameObject>("ObjectiveItem");
            if (_extractionZonePrefab == null) _extractionZonePrefab = Resources.Load<GameObject>("ExtractionZone");

            if (map != null)
            {
                if (_objectiveItemPrefab != null)
                    _itemInstance = Instantiate(_objectiveItemPrefab, V3(map.ObjectivePoint), Quaternion.identity);
                if (_extractionZonePrefab != null)
                    _zoneInstance = Instantiate(_extractionZonePrefab, V3(map.ExtractionPoint), Quaternion.identity);
            }

            Tracker.SetObjectives(BuildObjectives(mission, map));
            SetPhase(MissionPhase.Briefing);
            Time.timeScale = 0f; // frozen until the player dismisses the briefing
        }

        /// <summary>Called by the BriefingPanel to start play.</summary>
        public void BeginInfiltrate()
        {
            if (Phase != MissionPhase.Briefing) return;
            Time.timeScale = 1f;
            SetPhase(MissionPhase.Infiltrate);
        }

        /// <summary>Called by ExtractionZone when the player extracts with the item.</summary>
        public void NotifyExtractionReached()
        {
            if (Phase != MissionPhase.Extract) return;
            Tracker.CompleteById(_extractId);
        }

        private void Update()
        {
            if (Phase != MissionPhase.Infiltrate && Phase != MissionPhase.Extract) return;

            _missionTimer += Time.deltaTime;
            Tracker.Tick(Time.deltaTime);

            if (_mission != null && _mission.timeLimitSeconds > 0f && _missionTimer >= _mission.timeLimitSeconds)
                Resolve(false);
        }

        // ── Transitions ───────────────────────────────────────────────────────

        private void OnItemRetrieved(ItemRetrievedEvent e)
        {
            if (Phase != MissionPhase.Infiltrate) return;
            Tracker.CompleteById(_retrieveId);
            SetPhase(MissionPhase.Extract);                 // the key beat
            WaveSpawner.Instance?.TriggerAlertWave();        // base goes loud
        }

        private void OnAllRequiredCompleted() => Resolve(true);

        private void OnPlayerDied(PlayerDiedEvent e) => Resolve(false);

        private void Resolve(bool success)
        {
            if (_resolved) return;
            _resolved = true;

            SetPhase(success ? MissionPhase.Succeeded : MissionPhase.Failed);
            WaveSpawner.Instance?.StopSpawning();

            int score = ScoreManager.Instance != null ? ScoreManager.Instance.Finalize(success) : 0;
            GameManager.Instance?.EndMission(success, score);
        }

        private List<MissionObjective> BuildObjectives(MissionDefinition mission, MapData map)
        {
            var list = new List<MissionObjective>();
            _retrieveId = _extractId = null;
            if (mission == null) return list;

            Vector2 objective = map != null ? map.ObjectivePoint : Vector2.zero;
            Vector2 extraction = map != null ? map.ExtractionPoint : Vector2.zero;

            foreach (var spec in mission.objectives)
            {
                switch (spec.kind)
                {
                    case ObjectiveKind.RetrieveItem:
                        _retrieveId = spec.objectiveId;
                        list.Add(new RetrieveItemObjective(spec.objectiveId, spec.description, spec.isRequired, objective));
                        break;
                    case ObjectiveKind.ReachExtraction:
                        _extractId = spec.objectiveId;
                        list.Add(new ReachZoneObjective(spec.objectiveId, spec.description, spec.isRequired, extraction, true));
                        break;
                    case ObjectiveKind.EliminateTargets:
                        list.Add(new EliminateTargetsObjective(spec.objectiveId, spec.description, spec.isRequired, Mathf.RoundToInt(spec.amount)));
                        break;
                    case ObjectiveKind.Survive:
                        list.Add(new SurviveObjective(spec.objectiveId, spec.description, spec.isRequired, spec.amount));
                        break;
                }
            }
            return list;
        }

        private void SetPhase(MissionPhase next)
        {
            if (Phase == next) return;
            var prev = Phase;
            Phase = next;
            EventBus.Publish(new MissionPhaseChangedEvent { Previous = prev, Current = next });
        }

        private void Cleanup()
        {
            Tracker.Clear();
            if (_itemInstance != null) Destroy(_itemInstance);
            if (_zoneInstance != null) Destroy(_zoneInstance);
            _itemInstance = _zoneInstance = null;
        }

        private static Vector3 V3(Vector2 p) => new Vector3(p.x, p.y, 0f);
    }
}
