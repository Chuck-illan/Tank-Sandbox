/// <summary>
/// Data-driven weapon: fire cadence, spread, projectile count, recoil, and which projectile it
/// launches. Shared by player and enemies — the same asset can arm any tank or turret. WeaponController
/// reads this; it holds no behaviour itself.
/// </summary>
using UnityEngine;

namespace TankSandbox.Combat
{
    [CreateAssetMenu(fileName = "Weapon", menuName = "Tank Sandbox/Combat/Weapon Definition", order = 0)]
    public class WeaponDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string weaponId;
        public string displayName;

        [Header("Firing")]
        [Tooltip("Damage applied per projectile (passed to the projectile at launch).")]
        public float damage = 25f;
        [Tooltip("Shots per second.")]
        public float fireRate = 1.5f;
        public float projectileSpeed = 16f;
        public float projectileLifetime = 2.5f;

        [Header("Spread")]
        [Tooltip("Half-angle of random spread in degrees.")]
        public float spread = 1f;
        [Tooltip("Projectiles per trigger pull (shotgun-style > 1).")]
        public int projectilesPerShot = 1;

        [Header("Recoil")]
        [Tooltip("Impulse applied to the firer's Rigidbody2D opposite the shot. 0 = none.")]
        public float recoilForce = 0f;

        [Header("Projectile")]
        public ProjectileDefinition projectile;

        [Header("Feedback")]
        [Tooltip("Optional muzzle flash prefab. TODO: pool, don't Instantiate per shot.")]
        public GameObject muzzleFlashPrefab;
        [Tooltip("SFX clip name routed to AudioManager.Play.")]
        public string fireSfxName;
    }
}
