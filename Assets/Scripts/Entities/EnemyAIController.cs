/// <summary>
/// Finite-state-machine brain for an enemy tank. States: Patrol, Detect, Engage, Search. Each state
/// is isolated in its own Tick method behind a uniform signature so states can be added/swapped, and
/// the target is read from TargetingService (not a hard PlayerTank reference). Aiming, line-of-sight,
/// and accuracy come from the shared TargetingHelper so this logic is not duplicated in TurretStructure.
/// TODO (Stage N): this enum+switch FSM is the seam for upgrading to a behaviour tree — swap the
///       dispatch in Update and port each TickX into a node without touching the movement/weapon code.
/// </summary>
using UnityEngine;
using TankSandbox.Combat;
using TankSandbox.Movement;

namespace TankSandbox.Entities
{
    public class EnemyAIController : MonoBehaviour
    {
        private enum State { Patrol, Detect, Engage, Search }

        [SerializeField] private EnemyTankStats _stats;
        [SerializeField] private EnemyHullDriver _driver;
        [SerializeField] private TurretController _turret;
        [SerializeField] private WeaponController _weapon;
        [SerializeField] private FactionMember _faction;

        [Header("Tuning")]
        [Tooltip("Aim tolerance (deg) within which the enemy will fire.")]
        [SerializeField] private float _fireAimTolerance = 8f;
        [Tooltip("Seconds to keep searching the last known position before giving up.")]
        [SerializeField] private float _searchDuration = 4f;
        [Tooltip("How often (sec) the random aim error is re-rolled.")]
        [SerializeField] private float _aimErrorInterval = 0.4f;

        private State _state = State.Patrol;
        private Vector2 _homePosition;
        private Vector2 _lastKnownTargetPos;
        private float _searchTimer;
        private float _detectTimer;
        private Vector2 _aimErrorTarget;
        private float _aimErrorTimer;

        private void Start()
        {
            _homePosition = transform.position;
            if (_faction == null) TryGetComponent(out _faction);
        }

        /// <summary>Resets the FSM for a pooled respawn (WaveSpawner reuse).</summary>
        public void ResetState()
        {
            _homePosition = transform.position;
            _state = State.Patrol;
            _searchTimer = 0f;
            _detectTimer = 0f;
            _aimErrorTimer = 0f;
        }

        private void Update()
        {
            switch (_state)
            {
                case State.Patrol: TickPatrol(); break;
                case State.Detect: TickDetect(); break;
                case State.Engage: TickEngage(); break;
                case State.Search: TickSearch(); break;
            }
        }

        // ── States ────────────────────────────────────────────────────────────

        private void TickPatrol()
        {
            // Stage 4 patrol = hold position near home. (Waypoint wander is a later enhancement.)
            _driver?.Stop();

            if (CanSeeTarget(out _))
            {
                _detectTimer = 0f;
                _state = State.Detect;
            }
        }

        private void TickDetect()
        {
            // Brief confirmation window before committing to engage (models reaction time).
            if (!CanSeeTarget(out Vector2 targetPos))
            {
                _state = State.Patrol;
                return;
            }

            _lastKnownTargetPos = targetPos;
            _detectTimer += Time.deltaTime;
            if (_detectTimer >= 0.2f)
                _state = State.Engage;
        }

        private void TickEngage()
        {
            Transform target = TargetingService.Instance != null ? TargetingService.Instance.CurrentTarget : null;
            if (target == null) { _state = State.Search; _searchTimer = 0f; return; }

            Vector2 self = transform.position;
            Vector2 targetPos = target.position;
            float dist = Vector2.Distance(self, targetPos);
            bool los = TargetingHelper.HasLineOfSight(self, targetPos);

            if (dist > _stats.loseTargetRange || !los)
            {
                _lastKnownTargetPos = targetPos;
                _searchTimer = 0f;
                _state = State.Search;
                return;
            }

            _lastKnownTargetPos = targetPos;

            // Aim with periodic random error.
            _aimErrorTimer -= Time.deltaTime;
            if (_aimErrorTimer <= 0f)
            {
                _aimErrorTarget = TargetingHelper.ApplyAimError(self, targetPos, _stats.aimErrorDegrees);
                _aimErrorTimer = _aimErrorInterval;
            }
            _turret?.SetAimWorldPosition(_aimErrorTarget);

            // Maintain engage range: close in if far, back off if too close.
            if (dist > _stats.engageRange) _driver?.NavigateTo(targetPos);
            else if (dist < _stats.engageRange * 0.6f) _driver?.NavigateTo(self + (self - targetPos).normalized * 2f);
            else _driver?.Stop();

            // Fire when aimed, in range, and with line of sight.
            if (_turret != null && _weapon != null && dist <= _stats.engageRange &&
                TargetingHelper.IsAimedAt(self, _turret.AimDirection, targetPos, _fireAimTolerance))
            {
                Faction faction = _faction != null ? _faction.Faction : Faction.Enemy;
                _weapon.TryFire(_turret.AimDirection, gameObject, faction);
            }
        }

        private void TickSearch()
        {
            _driver?.NavigateTo(_lastKnownTargetPos);
            _searchTimer += Time.deltaTime;

            if (CanSeeTarget(out _))
            {
                _state = State.Engage;
                return;
            }

            bool arrived = _driver != null && _driver.HasArrived;
            if (arrived || _searchTimer >= _searchDuration)
            {
                _driver?.Stop();
                _turret?.ClearAimTarget();
                _state = State.Patrol;
            }
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private bool CanSeeTarget(out Vector2 targetPos)
        {
            targetPos = default;
            var service = TargetingService.Instance;
            if (service == null || !service.HasTarget) return false;

            Vector2 self = transform.position;
            targetPos = service.CurrentTarget.position;
            float dist = Vector2.Distance(self, targetPos);
            if (dist > _stats.detectionRange) return false;
            return TargetingHelper.HasLineOfSight(self, targetPos);
        }
    }
}
