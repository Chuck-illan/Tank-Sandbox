/// <summary>
/// The single authority for the block world. Owns the Terrain and Obstacle Tilemaps and the
/// parallel data layers (per-cell health, per-cell blockId). All other systems go through this
/// class's public API rather than touching tilemaps directly. GetTerrainAt and DamageBlock are
/// the cross-stage seams (Stage 3 movement, Stage 4 combat) — keep their signatures stable.
///
/// Design note: breakable health is stored in a Dictionary keyed by cell, NOT a GameObject per
/// block, so the world can hold thousands of destructible cells cheaply.
/// </summary>
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using TankSandbox.Utilities;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Entities;

namespace TankSandbox.World
{
    public class WorldManager : Singleton<WorldManager>
    {
        [Header("Tilemap Layers")]
        [Tooltip("Walkable terrain (grass/mud/sand/water).")]
        [SerializeField] private Tilemap _terrainTilemap;
        [Tooltip("Solid + breakable obstacles.")]
        [SerializeField] private Tilemap _obstacleTilemap;
        [SerializeField] private Grid _grid;

        [Header("Data")]
        [SerializeField] private BlockRegistry _blockRegistry;

        [Header("Collision")]
        [Tooltip("CompositeCollider2D on the Obstacle Tilemap. Regenerated (batched, once per physics " +
                 "step) whenever obstacle tiles change so destroyed walls stop blocking and no invisible " +
                 "colliders linger. Optional — left null, obstacle collision simply isn't refreshed here.")]
        [SerializeField] private CompositeCollider2D _obstacleComposite;

        // Parallel data layers — kept in lockstep with the tilemaps.
        private readonly Dictionary<Vector3Int, float> _blockHealth = new Dictionary<Vector3Int, float>();
        private readonly Dictionary<Vector3Int, string> _cellToBlockId = new Dictionary<Vector3Int, string>();

        // Set whenever the obstacle layer changes; the composite is regenerated once on the next
        // physics step rather than per-tile, so heavy fire / map generation doesn't thrash geometry.
        private bool _collisionDirty;

        public Grid Grid => _grid;
        public BlockRegistry Registry => _blockRegistry;
        public Tilemap TerrainTilemap => _terrainTilemap;
        public Tilemap ObstacleTilemap => _obstacleTilemap;

        protected override void Awake()
        {
            base.Awake();
            if (_blockRegistry != null) _blockRegistry.Initialize();
            EnsureObstacleCollider();
        }

        /// <summary>
        /// Guarantees the Obstacle Tilemap has the merged-collision stack at runtime
        /// (Rigidbody2D Static + TilemapCollider2D composite-merge + CompositeCollider2D polygons),
        /// so walls collide even if the editor setup tool was never run. Idempotent; play mode only.
        /// </summary>
        private void EnsureObstacleCollider()
        {
            if (!Application.isPlaying || _obstacleTilemap == null) return;
            var go = _obstacleTilemap.gameObject;

            var rb = go.GetComponent<Rigidbody2D>();
            if (rb == null) rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;

            var tilemapCollider = go.GetComponent<TilemapCollider2D>();
            if (tilemapCollider == null) tilemapCollider = go.AddComponent<TilemapCollider2D>();
            tilemapCollider.compositeOperation = Collider2D.CompositeOperation.Merge;

            if (_obstacleComposite == null) _obstacleComposite = go.GetComponent<CompositeCollider2D>();
            if (_obstacleComposite == null) _obstacleComposite = go.AddComponent<CompositeCollider2D>();
            _obstacleComposite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        }

        private void FixedUpdate()
        {
            // Batched composite regeneration: collapse many tile edits in a frame into one rebuild.
            if (_collisionDirty && _obstacleComposite != null)
            {
                _obstacleComposite.GenerateGeometry();
                _collisionDirty = false;
            }
            else if (_collisionDirty)
            {
                _collisionDirty = false; // nothing to regenerate; clear the flag
            }
        }

