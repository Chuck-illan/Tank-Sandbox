/// <summary>
/// In-mission HUD. Fully decoupled: it reads the player's HealthSystem (via PlayerSpawnedEvent), the
/// live score (ScoreManager), and the current objective text + world waypoint (MissionManager.Tracker),
/// and toggles an ALERT indicator on the Extract phase. No gameplay logic — display only. Lives on the
/// always-active canvas and shows/hides its panel by GameState.
/// </summary>
using UnityEngine;
using UnityEngine.UI;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Entities;
using TankSandbox.GameFlow;

namespace TankSandbox.UI
{
    public class HUDController : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private Slider _healthBar;
        [SerializeField] private Text _objectiveText;
        [SerializeField] private Text _scoreText;
        [SerializeField] private GameObject _alertIndicator;
        [SerializeField] private RectTransform _waypointMarker;
        [SerializeField] private Camera _camera;

        private HealthSystem _playerHealth;

        private void Awake()
        {
            if (_camera == null) _camera = Camera.main;
            if (_panel != null) _panel.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PlayerSpawnedEvent>(OnPlayerSpawned);
            EventBus.Subscribe<GameStateChangedEvent>(OnGameState);
            EventBus.Subscribe<MissionPhaseChangedEvent>(OnPhase);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayerSpawnedEvent>(OnPlayerSpawned);
            EventBus.Unsubscribe<GameStateChangedEvent>(OnGameState);
            EventBus.Unsubscribe<MissionPhaseChangedEvent>(OnPhase);
            if (_playerHealth != null) _playerHealth.OnHealthChanged -= OnHealthChanged;
        }

        private void OnGameState(GameStateChangedEvent e)
        {
            if (_panel != null) _panel.SetActive(e.Current == GameState.Playing);
        }

        private void OnPhase(MissionPhaseChangedEvent e)
        {
            if (_alertIndicator != null) _alertIndicator.SetActive(e.Current == MissionPhase.Extract);
        }

        private void OnPlayerSpawned(PlayerSpawnedEvent e)
        {
            if (_playerHealth != null) _playerHealth.OnHealthChanged -= OnHealthChanged;
            _playerHealth = e.PlayerTank != null ? e.PlayerTank.GetComponent<HealthSystem>() : null;
            if (_playerHealth != null)
            {
                _playerHealth.OnHealthChanged += OnHealthChanged;
                OnHealthChanged(_playerHealth.CurrentHealth, _playerHealth.MaxHealth);
            }
        }

        private void OnHealthChanged(float current, float max)
        {
            if (_healthBar == null) return;
            _healthBar.maxValue = max;
            _healthBar.value = current;
        }

        private void Update()
        {
            if (_panel == null || !_panel.activeSelf) return;

            if (_scoreText != null && ScoreManager.Instance != null)
                _scoreText.text = $"SCORE  {ScoreManager.Instance.CurrentScore}";

            var mission = MissionManager.Instance;
            if (mission != null)
            {
                if (_objectiveText != null) _objectiveText.text = mission.Tracker.CurrentObjectiveText;
                UpdateWaypoint(mission);
            }
        }

        private void UpdateWaypoint(MissionManager mission)
        {
            if (_waypointMarker == null || _camera == null) return;
            if (!mission.Tracker.TryGetCurrentObjectivePosition(out Vector2 worldPos))
            {
                _waypointMarker.gameObject.SetActive(false);
                return;
            }

            _waypointMarker.gameObject.SetActive(true);
            Vector3 screen = _camera.WorldToScreenPoint(new Vector3(worldPos.x, worldPos.y, 0f));
            bool behind = screen.z < 0f;
            if (behind) { screen.x = Screen.width - screen.x; screen.y = Screen.height - screen.y; }

            // Clamp to a screen-edge margin so the marker stays visible as a compass.
            float margin = 48f;
            Vector3 clamped = new Vector3(
                Mathf.Clamp(screen.x, margin, Screen.width - margin),
                Mathf.Clamp(screen.y, margin, Screen.height - margin), 0f);
            _waypointMarker.position = clamped;

            Vector2 dir = (new Vector2(screen.x, screen.y)) - new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
            _waypointMarker.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
