/// <summary>
/// Data-driven definition of a single block type. The base class covers everything
/// shared by solid, breakable, and terrain blocks. Specialised behaviour lives in
/// BreakableBlockDefinition / TerrainBlockDefinition. Authored as a .asset and looked
/// up at runtime by blockId via the BlockRegistry.
/// </summary>
using UnityEngine;
using UnityEngine.Tilemaps;

namespace TankSandbox.World
{
    [CreateAssetMenu(fileName = "Block", menuName = "Tank Sandbox/World/Block Definition", order = 0)]
    public class BlockDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable unique key used for lookups and save data. Never reuse or rename casually.")]
        public string blockId;

        [Tooltip("Human-readable name for editor/UI.")]
        public string displayName;

        [Header("Classification")]
        public BlockCategory category = BlockCategory.Solid;

        [Header("Visual")]
        [Tooltip("Tile painted onto the relevant Tilemap layer. TODO: assign real TileBase assets.")]
        public TileBase tile;

        [Header("Physics")]
        [Tooltip("True for walkable terrain; false for solid/breakable obstacles.")]
        public bool isPassable = false;

        [Header("2.5D (rendering only — Stage 8)")]
        [Tooltip("Visual extrusion height in cells. 0 = flat (default, renders unchanged). >0 raises the " +
                 "block (top face + side face + shadow). Purely cosmetic — the simulation ignores it; " +
                 "collision footprint stays 1 cell regardless.")]
        public float blockHeight = 0f;
        [Tooltip("2.5D tints/shadow + the generated elevation tile. Read only by the DepthRenderer.")]
        public BlockVisualProfile visualProfile = new BlockVisualProfile();
    }
}
