/// <summary>
/// TEMPORARY test harness: on MapGeneratedEvent, spawns enemy tanks and turret structures at the
/// STRATEGIC placement positions computed by MapGenerator (MapData.EnemySpawnPositions /
/// TurretPositions) so the terrain-aware placement is visible and playable. Reads MapData via a wired
/// MapGenerator reference (a deliberate temporary coupling for the test harness). Replaced by a proper
/// WaveSpawner in Stage 5 — do not build features on this.
/// </summary>
using System.Collections.Generic;
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.World;

namespace TankSandbox.GameFlow
{
    public class EnemyTestSpawner : MonoBehaviour
    {
        [SerializeField] private GameObject _enemyTankPrefab;
        [SerializeField] private GameObject _turretPrefab;
        [Tooltip("Temporary coupling: read placement output from this generator's LastResult.")]
        [SerializeField] private MapGenerator _mapGenerator;

        private readonly List<GameObject> _spawned = new List<GameObject>();

        private void OnEnable()  => EventBus.Subscribe<MapGeneratedEvent>(OnMapGenerated);
        private void OnDisable() => EventBus.Unsubscribe<MapGeneratedEvent>(OnMapGenerated);

        private void OnMapGenerated(MapGeneratedEvent e)
        {
            ClearSpawned();

            MapData map = _mapGenerator != null ? _mapGenerator.LastResult : null;
            if (map == null)
            {
                Debug.LogWarning("[EnemyTestSpawner] No MapData available (assign the MapGenerator reference).");
                return;
            }

            foreach (var pos in map.EnemySpawnPositions) Spawn(_enemyTankPrefab, pos);
            foreach (var pos in map.TurretPositions) Spawn(_turretPrefab, pos);
        }

        private void Spawn(GameObject prefab, Vector2 pos)
        {
            if (prefab == null) return;
            _spawned.Add(Instantiate(prefab, new Vector3(pos.x, pos.y, 0f), Quaternion.identity));
        }

        private void ClearSpawned()
        {
            foreach (var go in _spawned)
                if (go != null) Destroy(go);
            _spawned.Clear();
        }
    }
}
