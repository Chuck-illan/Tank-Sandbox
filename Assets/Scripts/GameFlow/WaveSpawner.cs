/// <summary>
/// Spawns the enemy opposition for a level — REPLACES the temporary EnemyTestSpawner. On level start it
/// places TurretStructures at MapData.turretPositions and initial defender tanks at
/// MapData.enemySpawnPositions, then runs timed reinforcement waves. When MissionManager reports the
/// item retrieved it launches the ALERT wave, spawning reinforcements that converge on the player to
/// make the fight-out harder. Enemy tanks are pooled via ObjectPool (consistent with projectiles) and
/// returned on death; spawn positions are validated against WorldManager.IsPassable and nudged if walled.
/// Persistent singleton; re-initialised per level by LevelController.
/// </summary>
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Utilities;
using TankSandbox.World;
using TankSandbox.Entities;
using TankSandbox.Combat;

namespace TankSandbox.GameFlow
{
    public class WaveSpawner : Singleton<WaveSpawner>
    {
        [SerializeField] private GameObject _enemyTankPrefab;
        [SerializeField] private GameObject _turretPrefab;
        [Tooltip("Prewarm this many pooled enemy tanks on level start.")]
        [SerializeField] private int _enemyPrewarm = 8;

        private ObjectPool<EnemyTank> _enemyPool;
        private readonly List<EnemyTank> _activeEnemies = new List<EnemyTank>();
        private readonly List<GameObject> _turrets = new List<GameObject>();

        private WaveSchedule _schedule;
        private MapData _map;
        private int _waveIndex;
        private bool _spawning;

        public int RemainingEnemies => _activeEnemies.Count;

        private void OnEnable()  => EventBus.Subscribe<EnemyDestroyedEvent>(OnEnemyDestroyed);
        private void OnDisable() => EventBus.Unsubscribe<EnemyDestroyedEvent>(OnEnemyDestroyed);

        // ── Level lifecycle ───────────────────────────────────────────────────

        public void BeginLevel(WaveSchedule schedule, MapData map)
        {
            StopSpawning();
            ClearAll();

            _schedule = schedule;
            _map = map;
            _waveIndex = 0;
            _spawning = true;
            EnsurePool();

            if (map != null)
            {
                foreach (var pos in map.TurretPositions) SpawnTurret(pos);
                foreach (var pos in map.EnemySpawnPositions) SpawnEnemy(pos);
            }

            EventBus.Publish(new WaveStartedEvent { WaveIndex = 0, IsAlert = false });

            if (schedule != null && schedule.reinforcements != null)
                foreach (var wave in schedule.reinforcements)
                    StartCoroutine(ReinforcementRoutine(wave));
        }

        /// <summary>The escalation wave fired by MissionManager on item retrieval.</summary>
        public void TriggerAlertWave()
        {
            if (!_spawning || _schedule == null || _schedule.alertWave == null) return;

            _waveIndex++;
            int count = ScaledCount(_schedule.alertWave.enemyTankCount);
            for (int i = 0; i < count; i++) SpawnEnemy(AlertSpawnPosition(i, count));

            EventBus.Publish(new WaveStartedEvent { WaveIndex = _waveIndex, IsAlert = true });
        }

        public void StopSpawning()
        {
            _spawning = false;
            StopAllCoroutines();
        }

        public void ClearAll()
        {
            EnsurePool();
            foreach (var e in _activeEnemies.ToArray())
                if (e != null && _enemyPool != null) _enemyPool.Return(e); // return without counting as a kill
            _activeEnemies.Clear();

            foreach (var t in _turrets)
                if (t != null) Destroy(t);
            _turrets.Clear();
        }

        // ── Spawning ──────────────────────────────────────────────────────────

        private IEnumerator ReinforcementRoutine(WaveDefinition wave)
        {
            yield return new WaitForSeconds(wave.spawnDelay);
            if (!_spawning) yield break;

            _waveIndex++;
            int count = ScaledCount(wave.enemyTankCount);
            for (int i = 0; i < count; i++) SpawnEnemy(AlertSpawnPosition(i, count));
            EventBus.Publish(new WaveStartedEvent { WaveIndex = _waveIndex, IsAlert = false });
        }

        private void SpawnEnemy(Vector2 position)
        {
            EnsurePool();
            if (_enemyPool == null) return;

            Vector2 valid = NearestPassable(position);
            EnemyTank enemy = _enemyPool.Get();
            enemy.transform.position = new Vector3(valid.x, valid.y, 0f);
            enemy.ResetForSpawn();
            _activeEnemies.Add(enemy);
        }

        private void SpawnTurret(Vector2 position)
        {
            if (_turretPrefab == null) return;
            Vector2 valid = NearestPassable(position);
            _turrets.Add(Instantiate(_turretPrefab, new Vector3(valid.x, valid.y, 0f), Quaternion.identity));
        }

        private void EnsurePool()
        {
            if (_enemyPool != null || _enemyTankPrefab == null) return;
            _enemyPool = new ObjectPool<EnemyTank>(CreateEnemy, parent: transform);
            _enemyPool.PreWarm(Mathf.Max(0, _enemyPrewarm));
        }

        private EnemyTank CreateEnemy()
        {
            var go = Instantiate(_enemyTankPrefab);
            var enemy = go.GetComponent<EnemyTank>();
            if (enemy != null) enemy.SetPoolReturn(ReturnEnemy);
            return enemy;
        }

        private void ReturnEnemy(EnemyTank enemy)
        {
            _activeEnemies.Remove(enemy);
            _enemyPool?.Return(enemy);
        }

        private void OnEnemyDestroyed(EnemyDestroyedEvent e)
        {
            // Active-list bookkeeping is handled by the pool-return path; nothing else needed here.
        }

        // ── Position helpers ──────────────────────────────────────────────────

        private int ScaledCount(int baseCount)
        {
            float difficulty = _map != null ? _map.Difficulty : 0f;
            float scale = _schedule != null ? _schedule.difficultyCountScale : 1f;
            return Mathf.Max(1, Mathf.RoundToInt(baseCount * (1f + difficulty * scale)));
        }

        /// <summary>Alert/reinforcement spawn: a ring around the player (converging) or the base.</summary>
        private Vector2 AlertSpawnPosition(int index, int count)
        {
            Transform target = TargetingService.Instance != null ? TargetingService.Instance.CurrentTarget : null;
            Vector2 center = target != null ? (Vector2)target.position
                                            : (_map != null ? _map.EnemyBaseCenter : Vector2.zero);
            float angle = (360f / Mathf.Max(1, count)) * index * Mathf.Deg2Rad;
            Vector2 ring = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 11f;
            return NearestPassable(center + ring);
        }

        private Vector2 NearestPassable(Vector2 position)
        {
            var world = WorldManager.Instance;
            if (world == null || world.IsPassable(position)) return position;

            for (int r = 1; r <= 14; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                        Vector2 candidate = position + new Vector2(dx, dy);
                        if (world.IsPassable(candidate)) return candidate;
                    }
                }
            }
            return position;
        }
    }
}
