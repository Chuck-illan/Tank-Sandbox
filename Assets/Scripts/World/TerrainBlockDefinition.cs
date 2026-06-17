/// <summary>
/// A walkable terrain block (grass, mud, sand, water) carrying a TerrainEffectData that
/// modifies vehicle movement. WorldManager.GetTerrainAt returns this block's effect so the
/// Stage 3 movement system can apply it without knowing about the World layer's internals.
/// </summary>
using UnityEngine;

namespace TankSandbox.World
{
    /// <summary>
    /// Surface classification for a terrain block — the single source of truth for tier-based
    /// passability (Stage 7 water tiers) and the future boat surface (Stage 11). Decided by authoring,
    /// never inferred from colour or re-read from the frozen <see cref="TerrainEffectData"/>. Existing
    /// land/ground assets default to <see cref="Land"/> and behave exactly as before.
    /// </summary>
    public enum SurfaceTier { Land, ShallowWater, DeepWater }

    [CreateAssetMenu(fileName = "TerrainBlock", menuName = "Tank Sandbox/World/Terrain Block Definition", order = 2)]
    public class TerrainBlockDefinition : BlockDefinition
    {
        [Header("Terrain")]
        public TerrainEffectData effect = new TerrainEffectData();

        [Header("Surface")]
        [Tooltip("Tier used by the per-vehicle passability seam (WorldManager.IsPassable(pos, caps)). " +
                 "Land = normal ground; ShallowWater/DeepWater are gated by the vehicle's water capabilities.")]
        public SurfaceTier surfaceTier = SurfaceTier.Land;

        private void OnValidate()
        {
            // Terrain blocks are walkable ground (unless the effect itself blocks ground units).
            category = BlockCategory.Terrain;
            isPassable = effect == null || !effect.isImpassableToGround;
        }
    }
}
