/// <summary>
/// Rotates the turret child transform to track an aim point, independently of the hull. Because the
/// turret is a child of the (rotating) tank root, its WORLD rotation is set each frame so hull steering
/// never drags the aim. The aim source is, in priority order: an external target set via
/// SetAimWorldPosition (used by enemy AI and turret structures), then the player's TankInputReader.
/// Turn rate comes from TankStats.turretTurnRate, or a serialized fallback when no stats are assigned
/// (e.g. stationary turret structures). Exposes FireMount + AimDirection — the Stage 4 weapon seam.
/// </summary>
using UnityEngine;
using TankSandbox.Entities;

namespace TankSandbox.Movement
{
    public class TurretController : MonoBehaviour
    {
        [SerializeField] private Transform _turret;
        [SerializeField] private Transform _fireMount;
        [SerializeField] private TankInputReader _input;
        [SerializeField] private TankStats _stats;
        [Tooltip("Turn rate (deg/sec) used when no TankStats is assigned, e.g. turret structures.")]
        [SerializeField] private float _turnRateFallback = 180f;

        private Vector2 _externalAim;
        private bool _hasExternalAim;

        private float TurnRate => _stats != null ? _stats.turretTurnRate : _turnRateFallback;

        /// <summary>Runtime retune for a chosen vehicle: swaps the stats asset (drives turn rate).</summary>
        public void SetStats(TankStats stats)
        {
            if (stats != null) _stats = stats;
        }

        /// <summary>AI/turrets call this each frame to drive the turret toward a world point.</summary>
        public void SetAimWorldPosition(Vector2 worldPosition)
        {
            _externalAim = worldPosition;
            _hasExternalAim = true;
        }

        /// <summary>Stops external aiming and reverts to the input source (if any).</summary>
        public void ClearAimTarget() => _hasExternalAim = false;

        /// <summary>Muzzle transform at the barrel tip — Stage 4 spawns projectiles here.</summary>
        public Transform FireMount => _fireMount;

        /// <summary>Unit vector the turret is currently pointing (its local up in world space).</summary>
        public Vector2 AimDirection => _turret != null ? (Vector2)_turret.up : Vector2.up;

        private void Awake()
        {
            if (_input == null) _input = GetComponent<TankInputReader>();
            if (_turret == null) _turret = transform;
        }

        private void Update()
        {
            if (_turret == null) return;

            // Resolve the aim point: external target (AI/turret) takes priority over player input.
            Vector2 aim;
            if (_hasExternalAim) aim = _externalAim;
            else if (_input != null) aim = _input.AimWorldPosition;
            else return; // no aim source — hold heading

            Vector2 toAim = aim - (Vector2)_turret.position;
            if (toAim.sqrMagnitude < 0.0001f) return; // aim on top of turret — hold heading

            // Sprite "forward" is +Y, so subtract 90° from the atan2 (measured from +X).
            float targetAngle = Mathf.Atan2(toAim.y, toAim.x) * Mathf.Rad2Deg - 90f;
            float currentAngle = _turret.eulerAngles.z;
            float nextAngle = Mathf.MoveTowardsAngle(currentAngle, targetAngle, TurnRate * Time.deltaTime);

            // Set world rotation so the hull's rotation does not affect the turret.
            _turret.rotation = Quaternion.Euler(0f, 0f, nextAngle);
        }
    }
}
