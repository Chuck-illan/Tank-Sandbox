/// <summary>
/// The player's tank entity. Owns the per-entity wiring (input, hull, turret, terrain, health) and
/// implements IDamageable (damage routes to HealthSystem) and INetworkEntity (stubbed for Stage N
/// multiplayer). On death it broadcasts PlayerDiedEvent, disables control, and tells GameManager the
/// mission failed. Cross-system effects go through the EventBus; intra-entity refs are direct.
/// </summary>
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Interfaces;
using TankSandbox.Movement;

namespace TankSandbox.Entities
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerTank : MonoBehaviour, IDamageable, INetworkEntity
    {
        [Header("Stats")]
        [SerializeField] private TankStats _stats;

        [Header("Subsystems")]
        [SerializeField] private TankInputReader _input;
        [SerializeField] private TankHullController _hull;
        [SerializeField] private TurretController _turret;
        [SerializeField] private TerrainEffector _terrain;
        [SerializeField] private HealthSystem _health;

        private bool _isDead;

        private void Awake()
        {
            if (_input == null)   _input   = GetComponent<TankInputReader>();
            if (_hull == null)    _hull    = GetComponent<TankHullController>();
            if (_turret == null)  _turret  = GetComponent<TurretController>();
            if (_terrain == null) _terrain = GetComponent<TerrainEffector>();
            if (_health == null)  _health  = GetComponent<HealthSystem>();

            if (_health != null && _stats != null)
                _health.Initialize(_stats.maxHealth);
        }

        private void OnEnable()
        {
            if (_health != null) _health.OnDeath += HandleDeath;
            if (_input != null)  _input.PauseRequested += HandlePauseRequested;
        }

        private void OnDisable()
        {
            if (_health != null) _health.OnDeath -= HandleDeath;
            if (_input != null)  _input.PauseRequested -= HandlePauseRequested;
        }

        /// <summary>
        /// Applies a chosen vehicle's chassis stats at/after spawn: stores the stats and re-initialises
        /// health to the new max. Called by PlayerVehicleConfigurator. Safe to call again while frozen in
        /// Briefing (re-selecting a vehicle), which simply resets health to full for the new chassis.
        /// </summary>
        public void Configure(TankStats stats)
        {
            if (stats == null) return;
            _stats = stats;
            if (_health != null) _health.Initialize(stats.maxHealth);
        }

        // ── IDamageable ───────────────────────────────────────────────────────

        public void TakeDamage(float amount)
        {
            if (_isDead || _health == null) return;
            _health.TakeDamage(amount);
        }

        public void Die()
        {
            if (_isDead) return;
            _isDead = true;

            EventBus.Publish(new PlayerDiedEvent { Position = transform.position });

            // Disable control.
            if (_hull != null) _hull.ControlEnabled = false;
            if (_turret != null) _turret.enabled = false;
            if (_input != null) _input.enabled = false;
            var rb = GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;

            GameManager.Instance?.EndMission(false);
        }

        private void HandleDeath() => Die();

        private void HandlePauseRequested()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (gm.CurrentState == GameState.Playing) gm.PauseGame();
            else if (gm.CurrentState == GameState.Paused) gm.ResumeGame();
        }

        // ── INetworkEntity (multiplayer stub) ─────────────────────────────────
        // TODO (Stage N): implement real network sync. NetworkId will be assigned by the
        //       networking layer; SyncState/OnNetworkSpawn will marshal transform + health.

        [SerializeField] private int _networkId = -1;
        public int NetworkId => _networkId;

        public void SyncState()
        {
            // TODO (Stage N): serialise position, hull/turret rotation, and health to the network.
        }

        public void OnNetworkSpawn()
        {
            // TODO (Stage N): called by the network layer once this entity is spawned for all peers.
        }
    }
}