        /// <summary>Flags the obstacle composite collider for regeneration on the next physics step.</summary>
        public void MarkCollisionDirty() => _collisionDirty = true;

        /// <summary>Assigns the scene references. Used by the editor setup tool / generator.</summary>
        public void Configure(Grid grid, Tilemap terrain, Tilemap obstacles, BlockRegistry registry)
        {
            _grid = grid;
            _terrainTilemap = terrain;
            _obstacleTilemap = obstacles;
            _blockRegistry = registry;
            if (_blockRegistry != null) _blockRegistry.Initialize();
            EnsureObstacleCollider();
        }

        // ── Coordinate conversion ─────────────────────────────────────────────

        public Vector3Int WorldToCell(Vector2 worldPos)
            => _grid != null ? _grid.WorldToCell(worldPos) : Vector3Int.zero;

        public Vector2 CellToWorld(Vector3Int cell)
            => _grid != null ? (Vector2)_grid.GetCellCenterWorld(cell) : Vector2.zero;

        // ── Queries (read seams) ──────────────────────────────────────────────

        /// <summary>
        /// Returns the terrain effect at a world position, or TerrainEffectData.Normal if the
        /// cell has no terrain block. Stage 3 movement consumes this every physics step.
        /// </summary>
        public TerrainEffectData GetTerrainAt(Vector2 worldPos)
        {
            var block = GetBlockAt(WorldToCell(worldPos));
            if (block is TerrainBlockDefinition terrain && terrain.effect != null)
                return terrain.effect;
            return TerrainEffectData.Normal;
        }

        /// <summary>True if a ground vehicle can occupy this position (no obstacle, terrain not impassable).</summary>
        public bool IsPassable(Vector2 worldPos)
        {
            var cell = WorldToCell(worldPos);
            var block = GetBlockAt(cell);
            if (block == null) return true;                       // open ground
            if (block.category == BlockCategory.Terrain)
            {
                if (block is TerrainBlockDefinition t && t.effect != null && t.effect.isImpassableToGround)
                    return false;                                  // deep water etc.
                return block.isPassable;
            }
            return false;                                          // solid / breakable obstacle
        }

        /// <summary>
        /// Per-vehicle passability — "who is asking?". Additive overload of <see cref="IsPassable(Vector2)"/>;
        /// the parameterless version is the conservative ground default and stays byte-for-byte unchanged
        /// (AI side-probes + generation use it). Resolution is by terrain <see cref="SurfaceTier"/> (never by
        /// colour or by re-reading isImpassableToGround): ShallowWater is gated by
        /// <c>caps.canTraverseShallowWater</c>, DeepWater by <c>caps.canTraverseDeepWater</c>, Land by the
        /// block's own passability. With <paramref name="caps"/> null this returns exactly the base result.
        /// Stage 11 boats reuse this same path.
        /// </summary>
        public bool IsPassable(Vector2 worldPos, VehicleCapabilities caps)
        {
            if (caps == null) return IsPassable(worldPos);

            var cell = WorldToCell(worldPos);
            var block = GetBlockAt(cell);
            if (block == null) return true;                       // open ground
            if (block is TerrainBlockDefinition terrain)
            {
                switch (terrain.surfaceTier)
                {
                    case SurfaceTier.ShallowWater: return caps.canTraverseShallowWater;
                    case SurfaceTier.DeepWater:    return caps.canTraverseDeepWater;
                    default:                       return terrain.isPassable; // Land
                }
            }
            if (block.category == BlockCategory.Terrain) return block.isPassable; // non-typed terrain (unlikely)
            return false;                                          // solid / breakable obstacle
        }

        /// <summary>Returns the block definition occupying a cell, or null if empty.</summary>
        public BlockDefinition GetBlockAt(Vector3Int cell)
        {
            if (_blockRegistry == null) return null;
            return _cellToBlockId.TryGetValue(cell, out var id) ? _blockRegistry.GetBlock(id) : null;
        }

        // ── Mutations (write seams) ───────────────────────────────────────────

