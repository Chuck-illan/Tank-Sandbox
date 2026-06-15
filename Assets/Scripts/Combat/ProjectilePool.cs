/// <summary>
/// Owns one ObjectPool&lt;Projectile&gt; per ProjectileDefinition (Stage 1 pool). Projectiles are built
/// in code by a factory — no per-shot Instantiate/Destroy. PreWarms configured definitions when a map
/// is generated so the first volley costs no allocations.
/// </summary>
using System.Collections.Generic;
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Utilities;

namespace TankSandbox.Combat
{
    public class ProjectilePool : Singleton<ProjectilePool>
    {
        [System.Serializable]
        public struct PrewarmEntry
        {
            public ProjectileDefinition projectile;
            public int count;
        }

        [SerializeField] private List<PrewarmEntry> _prewarm = new List<PrewarmEntry>();

        private readonly Dictionary<ProjectileDefinition, ObjectPool<Projectile>> _pools
            = new Dictionary<ProjectileDefinition, ObjectPool<Projectile>>();

        private void OnEnable()  => EventBus.Subscribe<MapGeneratedEvent>(OnMapGenerated);
        private void OnDisable() => EventBus.Unsubscribe<MapGeneratedEvent>(OnMapGenerated);

        private void OnMapGenerated(MapGeneratedEvent e)
        {
            foreach (var entry in _prewarm)
                if (entry.projectile != null && entry.count > 0)
                    GetPool(entry.projectile).PreWarm(entry.count);
        }

        /// <summary>Returns an active projectile from the pool for the given definition.</summary>
        public Projectile Spawn(ProjectileDefinition def)
        {
            return GetPool(def).Get();
        }

        private ObjectPool<Projectile> GetPool(ProjectileDefinition def)
        {
            if (_pools.TryGetValue(def, out var pool)) return pool;

            pool = new ObjectPool<Projectile>(
                factory: () => CreateProjectile(def),
                parent: transform);
            _pools[def] = pool;
            return pool;
        }

        private Projectile CreateProjectile(ProjectileDefinition def)
        {
            var go = new GameObject($"Projectile_{(string.IsNullOrEmpty(def.projectileId) ? def.name : def.projectileId)}");
            go.transform.SetParent(transform);

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.bodyType = RigidbodyType2D.Dynamic;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.12f;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = def.visualSprite;
            sr.sortingOrder = 30;

            var projectile = go.AddComponent<Projectile>();
            projectile.Setup(p => GetPool(def).Return(p));
            return projectile;
        }
    }
}
