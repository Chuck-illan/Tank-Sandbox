/// <summary>
/// Samples the terrain under the tank each physics tick via WorldManager.GetTerrainAt (the single
/// source of truth — no terrain logic is duplicated here) and caches the resulting multipliers for
/// the hull controller to read. Implements ITerrainEffectable so terrain can also be pushed in.
/// Publishes TerrainChangedEvent only when the underlying terrain block changes, not every frame.
/// </summary>
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Interfaces;
using TankSandbox.World;

namespace TankSandbox.Movement
{
    public class TerrainEffector : MonoBehaviour, ITerrainEffectable
    {
        [SerializeField] private Rigidbody2D _rb;

        private TerrainEffectData _current = TerrainEffectData.Normal;
        private string _currentTerrainId;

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
            ApplyTerrainEffect(world.GetTerrainAt(pos));

            // Detect terrain *type* changes for one-shot reactions (sfx/vfx).
            var block = world.GetBlockAt(world.WorldToCell(pos));
            string id = block is TerrainBlockDefinition ? block.blockId : null;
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
