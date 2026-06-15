/// <summary>
/// TEMPORARY test harness: on MapGeneratedEvent, scatters a few enemy tanks and turret structures
/// near the objective (EnemyBase) so combat is playable right now. Finds passable cells via
/// WorldManager.IsPassable. Replaced by a proper WaveSpawner in Stage 5 — do not build features on it.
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
        [SerializeField] private int _enemyTankCount = 3;
        [SerializeField] private int _turretCount = 2;
        [Tooltip("Scatter radius (world units) around the objective point.")]
        [SerializeField] private float _scatterRadius = 8f;

        private readonly List<GameObject> _spawned = new List<GameObject>();

        private void OnEnable()  => EventBus.Subscribe<MapGeneratedEvent>(OnMapGenerated);
        private void OnDisable() => EventBus.Unsubscribe<MapGeneratedEvent>(OnMapGenerated);

        private void OnMapGenerated(MapGeneratedEvent e)
        {
            ClearSpawned();

            for (int i = 0; i < _enemyTankCount; i++)
                SpawnAt(_enemyTankPrefab, e.ObjectivePoint);

            for (int i = 0; i < _turretCount; i++)
                SpawnAt(_turretPrefab, e.ObjectivePoint);
        }

        private void SpawnAt(GameObject prefab, Vector2 center)
        {
            if (prefab == null) return;
            Vector2 pos = FindPassableNear(center);
            var instance = Instantiate(prefab, new Vector3(pos.x, pos.y, 0f), Quaternion.identity);
            _spawned.Add(instance);
        }

        private Vector2 FindPassableNear(Vector2 center)
        {
            var world = WorldManager.Instance;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                Vector2 candidate = center + Random.insideUnitCircle * _scatterRadius;
                if (world == null || world.IsPassable(candidate))
                    return candidate;
            }
            return center;
        }

        private void ClearSpawned()
        {
            foreach (var go in _spawned)
                if (go != null) Destroy(go);
            _spawned.Clear();
        }
    }
}
