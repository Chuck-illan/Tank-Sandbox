/// <summary>
/// Listens for MapGeneratedEvent and instantiates the player tank prefab at the map's spawn point,
/// then broadcasts PlayerSpawnedEvent so the camera (and later systems) can acquire it. Holds no
/// references to other systems beyond the prefab it owns — communication is entirely via EventBus.
/// </summary>
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;

namespace TankSandbox.GameFlow
{
    public class PlayerSpawner : MonoBehaviour
    {
        [SerializeField] private GameObject _playerPrefab;

        private GameObject _currentPlayer;

        private void OnEnable()  => EventBus.Subscribe<MapGeneratedEvent>(OnMapGenerated);
        private void OnDisable() => EventBus.Unsubscribe<MapGeneratedEvent>(OnMapGenerated);

        private void OnMapGenerated(MapGeneratedEvent e)
        {
            if (_playerPrefab == null)
            {
                Debug.LogError("[PlayerSpawner] No player prefab assigned.");
                return;
            }

            // Replace any existing player (e.g. on regenerate).
            if (_currentPlayer != null) Destroy(_currentPlayer);

            Vector3 spawnPos = new Vector3(e.SpawnPoint.x, e.SpawnPoint.y, 0f);
            _currentPlayer = Instantiate(_playerPrefab, spawnPos, Quaternion.identity);

            EventBus.Publish(new PlayerSpawnedEvent
            {
                PlayerTank = _currentPlayer,
                Position = e.SpawnPoint
            });
        }
    }
}
