/// <summary>
/// Tracks the live mission score (kills, retrieval bonus, time/par + no-death bonuses on success) and
/// finalises it on mission end, persisting a new high score via SaveSystem. Listens to gameplay events;
/// the final score is handed back to MissionManager which routes it into MissionCompleteEvent.
/// Persistent singleton; reset per level by LevelController.
/// </summary>
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Utilities;

namespace TankSandbox.GameFlow
{
    public class ScoreManager : Singleton<ScoreManager>
    {
        [Header("Scoring")]
        [SerializeField] private int _killPointsTank = 100;
        [SerializeField] private int _killPointsTurret = 150;
        [SerializeField] private int _retrievalBonus = 250;
        [SerializeField] private int _noDeathBonus = 300;
        [SerializeField] private float _timeBonusPerSecond = 5f;

        public int CurrentScore { get; private set; }
        public int HighScore => SaveSystem.Load().HighScore;

        private LevelDefinition _level;
        private float _startTime;
        private bool _active;

        private void OnEnable()
        {
            EventBus.Subscribe<EnemyDestroyedEvent>(OnEnemyDestroyed);
            EventBus.Subscribe<ItemRetrievedEvent>(OnItemRetrieved);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<EnemyDestroyedEvent>(OnEnemyDestroyed);
            EventBus.Unsubscribe<ItemRetrievedEvent>(OnItemRetrieved);
        }

        public void BeginLevel(LevelDefinition level)
        {
            _level = level;
            CurrentScore = 0;
            _startTime = Time.time; // scaled time: excludes paused/briefing
            _active = true;
        }

        private void OnEnemyDestroyed(EnemyDestroyedEvent e)
        {
            if (!_active) return;
            CurrentScore += e.EnemyType == "turret" ? _killPointsTurret : _killPointsTank;
        }

        private void OnItemRetrieved(ItemRetrievedEvent e)
        {
            if (!_active) return;
            CurrentScore += _retrievalBonus;
        }

        /// <summary>Locks in the final score, applies success bonuses, and persists a new high score.</summary>
        public int Finalize(bool success)
        {
            if (!_active) return CurrentScore;
            _active = false;

            if (success)
            {
                float elapsed = Time.time - _startTime;
                float par = _level != null ? _level.parTimeSeconds : 0f;
                if (par > 0f && elapsed < par)
                    CurrentScore += Mathf.RoundToInt((par - elapsed) * _timeBonusPerSecond);
                CurrentScore += _noDeathBonus; // reaching success means the player survived
            }

            var save = SaveSystem.Load();
            if (CurrentScore > save.HighScore)
            {
                save.HighScore = CurrentScore;
                SaveSystem.Save(save);
            }
            return CurrentScore;
        }
    }
}
