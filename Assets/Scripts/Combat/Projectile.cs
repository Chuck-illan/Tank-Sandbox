/// <summary>
/// A pooled projectile. NEVER Instantiated/Destroyed per shot — it is created by ProjectilePool and
/// returned to its pool on impact or lifetime expiry. Entity hits are detected via Physics2D triggers
/// (tanks/turrets have colliders) and routed through IDamageable.TakeDamage. Wall hits are detected by
/// point-sampling WorldManager each FixedUpdate (the world has no colliders by Stage 2/3 design) and
/// routed through WorldManager.DamageBlock. Faction + owner checks prevent self-hits and friendly fire.
/// </summary>
using System;
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Interfaces;
using TankSandbox.World;
using TankSandbox.Utilities;

namespace TankSandbox.Combat
{
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    public class Projectile : MonoBehaviour
    {
        private Rigidbody2D _rb;
        private Action<Projectile> _returnToPool;

        private ProjectileDefinition _def;
        private GameObject _owner;
        private Faction _faction;
        private float _damage;
        private bool _friendlyFire;
        private float _lifeRemaining;
        private bool _active;
        private Vector3Int _lastDamagedCell = new Vector3Int(int.MinValue, int.MinValue, 0);

        /// <summary>Called once by the pool factory to bind the return delegate.</summary>
        public void Setup(Action<Projectile> returnToPool)
        {
            _returnToPool = returnToPool;
            _rb = GetComponent<Rigidbody2D>();
            _rb.gravityScale = 0f;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            GetComponent<CircleCollider2D>().isTrigger = true;
        }

        /// <summary>Arms and launches the projectile. Called by WeaponController after pool.Get().</summary>
        public void Launch(ProjectileDefinition def, GameObject owner, Vector2 position,
            Vector2 direction, Faction faction, float damage, bool friendlyFire)
        {
            _def = def;
            _owner = owner;
            _faction = faction;
            _damage = damage;
            _friendlyFire = friendlyFire;
            _lifeRemaining = def.lifetime;
            _lastDamagedCell = new Vector3Int(int.MinValue, int.MinValue, 0);
            _active = true;

            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.up;
            transform.position = position;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            if (_rb == null) _rb = GetComponent<Rigidbody2D>();
            _rb.linearVelocity = dir * def.speed;
        }

        private void FixedUpdate()
        {
            if (!_active) return;

            _lifeRemaining -= Time.fixedDeltaTime;
            if (_lifeRemaining <= 0f) { Despawn(); return; }

            // Wall sampling: the world has no colliders, so check the cell we're in.
            var world = WorldManager.Instance;
            if (world == null) return;

            Vector3Int cell = world.WorldToCell(_rb.position);
            var block = world.GetBlockAt(cell);
            if (block != null && block.category != BlockCategory.Terrain)
            {
                bool solid = block.category == BlockCategory.Solid;

                if (block.category == BlockCategory.Breakable && _def.damagesBlocks && cell != _lastDamagedCell)
                {
                    world.DamageBlock(cell, _damage);
                    _lastDamagedCell = cell;
                }

                // Piercing rounds pass through breakable blocks but stop at solid walls.
                if (solid || _def.type != ProjectileType.Piercing)
                {
                    Impact(_rb.position, null);
                    return;
                }
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!_active || !_def.damagesTanks) return;

            GameObject hit = other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject;
            if (hit == _owner) return; // never hit the firer

            // Faction filter: skip same-faction unless friendly fire is enabled.
            if (!_friendlyFire && FactionMember.Of(hit) == _faction && _faction != Faction.Neutral)
                return;

            if (hit.TryGetComponent<IDamageable>(out var damageable))
            {
                damageable.TakeDamage(_damage);
                EventBus.Publish(new DamageDealtEvent { Target = hit, Amount = _damage, Source = _faction });

                if (_def.type != ProjectileType.Piercing)
                {
                    Impact(transform.position, hit);
                }
            }
        }

        /// <summary>Resolves impact: optional explosion, hit event, VFX, then return to pool.</summary>
        private void Impact(Vector2 position, GameObject directHit)
        {
            if (_def.type == ProjectileType.Explosive && _def.explosionRadius > 0f)
                Explode(position);

            EventBus.Publish(new ProjectileHitEvent
            {
                Position = position,
                HitObject = directHit,
                Damage = _damage,
                FiredBy = _faction
            });

            if (_def.impactVFXPrefab != null)
            {
                // TODO: route impact VFX through a pool instead of Instantiate.
            }

            Despawn();
        }

        private void Explode(Vector2 center)
        {
            // Entities in radius (they have colliders).
            var hits = Physics2D.OverlapCircleAll(center, _def.explosionRadius);
            foreach (var col in hits)
            {
                GameObject go = col.attachedRigidbody != null ? col.attachedRigidbody.gameObject : col.gameObject;
                if (!_friendlyFire && FactionMember.Of(go) == _faction && _faction != Faction.Neutral) continue;
                if (go.TryGetComponent<IDamageable>(out var dmg))
                    dmg.TakeDamage(_def.explosionDamage);
            }

            // Breakable blocks in radius (queried, not collided).
            var world = WorldManager.Instance;
            if (world != null && _def.damagesBlocks)
            {
                int r = Mathf.CeilToInt(_def.explosionRadius);
                Vector3Int centerCell = world.WorldToCell(center);
                for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dy * dy > r * r) continue;
                    world.DamageBlock(new Vector3Int(centerCell.x + dx, centerCell.y + dy, 0), _def.explosionDamage);
                }
            }
        }

        private void Despawn()
        {
            _active = false;
            if (_rb != null) _rb.linearVelocity = Vector2.zero;
            _returnToPool?.Invoke(this);
        }
    }
}