        /// <summary>
        /// Places a block in a cell: records its id, paints it on the correct tilemap layer,
        /// and seeds breakable health. Overwrites whatever was there.
        /// </summary>
        public void PlaceBlock(Vector3Int cell, BlockDefinition block)
        {
            if (block == null) { RemoveCell(cell); return; }

            _collisionDirty = true; // obstacle layer may change on either branch below
            _cellToBlockId[cell] = block.blockId;

            if (block.category == BlockCategory.Terrain)
            {
                SetTile(_terrainTilemap, cell, block.tile);
                SetTile(_obstacleTilemap, cell, null);
                _blockHealth.Remove(cell);
            }
            else
            {
                SetTile(_obstacleTilemap, cell, block.tile);
                if (block is BreakableBlockDefinition breakable)
                    _blockHealth[cell] = breakable.maxHealth;
                else
                    _blockHealth.Remove(cell); // solid: indestructible, no health entry
            }
        }

        /// <summary>
        /// Applies damage to a breakable block. Solid/terrain blocks ignore damage. When health
        /// reaches zero the tile is removed, the optional replacement is placed, and
        /// BlockDestroyedEvent is published. Stage 4 combat calls this. Signature is stable.
        /// </summary>
        public void DamageBlock(Vector3Int cell, float amount)
        {
            if (amount <= 0f) return;
            var breakable = GetBlockAt(cell) as BreakableBlockDefinition;
            if (breakable == null) return; // solid/terrain/empty cells ignore damage

            if (!_blockHealth.TryGetValue(cell, out var health))
                health = breakable.maxHealth;

            health -= amount;
            if (health > 0f)
            {
                _blockHealth[cell] = health;
                return;
            }

            // Destroyed.
            Vector3 worldPos = CellToWorld(cell);
            string destroyedId = breakable.blockId;

            RemoveCell(cell);
            if (breakable.replacementOnDestroy != null)
                PlaceBlock(cell, breakable.replacementOnDestroy);

            if (breakable.destroyVFXPrefab != null)
            {
                // TODO: route through an ObjectPool of VFX instances instead of Instantiate.
                Instantiate(breakable.destroyVFXPrefab, worldPos, Quaternion.identity);
            }

            EventBus.Publish(new BlockDestroyedEvent
            {
                Cell = cell,
                BlockId = destroyedId,
                WorldPosition = worldPos
            });
        }

        /// <summary>Clears all tiles and data layers. Call before regenerating a map.</summary>
        public void ClearWorld()
        {
            if (_terrainTilemap != null) _terrainTilemap.ClearAllTiles();
            if (_obstacleTilemap != null) _obstacleTilemap.ClearAllTiles();
            _blockHealth.Clear();
            _cellToBlockId.Clear();
            _collisionDirty = true;
        }

        // ── Internals ─────────────────────────────────────────────────────────

        private void RemoveCell(Vector3Int cell)
        {
            SetTile(_terrainTilemap, cell, null);
            SetTile(_obstacleTilemap, cell, null);
            _blockHealth.Remove(cell);
            _cellToBlockId.Remove(cell);
            _collisionDirty = true;
        }

        private static void SetTile(Tilemap map, Vector3Int cell, TileBase tile)
        {
            if (map != null) map.SetTile(cell, tile);
        }

        // ── Debug gizmos ──────────────────────────────────────────────────────

        [Header("Gizmos")]
        [SerializeField] private bool _drawGridGizmos = true;
        [SerializeField] private Vector2Int _gizmoExtents = new Vector2Int(64, 64);

        private void OnDrawGizmosSelected()
        {
            if (!_drawGridGizmos || _grid == null) return;
            Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.25f);
            Vector3 cellSize = _grid.cellSize;
            Vector3 origin = _grid.transform.position;
            Vector3 size = new Vector3(_gizmoExtents.x * cellSize.x, _gizmoExtents.y * cellSize.y, 0f);
            Gizmos.DrawWireCube(origin + size * 0.5f, size);
        }
    }
}
