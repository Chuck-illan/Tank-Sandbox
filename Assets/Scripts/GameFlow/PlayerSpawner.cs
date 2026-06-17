/// <summary>
/// Listens for MapGeneratedEvent and instantiates the player tank prefab at the map's spawn point,
/// configures it from the selected VehicleDefinition (via PlayerVehicleConfigurator), then broadcasts
/// PlayerSpawnedEvent so the camera (and later systems) can acquire it. Also listens for
/// VehicleSelectedEvent: during the frozen Briefing phase the player picks a vehicle and the live
/// instance is re-configured in place (no respawn, so the camera target stays valid). The default
/// selection (catalog entry 0) is applied at spawn so the world is always valid even before any pick.
/// Communication is entirely via EventBus.
/// </summary>
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Entities;

namespace TankSandbox.GameFlow
{
    public class PlayerSpawner : MonoBehaviour
    {
        [SerializeField] private GameObject _playerPrefab;
        [Tooltip("Selectable vehicles. Entry 0 is the default applied at spawn. Falls back to Resources.")]
        [SerializeField] private VehicleCatalog _catalog;

        private GameObject _currentPlayer;
        private VehicleDefinition _selected;

        private void OnEnable()
        {
            EventBus.Subscribe<MapGeneratedEvent>(OnMapGenerated);
            EventBus.Subscribe<VehicleSelectedEvent>(OnVehicleSelected);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<MapGeneratedEvent>(OnMapGenerated);
            EventBus.Unsubscribe<VehicleSelectedEvent>(OnVehicleSelected);
        }

        private void OnMapGenerated(MapGeneratedEvent e)
        {
            if (_playerPrefab == null)
            {
                Debug.LogError("[PlayerSpawner] No player prefab assigned.");
                return;
            }

            // Each mission starts on the catalog default; the player re-picks during Briefing. This keeps
            // the spawned vehicle and the picker's highlight in agreement at the start of every mission.
            _selected = ResolveCatalog()?.Default;

            // Replace any existing player (e.g. on regenerate).
            if (_currentPlayer != null) Destroy(_currentPlayer);

            Vector3 spawnPos = new Vector3(e.SpawnPoint.x, e.SpawnPoint.y, 0f);
            _currentPlayer = Instantiate(_playerPrefab, spawnPos, Quaternion.identity);

            ConfigureCurrent(_selected);

            EventBus.Publish(new PlayerSpawnedEvent
            {
                PlayerTank = _currentPlayer,
                Position = e.SpawnPoint
            });
        }

        private void OnVehicleSelected(VehicleSelectedEvent e)
        {
            if (e.Vehicle == null) return;
            _selected = e.Vehicle;
            // Re-apply to the live instance (picking happens during the frozen Briefing phase).
            ConfigureCurrent(_selected);
        }

        private void ConfigureCurrent(VehicleDefinition def)
        {
            if (_currentPlayer == null || def == null) return;
            var cfg = _currentPlayer.GetComponent<PlayerVehicleConfigurator>();
            if (cfg != null) cfg.Apply(def);
            else Debug.LogWarning("[PlayerSpawner] Player prefab has no PlayerVehicleConfigurator — run the Stage 6 setup tool.");
        }

        private VehicleCatalog ResolveCatalog()
        {
            if (_catalog == null) _catalog = Resources.Load<VehicleCatalog>("VehicleCatalog");
            return _catalog;
        }
    }
}
