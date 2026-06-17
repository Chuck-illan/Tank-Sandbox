/// <summary>
/// Samples the terrain under the tank each physics tick via WorldManager.GetTerrainAt (the single
/// source of truth — no terrain logic is duplicated here) and caches the resulting multipliers for
/// the hull controller to read. Implements ITerrainEffectable so terrain can also be pushed in.
/// Publishes TerrainChangedEvent only when the underlying terrain block changes, not every frame.
/// </summary>
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Entities;
using TankSandbox.Interfaces;
using TankSandbox.World;

namespace TankSandbox.Movement
{
    public class TerrainEffector : MonoBehaviour, ITerrainEffectable
    {
        [SerializeField] private Rigidbody2D _rb;

        private TerrainEffectData _current = TerrainEffectData.Normal;
        private string _currentTerrainId;

        // Optional per-vehicle modifier table, set by PlayerVehicleConfigurator. Null/empty = identity,
        // so the cached effect equals the raw tile effect exactly as before.
        private TerrainModifierTable _modifiers;

        /// <summary>Sets the per-vehicle terrain modifier table (null clears it / reverts to identity).</summary>
        public void SetModifierTable(TerrainModifierTable modifiers) => _modifiers = modifiers;

        public float SpeedMult    => _current.speedMultiplier;
        public float AccelMult    => _current.accelerationMultiplier;
        public float TurnMult     => _current.turnRateMultiplier;
        public float TractionMult => _current.tractionMultiplier;
        public bool  IsImpassable => _current.isImpassableToGround;

        private void Awake()
        {
            if (_rb == null) _rb = GetComponent<Rigidbody2D>();
        }

        private void FixedUpdate()
        {
            var world = WorldManager.Instance;
            if (world == null) return;

            Vector2 pos = _rb != null ? _rb.position : (Vector2)transform.position;

            // Resolve the underlying terrain block + its base effect.
            var block = world.GetBlockAt(world.WorldToCell(pos));
            string id = block is TerrainBlockDefinition ? block.blockId : null;

            // Compose the per-vehicle modifier table on top of the base effect. With no table (or an
            // empty one — the Stage 6 case) Compose returns the base effect unchanged, so the cached
            // multipliers are identical to today's.
            TerrainEffectData effect = world.GetTerrainAt(pos);
            if (_modifiers != null) effect = _modifiers.Compose(id, effect);
            ApplyTerrainEffect(effect);

            // Detect terrain *type* changes for one-shot reactions (sfx/vfx).
            if (id != _currentTerrainId)
            {
                _currentTerrainId = id;
                EventBus.Publish(new TerrainChangedEvent { TerrainBlockId = id, Position = pos });
            }
        }

        /// <summary>ITerrainEffectable: cache the effect currently acting on this entity.</summary>
        public void ApplyTerrainEffect(TerrainEffectData data)
        {
            _current = data ?? TerrainEffectData.Normal;
        }
    }
}
