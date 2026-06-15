/// <summary>
/// Rotates the turret child transform to track the aim point from TankInputReader, independently of
/// the hull. Because the turret is a child of the (rotating) tank root, its WORLD rotation is set
/// each frame so hull steering never drags the aim. Exposes the FireMount transform and AimDirection
/// — the stable seam Stage 4 weapons attach to and fire along.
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
            if (_turret == null || _input == null || _stats == null) return;

            Vector2 aim = _input.AimWorldPosition;
            Vector2 toAim = aim - (Vector2)_turret.position;
            if (toAim.sqrMagnitude < 0.0001f) return; // cursor on top of turret — hold heading

            // Sprite "forward" is +Y, so subtract 90° from the atan2 (measured from +X).
            float targetAngle = Mathf.Atan2(toAim.y, toAim.x) * Mathf.Rad2Deg - 90f;
            float currentAngle = _turret.eulerAngles.z;
            float nextAngle = Mathf.MoveTowardsAngle(
                currentAngle, targetAngle, _stats.turretTurnRate * Time.deltaTime);

            // Set world rotation so the hull's rotation does not affect the turret.
            _turret.rotation = Quaternion.Euler(0f, 0f, nextAngle);
        }
    }
}
