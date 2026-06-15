/// <summary>
/// Enemy tank entity. Reuses the SAME shared components as the player — HealthSystem, TurretController,
/// WeaponController, TerrainEffector — plus an AI brain (EnemyAIController) and AI movement
/// (EnemyHullDriver) in place of input. Implements IDamageable (damage routes to HealthSystem) and
/// INetworkEntity (stubbed). On death it broadcasts EnemyDestroyedEvent and removes itself.
/// </summary>
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Combat;
using TankSandbox.Interfaces;
using TankSandbox.Movement;

namespace TankSandbox.Entities
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class EnemyTank : MonoBehaviour, IDamageable, INetworkEntity
    {
        [Header("Stats")]
        [SerializeField] private EnemyTankStats _stats;

        [Header("Subsystems")]
        [SerializeField] private HealthSystem _health;
        [SerializeField] private EnemyAIController _ai;
        [SerializeField] private EnemyHullDriver _driver;
        [SerializeField] private TurretController _turret;
        [SerializeField] private WeaponController _weapon;

        private bool _isDead;

        private void Awake()
        {
            if (_health == null) TryGetComponent(out _health);
            if (_ai == null)     TryGetComponent(out _ai);
            if (_driver == null) TryGetComponent(out _driver);
            if (_turret == null) TryGetComponent(out _turret);
            if (_weapon == null) TryGetComponent(out _weapon);

            if (_health != null && _stats != null) _health.Initialize(_stats.maxHealth);
            if (_weapon != null && _stats != null && _stats.weapon != null) _weapon.SetWeapon(_stats.weapon);
        }

        private void OnEnable()
        {
            if (_health != null) _health.OnDeath += Die;
        }

        private void OnDisable()
        {
            if (_health != null) _health.OnDeath -= Die;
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

            EventBus.Publish(new EnemyDestroyedEvent
            {
                Position = transform.position,
                EnemyType = "tank"
            });

            // TODO (Stage 5): drop pickups here before removal.
            // Enemies are not pooled in Stage 4 (only projectiles must be) — destroy on death.
            Destroy(gameObject);
        }

        // ── INetworkEntity (multiplayer stub) ─────────────────────────────────
        // TODO (Stage N): assign NetworkId from the networking layer; sync transform/turret/health.
        [SerializeField] private int _networkId = -1;
        public int NetworkId => _networkId;
        public void SyncState() { /* TODO (Stage N) */ }
        public void OnNetworkSpawn() { /* TODO (Stage N) */ }
    }
}
