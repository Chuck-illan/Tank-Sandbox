/// <summary>
/// Stationary defensive turret. Reuses the SAME components as tanks — TurretController (rotation),
/// WeaponController (firing), HealthSystem — and the SAME shared TargetingHelper for line-of-sight,
/// aim error, and aim tolerance, so none of the engage logic is duplicated from EnemyAIController.
/// It is effectively a movement-less Engage state: activate on proximity, aim, fire when lined up.
/// Implements IDamageable + INetworkEntity (stubbed).
/// </summary>
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Combat;
using TankSandbox.Interfaces;
using TankSandbox.Movement;

namespace TankSandbox.Entities
{
    public class TurretStructure : MonoBehaviour, IDamageable, INetworkEntity
    {
        [Header("Stats")]
        [SerializeField] private TurretStructureStats _stats;

        [Header("Subsystems")]
        [SerializeField] private HealthSystem _health;
        [SerializeField] private TurretController _turret;
        [SerializeField] private WeaponController _weapon;
        [SerializeField] private FactionMember _faction;

        [Tooltip("Aim tolerance (deg) within which the turret will fire.")]
        [SerializeField] private float _fireAimTolerance = 6f;
        [SerializeField] private float _aimErrorInterval = 0.4f;

        private bool _isDead;
        private Vector2 _aimErrorTarget;
        private float _aimErrorTimer;

        private void Awake()
        {
            if (_health == null)  TryGetComponent(out _health);
            if (_turret == null)  TryGetComponent(out _turret);
            if (_weapon == null)  TryGetComponent(out _weapon);
            if (_faction == null) TryGetComponent(out _faction);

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

        private void Update()
        {
            if (_isDead || _stats == null) return;

            var service = TargetingService.Instance;
            if (service == null || !service.HasTarget) return;

            Vector2 self = transform.position;
            Vector2 targetPos = service.CurrentTarget.position;
            float dist = Vector2.Distance(self, targetPos);

            // Proximity activation + line of sight.
            if (dist > _stats.detectionRange || !TargetingHelper.HasLineOfSight(self, targetPos))
                return;

            // Aim with periodic random error (shared helper — same maths as enemy tanks).
            _aimErrorTimer -= Time.deltaTime;
            if (_aimErrorTimer <= 0f)
            {
                _aimErrorTarget = TargetingHelper.ApplyAimError(self, targetPos, _stats.aimErrorDegrees);
                _aimErrorTimer = _aimErrorInterval;
            }
            _turret?.SetAimWorldPosition(_aimErrorTarget);

            // Fire when aimed and within engage range.
            if (_turret != null && _weapon != null && dist <= _stats.engageRange &&
                TargetingHelper.IsAimedAt(self, _turret.AimDirection, targetPos, _fireAimTolerance))
            {
                Faction faction = _faction != null ? _faction.Faction : Faction.Enemy;
                _weapon.TryFire(_turret.AimDirection, gameObject, faction);
            }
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
                EnemyType = "turret"
            });
            Destroy(gameObject);
        }

        // ── INetworkEntity (multiplayer stub) ─────────────────────────────────
        // TODO (Stage N): network sync for turret rotation + health.
        [SerializeField] private int _networkId = -1;
        public int NetworkId => _networkId;
        public void SyncState() { /* TODO (Stage N) */ }
        public void OnNetworkSpawn() { /* TODO (Stage N) */ }
    }
}
