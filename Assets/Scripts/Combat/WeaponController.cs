/// <summary>
/// Reusable firing component shared by the player, enemy tanks, and turret structures. It owns a
/// WeaponDefinition + a FireMount and handles cooldown, spread, multi-shot, recoil, and feedback.
/// It contains NO input logic — the caller (player binding or AI) decides when to TryFire. All damage
/// happens inside the projectiles it spawns from the pool.
/// </summary>
using System;
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Movement;
using TankSandbox.Utilities;

namespace TankSandbox.Combat
{
    public class WeaponController : MonoBehaviour
    {
        [SerializeField] private WeaponDefinition _weapon;
        [SerializeField] private Transform _fireMount;
        [Tooltip("Rigidbody that receives recoil impulse. Optional.")]
        [SerializeField] private Rigidbody2D _firerBody;
        [Tooltip("If false, projectiles skip same-faction targets.")]
        [SerializeField] private bool _friendlyFire = false;

        private float _nextFireTime;

        public WeaponDefinition Weapon => _weapon;
        public bool CanFire => _weapon != null && _weapon.projectile != null && Time.time >= _nextFireTime;

        /// <summary>Raised on a successful shot (for animation/HUD hooks).</summary>
        public event Action OnFired;

        private void Awake()
        {
            if (_fireMount == null && TryGetComponent<TurretController>(out var turret))
                _fireMount = turret.FireMount;
            if (_firerBody == null) TryGetComponent(out _firerBody);
        }

        public void SetWeapon(WeaponDefinition weapon) => _weapon = weapon;

        /// <summary>
        /// Fires along <paramref name="direction"/> if off cooldown. Returns true if a shot was fired.
        /// </summary>
        public bool TryFire(Vector2 direction, GameObject owner, Faction faction)
        {
            if (!CanFire || ProjectilePool.Instance == null) return false;

            _nextFireTime = Time.time + 1f / Mathf.Max(0.01f, _weapon.fireRate);

            Vector2 origin = _fireMount != null ? (Vector2)_fireMount.position : (Vector2)transform.position;
            Vector2 baseDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.up;
            int shots = Mathf.Max(1, _weapon.projectilesPerShot);

            for (int i = 0; i < shots; i++)
            {
                float spreadAngle = _weapon.spread > 0f
                    ? UnityEngine.Random.Range(-_weapon.spread, _weapon.spread)
                    : 0f;
                Vector2 dir = baseDir.Rotate(spreadAngle);

                Projectile p = ProjectilePool.Instance.Spawn(_weapon.projectile);
                p.Launch(_weapon.projectile, owner, origin, dir, faction, _weapon.damage, _friendlyFire);
            }

            // Recoil opposite the shot direction.
            if (_weapon.recoilForce > 0f && _firerBody != null)
                _firerBody.AddForce(-baseDir * _weapon.recoilForce, ForceMode2D.Impulse);

            // Feedback.
            if (!string.IsNullOrEmpty(_weapon.fireSfxName))
                AudioManager.Instance?.Play(_weapon.fireSfxName);
            // TODO: pool + spawn _weapon.muzzleFlashPrefab at the FireMount.

            OnFired?.Invoke();
            EventBus.Publish(new WeaponFiredEvent
            {
                WeaponId = _weapon.weaponId,
                Position = origin,
                Faction = faction
            });
            return true;
        }
    }
}
