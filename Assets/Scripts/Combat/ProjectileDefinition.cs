/// <summary>
/// Data-driven description of a projectile: how it moves, how much it hurts, and what it can damage.
/// Authored as a .asset and referenced by WeaponDefinition. The damage here is a default — a weapon
/// passes its own damage value when firing, so one projectile asset can be reused at different power.
/// </summary>
using UnityEngine;

namespace TankSandbox.Combat
{
    public enum ProjectileType
    {
        /// <summary>Hits and despawns on the first target.</summary>
        Direct,
        /// <summary>Passes through breakable blocks and tanks, stopping only at solid walls.</summary>
        Piercing,
        /// <summary>Detonates on impact, applying area damage within explosionRadius.</summary>
        Explosive
    }

    [CreateAssetMenu(fileName = "Projectile", menuName = "Tank Sandbox/Combat/Projectile Definition", order = 1)]
    public class ProjectileDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string projectileId;
        public string displayName;

        [Header("Ballistics")]
        public float damage = 10f;
        public float speed = 16f;
        public float lifetime = 2.5f;

        [Header("Behaviour")]
        public ProjectileType type = ProjectileType.Direct;
        [Tooltip("0 = no explosion. Otherwise area radius in world units on impact.")]
        public float explosionRadius = 0f;
        public float explosionDamage = 0f;

        [Header("Target Filter")]
        public bool damagesBlocks = true;
        public bool damagesTanks = true;

        [Header("Visual")]
        public Sprite visualSprite;
        [Tooltip("Optional impact VFX. TODO: route spawning through a pool, not Instantiate.")]
        public GameObject impactVFXPrefab;
    }
}
